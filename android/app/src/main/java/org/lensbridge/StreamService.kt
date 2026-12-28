package org.lensbridge

import android.app.*
import android.content.Intent
import android.content.pm.ServiceInfo
import android.os.*
import kotlinx.coroutines.*
import kotlinx.coroutines.flow.MutableStateFlow
import org.webrtc.*
import com.google.zxing.*
import com.google.zxing.common.HybridBinarizer
import com.google.zxing.qrcode.QRCodeReader

object Studio {
    val status=MutableStateFlow("Ready")
    val active=MutableStateFlow<StreamService?>(null)
    val metrics=MutableStateFlow("")
    val scanned=MutableStateFlow("")
    val egl by lazy { EglBase.create() }
    var initialized=false
}

class StreamService:Service() {
    private val scope=CoroutineScope(SupervisorJob()+Dispatchers.Main)
    private var factory:PeerConnectionFactory?=null
    private var source:VideoSource?=null
    private var audioSource:AudioSource?=null
    private var audio:AudioTrack?=null
    private var transport:Transport?=null
    private var capture:Capture?=null
    var track:VideoTrack?=null
    var scanning=false
    private val count=java.util.concurrent.atomic.AtomicInteger()
    private val meter=VideoSink {count.incrementAndGet()}
    private var lastScan=0L
    private val scanner=VideoSink { frame ->
        if(SystemClock.elapsedRealtime()-lastScan<400) return@VideoSink
        lastScan=SystemClock.elapsedRealtime()
        val b=frame.buffer.toI420() ?: return@VideoSink
        try {
            val y=ByteArray(b.strideY*(b.height-1)+b.width)
            b.dataY.get(y)
            val image=PlanarYUVLuminanceSource(y,b.strideY,b.height,0,0,b.width,b.height,false)
            val text=QRCodeReader().decode(BinaryBitmap(HybridBinarizer(image))).text
            Invitation(text)
            scope.launch {Studio.scanned.value=text;finish("Confirm the computer address")}
        } catch(_:Exception){} finally {b.release()}
    }
    override fun onBind(intent:Intent?)=null
    override fun onStartCommand(intent:Intent?,flags:Int,startId:Int):Int {
        if(intent==null || intent.action=="stop"){finish("Stopped");return START_NOT_STICKY}
        if(factory!=null) return START_NOT_STICKY
        runCatching {
            val mic=intent.getBooleanExtra("mic",false)
            scanning=intent.action=="scan"
            val manager=getSystemService(NotificationManager::class.java)
            manager.createNotificationChannel(NotificationChannel("live","Camera",NotificationManager.IMPORTANCE_LOW))
            val stop=PendingIntent.getService(this,0,Intent(this,StreamService::class.java).setAction("stop"),PendingIntent.FLAG_IMMUTABLE)
            val note=Notification.Builder(this,"live").setSmallIcon(R.drawable.ic_live)
                .setContentTitle(if(scanning)"Scanning pairing code" else "LensBridge camera active")
                .setOngoing(true).addAction(Notification.Action.Builder(null,"Stop",stop).build()).build()
            startForeground(1,note,ServiceInfo.FOREGROUND_SERVICE_TYPE_CAMERA or
                (if(mic) ServiceInfo.FOREGROUND_SERVICE_TYPE_MICROPHONE else 0))
            val mode=modes(this).first { it.toString()==intent.getStringExtra("mode") }
            if(!Studio.initialized){
                PeerConnectionFactory.initialize(PeerConnectionFactory.InitializationOptions.builder(applicationContext).createInitializationOptions())
                Studio.initialized=true
            }
            val egl=Studio.egl.eglBaseContext
            val f=PeerConnectionFactory.builder()
                .setVideoEncoderFactory(if(mode.software) requireNotNull(SoftwareAvc.find()) else HardwareVideoEncoderFactory(egl,true,true))
                .setVideoDecoderFactory(DefaultVideoDecoderFactory(egl)).createPeerConnectionFactory()
            factory=f
            val src=f.createVideoSource(false)
            source=src
            val video=f.createVideoTrack("phone",src)
            track=video
            capture=Capture(this,mode,egl,src,::finish)
            capture!!.start()
            Studio.active.value=this
            if(scanning){
                Studio.status.value="Point at the PC's QR code"
                video.addSink(scanner)
            } else {
                video.addSink(meter)
                scope.launch {
                    var previous=SystemClock.elapsedRealtime()
                    while(isActive){
                        delay(1000)
                        val now=SystemClock.elapsedRealtime()
                        val fps=count.getAndSet(0)*1000L/(now-previous).coerceAtLeast(1)
                        previous=now
                        val battery=getSystemService(BatteryManager::class.java).getIntProperty(BatteryManager.BATTERY_PROPERTY_CAPACITY)
                        val thermal=getSystemService(PowerManager::class.java).currentThermalStatus
                        val m=capture?.mode ?: continue
                        Studio.metrics.value="Camera ${m.id} · ${m.w} × ${m.h} · $fps fps · $battery% · thermal $thermal"
                        transport?.telemetry(Studio.metrics.value)
                    }
                }
                val invitation=Invitation(requireNotNull(intent.getStringExtra("code")))
                if(mic){
                    val sound=f.createAudioSource(MediaConstraints())
                    audioSource=sound
                    audio=f.createAudioTrack("microphone",sound)
                }
                Studio.status.value="Approve on ${invitation.host}"
                val peer=Transport(f,scope,::control,{Studio.status.value=it},{finish("Connection lost. Pair again.")})
                transport=peer
                scope.launch {
                    try { invitation.exchange {peer.answer(it,video,audio)} }
                    catch(e:Exception){if(isActive) finish("Pairing failed. Check code, network and firewall.")}
                }
            }
        }.onFailure {finish("Unable to start camera. Check permissions and format.")}
        return START_NOT_STICKY
    }
    fun switch(mode:Mode){
        require(!scanning)
        capture?.close()
        capture=null
        runCatching {
            capture=Capture(this,mode,Studio.egl.eglBaseContext,requireNotNull(source),::finish)
            capture!!.start()
        }.onFailure {finish("Cannot switch camera. Choose another mode.")}
    }
    fun control(name:String,value:Double):Double {
        if(name=="mute"){
            require(value==1.0 || value==0.0)
            check(requireNotNull(audio).setEnabled(value==0.0))
            return value
        }
        return requireNotNull(capture).control(name,value)
    }
    fun finish(message:String){Studio.status.value=message;stopSelf()}
    override fun onDestroy(){
        scope.cancel()
        Studio.active.value=null
        track?.let { if(scanning) it.removeSink(scanner) else it.removeSink(meter); MainActivity.preview?.let {view->it.removeSink(view)} }
        Studio.metrics.value=""
        transport?.close()
        capture?.close()
        track?.dispose()
        audio?.dispose()
        source?.dispose()
        audioSource?.dispose()
        factory?.dispose()
        track=null
        super.onDestroy()
    }
}


