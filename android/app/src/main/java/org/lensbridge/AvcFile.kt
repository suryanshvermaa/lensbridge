package org.lensbridge

import android.media.*
import org.webrtc.*
import java.io.File
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicBoolean

// Software-only Android devices may accept an EGL surface but encode no frames.
// Submit contiguous I420/NV12 on a single bounded worker instead.
class AvcFile(private val mode:Mode,angle:Int,path:File){
    private val executor=Executors.newSingleThreadExecutor()
    private val busy=AtomicBoolean()
    private val info=MediaCodec.BufferInfo()
    private val avc=requireNotNull(SoftwareAvc.find())
    private val codec=MediaCodec.createByCodecName(avc.codec.name)
    private val mux=MediaMuxer(path.absolutePath,MediaMuxer.OutputFormat.MUXER_OUTPUT_MPEG_4)
    private var index=-1
    private var frames=0
    @Volatile private var failed=false
    private val start=System.nanoTime()
    init{
        try{
            mux.setOrientationHint(angle)
            val format=MediaFormat.createVideoFormat("video/avc",mode.w,mode.h)
            format.setInteger(MediaFormat.KEY_BIT_RATE,mode.w*mode.h*7)
            format.setInteger(MediaFormat.KEY_FRAME_RATE,mode.rate.upper)
            format.setInteger(MediaFormat.KEY_I_FRAME_INTERVAL,1)
            format.setInteger(MediaFormat.KEY_COLOR_FORMAT,avc.color)
            codec.configure(format,null,null,MediaCodec.CONFIGURE_FLAG_ENCODE)
            codec.start()
        }catch(e:Exception){codec.release();mux.release();throw e}
    }
    private fun drain(finishing:Boolean){
        val deadline=System.nanoTime()+1_500_000_000
        while(System.nanoTime()<deadline){
            val slot=codec.dequeueOutputBuffer(info,if(finishing)20000 else 0)
            if(slot==MediaCodec.INFO_OUTPUT_FORMAT_CHANGED){
                index=mux.addTrack(codec.outputFormat);mux.start()
            }else if(slot>=0){
                try{
                    if(info.size>0 && info.flags and MediaCodec.BUFFER_FLAG_CODEC_CONFIG==0){
                        mux.writeSampleData(index,requireNotNull(codec.getOutputBuffer(slot)),info)
                        frames++
                    }
                }finally{codec.releaseOutputBuffer(slot,false)}
                if(info.flags and MediaCodec.BUFFER_FLAG_END_OF_STREAM!=0)return
            }else if(!finishing)return
        }
    }
    @Synchronized fun submit(frame:VideoFrame){
        if(failed||executor.isShutdown||!busy.compareAndSet(false,true))return
        frame.retain()
        val time=(System.nanoTime()-start)/1000
        executor.execute{
            try{
                drain(false)
                val slot=codec.dequeueInputBuffer(10000)
                if(slot>=0){
                    val input=requireNotNull(codec.getInputBuffer(slot))
                    val yuv=requireNotNull(frame.buffer.toI420())
                    try{
                        if(avc.color==MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420Planar)
                            YuvHelper.I420Copy(yuv.dataY,yuv.strideY,yuv.dataU,yuv.strideU,yuv.dataV,yuv.strideV,input,mode.w,mode.h)
                        else YuvHelper.I420ToNV12(yuv.dataY,yuv.strideY,yuv.dataU,yuv.strideU,yuv.dataV,yuv.strideV,input,mode.w,mode.h)
                        codec.queueInputBuffer(slot,0,mode.w*mode.h*3/2,time,0)
                    }finally{yuv.release()}
                }
            }catch(e:Exception){failed=true;android.util.Log.e("LensBridge","AVC master encoding failed",e)}
            finally{frame.release();busy.set(false)}
        }
    }
    @Synchronized fun finish():Boolean{
        val result=executor.submit<Boolean>{
            try{
                drain(false)
                val slot=codec.dequeueInputBuffer(200000)
                if(slot>=0){
                    codec.queueInputBuffer(slot,0,0,(System.nanoTime()-start)/1000,MediaCodec.BUFFER_FLAG_END_OF_STREAM)
                    drain(true)
                }
                if(index>=0)mux.stop()
                frames>0&&!failed
            }finally{codec.release();mux.release()}
        }
        executor.shutdown()
        return result.get(3,TimeUnit.SECONDS)
    }
}
