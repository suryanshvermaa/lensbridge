package org.lensbridge

import org.webrtc.*
import org.json.JSONObject
import java.io.*
import java.net.*
import java.nio.ByteBuffer
import java.security.MessageDigest
import java.security.cert.X509Certificate
import javax.net.ssl.*
import kotlinx.coroutines.*

private fun String.hex():ByteArray {
    require(matches(Regex("[0-9a-fA-F]{64}")))
    return chunked(2).map{it.toInt(16).toByte()}.toByteArray()
}
class Invitation(text:String) {
    private val json=JSONObject(text)
    val host=json.getString("host")
    val port=json.getInt("port")
    private val pin=json.getString("pin").hex()
    private val token=json.getString("token").hex()
    init {
        require(json.getInt("version")==1 && port in 1..65535)
        require(host.matches(Regex("""\d{1,3}(\.\d{1,3}){3}""")) && InetAddress.getByName(host).isSiteLocalAddress)
    }
    suspend fun exchange(answer:suspend(String)->String)=withContext(Dispatchers.IO){
        val trust=object:X509TrustManager {
            override fun getAcceptedIssuers()=emptyArray<X509Certificate>()
            override fun checkClientTrusted(chain:Array<X509Certificate>,auth:String)=throw java.security.cert.CertificateException()
            override fun checkServerTrusted(chain:Array<X509Certificate>,auth:String){
                val digest=MessageDigest.getInstance("SHA-256").digest(chain.first().encoded)
                if(!MessageDigest.isEqual(pin,digest)) throw java.security.cert.CertificateException("Identity mismatch")
            }
        }
        val ctx=SSLContext.getInstance("TLS").apply{init(null,arrayOf(trust),null)}
        (ctx.socketFactory.createSocket() as SSLSocket).use { socket ->
            socket.connect(InetSocketAddress(host,port),5000)
            socket.soTimeout=45000
            socket.startHandshake()
            ensureActive()
            val output=DataOutputStream(socket.outputStream)
            output.writeInt(token.size);output.write(token);output.flush()
            val input=DataInputStream(socket.inputStream)
            val size=input.readInt()
            require(size in 1..131072)
            val offer=ByteArray(size)
            input.readFully(offer)
            val response=answer(offer.decodeToString()).encodeToByteArray()
            output.writeInt(response.size);output.write(response);output.flush()
        }
    }
}

private class Sdp:SdpObserver {
    val done=CompletableDeferred<SessionDescription?>()
    override fun onCreateSuccess(s:SessionDescription){done.complete(s)}
    override fun onSetSuccess(){done.complete(null)}
    override fun onCreateFailure(s:String){done.completeExceptionally(IOException(s))}
    override fun onSetFailure(s:String)=onCreateFailure(s)
}

