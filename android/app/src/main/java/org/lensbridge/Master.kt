package org.lensbridge

import android.content.Context
import android.media.MediaRecorder
import android.os.Environment
import android.os.SystemClock
import org.webrtc.*
import java.io.File
import java.io.RandomAccessFile
import java.util.UUID
import java.util.concurrent.Executors
import java.util.concurrent.Semaphore

// Feed the recorder before adaptation by the network encoder. Orientation is
// fixed for each take, even if the operator rotates the phone to view Program.
class Master(context:Context,private val mode:Mode,private val angle:Int){
    val id=UUID.randomUUID().toString()
    private val root=directory(context)
    val video=File(root,"$id.mp4")
    val audio=File(root,"$id.pcm")
    private val renderer=EglRenderer("Master")
    private val recorder=MediaRecorder()
    private var software:AvcFile?=null
    private val writer=Executors.newSingleThreadExecutor()
    private val slots=Semaphore(64)
    @Volatile private var running=false
    @Volatile var audioFailed=false
    private var pcm:RandomAccessFile?=null
    private var start=0L
    var startedAt=0L
    private var audioPosition=0L
    companion object{
        fun directory(context:Context)=File(context.getExternalFilesDir(Environment.DIRECTORY_MOVIES)?:context.filesDir,"Masters").apply{mkdirs()}
    }
    fun begin(){
        try{
            check(root.usableSpace>150_000_000)
            if(mode.software){
                software=AvcFile(mode,angle,video)
                start=SystemClock.elapsedRealtime()
                startedAt=System.currentTimeMillis()
                running=true
                return
            }
            recorder.apply{
                setVideoSource(MediaRecorder.VideoSource.SURFACE)
                setOutputFormat(MediaRecorder.OutputFormat.MPEG_4)
                setVideoEncoder(MediaRecorder.VideoEncoder.H264)
                if(angle%180==0)setVideoSize(mode.w,mode.h) else setVideoSize(mode.h,mode.w)
                setVideoFrameRate(mode.rate.upper)
                setVideoEncodingBitRate((mode.w*mode.h*9).coerceIn(6_000_000,45_000_000))
                setOutputFile(video.absolutePath)
                prepare()
            }
            renderer.init(Studio.egl.eglBaseContext,EglBase.CONFIG_RECORDABLE,GlRectDrawer(),true)
            renderer.createEglSurface(recorder.surface)
            recorder.start()
            start=SystemClock.elapsedRealtime()
            startedAt=System.currentTimeMillis()
            running=true
        }catch(e:Exception){release();throw e}
    }
    fun frame(frame:VideoFrame){
        if(running)software?.submit(frame)?:renderer.onFrame(VideoFrame(frame.buffer,angle,System.nanoTime()))
    }
    @Synchronized fun samples(data:ByteArray,muted:Boolean){
        if(!running||audioFailed||!slots.tryAcquire())return
        val elapsed=(SystemClock.elapsedRealtime()-start-10).coerceAtLeast(0)
        val copy=if(muted)ByteArray(data.size) else data.copyOf()
        writer.execute{
            try{
                val out=pcm?:RandomAccessFile(audio,"rw").also{pcm=it}
                if(elapsed*96>audioPosition+4800){audioPosition=elapsed*96;out.seek(audioPosition)}
                out.write(copy)
                audioPosition+=copy.size
            }catch(e:Exception){audioFailed=true}finally{slots.release()}
        }
    }
    @Synchronized fun end():Boolean{
        running=false
        val ok=runCatching{software?.finish()?:run{recorder.stop();true}}.getOrDefault(false)
        release()
        return ok && video.length()>0
    }
    private fun release(){
        if(software==null)runCatching{renderer.release()}
        runCatching{recorder.release()}
        writer.shutdown()
        writer.awaitTermination(3,java.util.concurrent.TimeUnit.SECONDS)
        pcm?.close()
    }
}
