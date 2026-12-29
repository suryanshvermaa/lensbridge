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
    val selected=MutableStateFlow<Mode?>(null)
    val angle=MutableStateFlow(0)
    val output=MutableStateFlow(1280 to 720)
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
    @Volatile private var master:Master?=null
    @Volatile private var muted=false
    val recording=MutableStateFlow(false)
    val recovery=MutableStateFlow("")
    private var transferJob:Job?=null
    fun takes()=Master.directory(this).listFiles().orEmpty().filter {
        it.extension=="mp4" && it!=master?.video && it.length()>0
    }.sortedByDescending{it.lastModified()}
    fun recover(video:java.io.File){
        val peer=transport ?: return
        if(transferJob?.isActive==true){recovery.value="Transfer running. Retry when it finishes.";return}
        transferJob=scope.launch{
            val task=Recovery(peer){recovery.value=it}
            peer.transfer=task
            try{
                task.upload(video)
                val audio=java.io.File(video.parentFile,video.nameWithoutExtension+".pcm")
                if(audio.length()>0)task.upload(audio)
                recovery.value="Master verified on Windows"
            }catch(e:Exception){recovery.value="Saved locally. Pair with Studio enabled and resume this take."}
            finally{peer.transfer=null}
        }
    }
    fun toggleMaster(){
        val camera=capture ?: return
        val active=master
        if(active==null){
            runCatching{
                val take=Master(this,camera.mode,Studio.angle.value)
                take.begin()
                master=take;camera.master=take;recording.value=true
                recovery.value="Local master recording · "+camera.mode.w+" × "+camera.mode.h
                command("take"){put("id",take.id);put("start",take.startedAt)}
            }.onFailure{recovery.value="Recorder unavailable. Check storage or choose another camera."}
        }else{
            camera.master=null;master=null;recording.value=false
            if(runCatching{active.end()}.getOrDefault(false)){
                recovery.value=if(active.audioFailed)"Saved locally · audio incomplete" else "Master saved on phone"
                command("finishTake"){put("id",active.id)}
                if(ProgramOutput.state.value!=null)recover(active.video)
            }else {
                active.video.renameTo(java.io.File(active.video.absolutePath+".incomplete"))
                recovery.value="Could not finalize the master. Check available storage."
            }
        }
    }
    private val count=java.util.concurrent.atomic.AtomicInteger()
    private val meter=VideoSink {count.incrementAndGet()}
    private var lastScan=0L
    @Volatile private var found=false
    private val scanner=VideoSink { frame ->
        if(found || SystemClock.elapsedRealtime()-lastScan<200) return@VideoSink
        lastScan=SystemClock.elapsedRealtime()
        val b=frame.buffer.toI420() ?: return@VideoSink
        try {
            val y=ByteArray(b.strideY*(b.height-1)+b.width)
            b.dataY.get(y)
            val image=PlanarYUVLuminanceSource(y,b.strideY,b.height,0,0,b.width,b.height,false)
            val size=minOf(b.width,b.height)
            val center=image.crop((b.width-size)/2,(b.height-size)/2,size,size)
            val options=mapOf(DecodeHintType.TRY_HARDER to true)
            for(region in listOf(center,image)){
                val text=try{QRCodeReader().decode(BinaryBitmap(HybridBinarizer(region)),options).text}
                    catch(_:ReaderException){continue}
                try{Invitation(text)}catch(_:Exception){
                    Studio.status.value="Unrecognized QR. Scan the code in LensBridge on your PC."
                    return@VideoSink
                }
                found=true
                scope.launch {Studio.scanned.value=text;finish("Code scanned. Confirm the address and tap Stream.")}
                break
            }
        } catch(_:Exception){Studio.status.value="Cannot read camera frame. Try another camera."} finally {b.release()}
    }
    override fun onBind(intent:Intent?)=null
    fun command(action:String,build:org.json.JSONObject.()->Unit={}){
        val message=org.json.JSONObject().put("type","studio").put("action",action).apply(build)
        if(transport?.send(message)!=true)Studio.status.value="Studio disconnected"
    }
    private var upload:Job?=null
    fun background(uri:android.net.Uri){
        upload?.cancel()
        upload=scope.launch {
            val link=transport ?: return@launch
            try{
                val mime=contentResolver.getType(uri)
                require(mime in listOf("video/mp4","video/webm","image/png","image/jpeg","image/webp"))
                command("asset"){put("start",true);put("mime",mime)}
                withContext(Dispatchers.IO){
                    requireNotNull(contentResolver.openInputStream(uri)).use { stream->
                        val bytes=ByteArray(9216)
                        var total=0
                        while(isActive){
                            val n=stream.read(bytes)
                            if(n<0)break
                            total+=n
                            require(total<=32*1024*1024)
                            val msg=org.json.JSONObject().put("type","studio").put("action","asset")
                                .put("data",android.util.Base64.encodeToString(bytes,0,n,android.util.Base64.NO_WRAP))
                            withTimeout(15000){
                                while(!withContext(Dispatchers.Main){link.send(msg)})delay(20)
                            }
                        }
                    }
                }
                command("asset"){put("end",true)}
                Studio.status.value="Background sent"
            }catch(e:Exception){if(isActive)Studio.status.value="Upload failed. Use JPEG, PNG, WebP, WebM or MP4 up to 32 MB."}
        }
    }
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
            val adm=if(mic)org.webrtc.audio.JavaAudioDeviceModule.builder(this)
                .setInputSampleRate(48000).setUseStereoInput(false).setSamplesReadyCallback{samples->
                    master?.samples(samples.data,muted)
                }.createAudioDeviceModule() else null
            val f=try{PeerConnectionFactory.builder()
                .apply{if(adm!=null)setAudioDeviceModule(adm)}
                // Android's default network can be cellular while the PC is on
                // the phone's downstream hotspot. Let ICE enumerate interfaces
                // and use the kernel's routes just like the pairing socket.
                .setOptions(PeerConnectionFactory.Options().apply { disableNetworkMonitor=true })
                .setVideoEncoderFactory(if(mode.software) requireNotNull(SoftwareAvc.find()) else HardwareVideoEncoderFactory(egl,true,true))
                .setVideoDecoderFactory(DefaultVideoDecoderFactory(egl)).createPeerConnectionFactory()}finally{adm?.release()}
            factory=f
            val src=f.createVideoSource(false)
            source=src
            val video=f.createVideoTrack("phone",src)
            track=video
            Studio.selected.value=mode
            Studio.output.value=mode.w to mode.h
            capture=Capture(this,mode,egl,src,::finish)
            capture!!.start()
            Studio.active.value=this
            if(scanning){
                Studio.status.value="Center the entire QR code. Hold steady."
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
                        val (w,h)=capture?.output ?: continue
                        val size=if(Studio.angle.value%180==0)"$w × $h" else "$h × $w"
                        Studio.metrics.value="Camera ${m.id} · $size · $fps fps · $battery% · thermal $thermal"
                        transport?.telemetry(Studio.metrics.value)
                        if(master!=null && Master.directory(this@StreamService).usableSpace<100_000_000)toggleMaster()
                    }
                }
                val invitation=Invitation(requireNotNull(intent.getStringExtra("code")))
                if(mic){
                    val sound=f.createAudioSource(MediaConstraints())
                    audioSource=sound
                    audio=f.createAudioTrack("microphone",sound)
                }
                Studio.status.value="Approve on ${invitation.host}"
                val peer=Transport(f,scope,::control,{Studio.status.value=it},{
                    if(master!=null)Studio.status.value="Disconnected · master still recording. Finish the take before pairing again."
                    else finish("ICE failed. Check Wi-Fi or hotspot and PC firewall, then pair again.")
                })
                transport=peer
                scope.launch {
                    try { invitation.exchange {peer.answer(it,video,audio)} }
                    catch(e:Exception){if(isActive) finish(when(e){
                        is javax.net.ssl.SSLException -> "PC identity check failed. Scan a new QR code."
                        is java.net.SocketTimeoutException -> "Timed out. Check Wi-Fi and approve on the PC."
                        is java.net.ConnectException, is java.net.NoRouteToHostException -> "PC unreachable. Check the adapter, firewall and QR expiry."
                        is java.io.EOFException -> "Pairing ended. Scan a fresh Windows code."
                        else -> "Could not start WebRTC. Try 720p and pair again."
                    })}
                }
            }
        }.onFailure {finish("Unable to start camera. Check permissions and format.")}
        return START_NOT_STICKY
    }
    fun resize(w:Int,h:Int):Boolean{
        if(master!=null)return false
        val current=capture ?: return false
        val target=modes(this).firstOrNull { it.id==current.mode.id && it.w>=w && it.h>=h } ?: return false
        if(target!=current.mode)switch(target)
        capture?.output=w to h
        Studio.output.value=w to h
        return capture!=null
    }
    fun switch(mode:Mode){
        if(master!=null){recovery.value="Finish your take before switching cameras.";return}
        require(!scanning)
        capture?.close()
        capture=null
        runCatching {
            Studio.selected.value=mode
            Studio.output.value=mode.w to mode.h
            capture=Capture(this,mode,Studio.egl.eglBaseContext,requireNotNull(source),::finish)
            capture!!.start()
        }.onFailure {finish("Cannot switch camera. Choose another mode.")}
    }
    fun control(name:String,value:Double):Double {
        if(name=="mute"){
            require(value==1.0 || value==0.0)
            check(requireNotNull(audio).setEnabled(value==0.0))
            muted=value==1.0
            return value
        }
        return requireNotNull(capture).control(name,value)
    }
    fun finish(message:String){Studio.status.value=message;stopSelf()}
    override fun onDestroy(){
        if(master!=null)toggleMaster()
        scope.cancel()
        Studio.active.value=null
        Studio.selected.value=null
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