class Transport(val factory:PeerConnectionFactory,val scope:CoroutineScope,
                val control:(String,Double)->Double,val status:(String)->Unit,val lost:()->Unit):PeerConnection.Observer {
    private val gathered=CompletableDeferred<Unit>()
    private var channel:DataChannel?=null
    private var sender:RtpSender?=null
    private var program:VideoTrack?=null
    var transfer:Recovery?=null
    override fun onAddTrack(receiver:RtpReceiver,streams:Array<MediaStream>){
        val track=receiver.track() as? VideoTrack ?: return
        program=track
        track.addSink(ProgramOutput)
    }
    fun send(message:JSONObject):Boolean{
        val dc=channel ?: return false
        return dc.state()==DataChannel.State.OPEN && dc.bufferedAmount()<65536 &&
            dc.send(DataChannel.Buffer(ByteBuffer.wrap(message.toString().encodeToByteArray()),false))
    }
    private val pc=requireNotNull(factory.createPeerConnection(
        PeerConnection.RTCConfiguration(emptyList<PeerConnection.IceServer>()).apply {
            sdpSemantics=PeerConnection.SdpSemantics.UNIFIED_PLAN
        },this))
    suspend fun answer(offer:String,video:VideoTrack,audio:AudioTrack?):String=withContext(Dispatchers.Main){
        val remote=Sdp()
        pc.setRemoteDescription(remote,SessionDescription(SessionDescription.Type.OFFER,offer))
        remote.done.await()
        sender=pc.addTrack(video,listOf("lens"))
        if(audio!=null) pc.addTrack(audio,listOf("lens"))
        val create=Sdp()
        pc.createAnswer(create,MediaConstraints())
        val local=Sdp()
        pc.setLocalDescription(local,requireNotNull(create.done.await()))
        local.done.await()
        withTimeout(12000){gathered.await()}
        pc.localDescription.description
    }
    fun bitrate(mbps:Double):Double {
        require(mbps in 0.5..80.0)
        val tx=requireNotNull(sender)
        val params=tx.parameters
        params.encodings.forEach{it.maxBitrateBps=(mbps*1000000).toInt()}
        check(tx.setParameters(params))
        return mbps
    }
    override fun onDataChannel(dc:DataChannel){
        if(dc.label()!="controls") return
        channel=dc
        dc.registerObserver(object:DataChannel.Observer{
            override fun onBufferedAmountChange(n:Long){}
            override fun onStateChange(){}
            override fun onMessage(buffer:DataChannel.Buffer){
                if(buffer.binary || buffer.data.remaining() !in 1..32768) return
                val data=ByteArray(buffer.data.remaining())
                buffer.data.get(data)
                scope.launch {
                    val result=JSONObject().put("version",1).put("type","camera.control.result")
                    runCatching {
                        val msg=JSONObject(data.decodeToString())
                        if(msg.optString("type")=="recovery"){
                            transfer?.replies?.trySend(msg)
                            return@launch
                        }
                        if(msg.optString("type")=="clock"){
                            send(msg.put("phone",System.currentTimeMillis()))
                            return@launch
                        }
                        if(msg.optString("type")=="studio.state"){
                            ProgramOutput.state.value=msg
                            return@launch
                        }
                        require(msg.getInt("version")==1 && msg.getString("type")=="camera.control")
                        val id=msg.getString("requestId")
                        require(id.matches(Regex("[A-Za-z0-9-]{1,64}")))
                        result.put("requestId",id)
                        val payload=msg.getJSONObject("payload")
                        val key=payload.getString("property")
                        val value=(payload.get("value") as Number).toDouble()
                        result.put("appliedValue",if(key=="bitrate") bitrate(value) else control(key,value))
                        result.put("success",true)
                    }.onFailure { result.put("success",false).put("error","unsupported_or_invalid") }
                    if(channel===dc && dc.state()==DataChannel.State.OPEN)
                        dc.send(DataChannel.Buffer(ByteBuffer.wrap(result.toString().encodeToByteArray()),false))
                }
            }
        })
    }
    override fun onIceGatheringChange(state:PeerConnection.IceGatheringState){
        if(state==PeerConnection.IceGatheringState.COMPLETE) gathered.complete(Unit)
    }
    override fun onIceConnectionChange(state:PeerConnection.IceConnectionState){
        scope.launch {
            status("ICE · $state")
            if(state==PeerConnection.IceConnectionState.FAILED){
                ProgramOutput.state.value=null
                lost()
            }
        }
    }
    override fun onSignalingChange(state:PeerConnection.SignalingState){}
    override fun onIceConnectionReceivingChange(v:Boolean){}
    override fun onIceCandidate(c:IceCandidate){}
    override fun onIceCandidatesRemoved(c:Array<IceCandidate>){}
    override fun onAddStream(stream:MediaStream){}
    override fun onRemoveStream(stream:MediaStream){}
    override fun onRenegotiationNeeded(){}
    fun telemetry(text:String){
        val dc=channel ?: return
        if(dc.state()!=DataChannel.State.OPEN || dc.bufferedAmount()>8192L)return
        val info=JSONObject().put("version",1).put("type","camera.stats").put("text",text)
        dc.send(DataChannel.Buffer(ByteBuffer.wrap(info.toString().encodeToByteArray()),false))
    }
    fun close(){
        program?.removeSink(ProgramOutput)
        ProgramOutput.state.value=null
        channel?.unregisterObserver()
        channel?.dispose()
        channel=null
        pc.dispose()
    }
}

