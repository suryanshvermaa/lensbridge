package org.lensbridge

import android.annotation.SuppressLint
import android.content.Context
import android.graphics.SurfaceTexture
import android.hardware.camera2.*
import android.hardware.camera2.CameraCharacteristics as C
import android.hardware.camera2.CaptureRequest as R
import android.media.MediaCodecList
import android.os.*
import android.util.Range
import android.view.Surface
import android.hardware.display.DisplayManager
import android.view.Display
import org.webrtc.*

data class Mode(val id:String,val w:Int,val h:Int,val rate:Range<Int>,val front:Boolean,val software:Boolean) {
    val label get()="${if(front) "Front" else "Rear"} $id"
    override fun toString()="$label · $w × $h · $rate fps"+if(software) " · Software" else ""
}
fun modes(context:Context):List<Mode> {
    val manager=context.getSystemService(CameraManager::class.java)
    val hardware=MediaCodecList(MediaCodecList.REGULAR_CODECS).codecInfos.filter {
        it.isEncoder && it.isHardwareAccelerated && "video/avc" in it.supportedTypes
    }.map { it.getCapabilitiesForType("video/avc").videoCapabilities }
    val encoders=hardware.ifEmpty { listOfNotNull(SoftwareAvc.find()?.codec?.getCapabilitiesForType("video/avc")?.videoCapabilities) }
    return manager.cameraIdList.flatMap { id ->
        val c=manager.getCameraCharacteristics(id)
        val map=c[C.SCALER_STREAM_CONFIGURATION_MAP] ?: return@flatMap emptyList()
        val result=mutableListOf<Mode>()
        for(size in map.getOutputSizes(SurfaceTexture::class.java).orEmpty()){
            val (w,h)=size.width to size.height
            if(w.toLong()*h>3840L*2160 || w>3840 || h>3840) continue
            val duration=map.getOutputMinFrameDuration(SurfaceTexture::class.java,size)
            for(rate in c[C.CONTROL_AE_AVAILABLE_TARGET_FPS_RANGES].orEmpty()){
                if(rate.upper !in listOf(15,24,25,30,50,60) || duration*rate.upper>1_010_000_000L) continue
                if(encoders.any { it.areSizeAndRateSupported(w,h,rate.upper.toDouble()) })
                    result+=Mode(id,w,h,rate,c[C.LENS_FACING]==C.LENS_FACING_FRONT,hardware.isEmpty())
            }
        }
        result
    }.sortedBy { kotlin.math.abs(it.w-1280)+kotlin.math.abs(it.h-720)+kotlin.math.abs(it.rate.upper-30)*50+(if(it.front) 1 else 0) }
}

class Capture(val context:Context,val mode:Mode,egl:EglBase.Context,val source:VideoSource,val fail:(String)->Unit) {
    private val helper=SurfaceTextureHelper.create("Camera",egl)
    private val manager=context.getSystemService(CameraManager::class.java)
    private val c=manager.getCameraCharacteristics(mode.id)
    private val surface=Surface(helper.surfaceTexture)
    private var device:CameraDevice?=null
    private var session:CameraCaptureSession?=null
    private var request:R.Builder?=null
    private var closed=false
    private val displays=context.getSystemService(DisplayManager::class.java)
    private val sensor=c[C.SENSOR_ORIENTATION] ?: 0
    private var adjustment=0
    @Volatile var output=mode.w to mode.h
    @Volatile var master:Master?=null
    private val listener=object:DisplayManager.DisplayListener{
        override fun onDisplayAdded(id:Int){}
        override fun onDisplayRemoved(id:Int){}
        override fun onDisplayChanged(id:Int){if(id==Display.DEFAULT_DISPLAY && !closed)updateRotation()}
    }
    private fun updateRotation(){
        val displayDegrees=(displays.getDisplay(Display.DEFAULT_DISPLAY)?.rotation ?: Surface.ROTATION_0)*90
        val degrees=(sensor+(if(mode.front) displayDegrees else -displayDegrees)+360+adjustment)%360
        helper.setFrameRotation(degrees)
        Studio.angle.value=degrees
    }
    @SuppressLint("MissingPermission")
    fun start(){
        helper.setTextureSize(mode.w,mode.h)
        displays.registerDisplayListener(listener,Handler(Looper.getMainLooper()))
        updateRotation()
        helper.startListening { frame ->
            val normalized=cameraFrame(frame,mode.front,sensor)
            try {
                master?.frame(normalized)
                val (w,h)=output
                if(w==mode.w && h==mode.h)source.capturerObserver.onFrameCaptured(normalized)
                else {
                    val cw=minOf(mode.w,mode.h*w/h) and -2
                    val ch=minOf(mode.h,mode.w*h/w) and -2
                    val scaled=VideoFrame(normalized.buffer.cropAndScale((mode.w-cw)/2,(mode.h-ch)/2,cw,ch,w,h),normalized.rotation,normalized.timestampNs)
                    try {source.capturerObserver.onFrameCaptured(scaled)} finally {scaled.release()}
                }
            }
            finally {normalized.release()}
        }
        manager.openCamera(mode.id,object:CameraDevice.StateCallback(){
            override fun onOpened(cam:CameraDevice){
                if(closed){ cam.close(); return }
                device=cam
                runCatching {
                    request=cam.createCaptureRequest(CameraDevice.TEMPLATE_RECORD).apply {
                        addTarget(surface)
                        val focus=c[C.CONTROL_AF_AVAILABLE_MODES] ?: intArrayOf()
                        if(R.CONTROL_AF_MODE_CONTINUOUS_VIDEO in focus)
                            set(R.CONTROL_AF_MODE,R.CONTROL_AF_MODE_CONTINUOUS_VIDEO)
                        set(R.CONTROL_AE_TARGET_FPS_RANGE,mode.rate)
                    }
                    cam.createCaptureSession(listOf(surface),object:CameraCaptureSession.StateCallback(){
                        override fun onConfigured(s:CameraCaptureSession){
                            if(closed){s.close();return}
                            session=s
                            runCatching { applyRequest(); source.capturerObserver.onCapturerStarted(true) }
                                .onFailure { fail("Capture failed. Try another format.") }
                        }
                        override fun onConfigureFailed(s:CameraCaptureSession){if(!closed)fail("Unsupported stream combination")}
                    },Handler(Looper.getMainLooper()))
                }.onFailure { fail("Camera unavailable") }
            }
            override fun onDisconnected(cam:CameraDevice){cam.close();if(!closed) fail("Camera interrupted")}
            override fun onError(cam:CameraDevice,error:Int){cam.close();if(!closed) fail("Camera error $error. Close other camera apps.")}
        },Handler(Looper.getMainLooper()))
    }
    private fun applyRequest(){requireNotNull(session).setRepeatingRequest(requireNotNull(request).build(),null,null)}
    fun control(key:String,value:Double):Double {
        require(value.isFinite())
        val req=requireNotNull(request)
        fun integer():Int {require(value==value.toInt().toDouble());return value.toInt()}
        fun flag():Boolean {require(integer() in 0..1);return value==1.0}
        when(key){
            "torch"->{require(c[C.FLASH_INFO_AVAILABLE]==true);req.set(R.FLASH_MODE,if(flag()) R.FLASH_MODE_TORCH else R.FLASH_MODE_OFF)}
            "zoom"->{require(Build.VERSION.SDK_INT>=30 && c[C.CONTROL_ZOOM_RATIO_RANGE]?.contains(value.toFloat())==true);req.set(R.CONTROL_ZOOM_RATIO,value.toFloat())}
            "iso","shutterUs"->{
                require(c[C.REQUEST_AVAILABLE_CAPABILITIES]?.contains(C.REQUEST_AVAILABLE_CAPABILITIES_MANUAL_SENSOR)==true)
                val isoRange=requireNotNull(c[C.SENSOR_INFO_SENSITIVITY_RANGE])
                val times=requireNotNull(c[C.SENSOR_INFO_EXPOSURE_TIME_RANGE])
                val iso=if(key=="iso") integer() else req.get(R.SENSOR_SENSITIVITY) ?: isoRange.lower
                val nanos=if(key=="shutterUs")integer()*1000L else req.get(R.SENSOR_EXPOSURE_TIME) ?: times.clamp(10_000_000L)
                require(iso in isoRange && nanos in times && nanos<=1_000_000_000L/mode.rate.upper)
                req.set(R.CONTROL_AE_MODE,R.CONTROL_AE_MODE_OFF)
                req.set(R.SENSOR_SENSITIVITY,iso)
                req.set(R.SENSOR_EXPOSURE_TIME,nanos)
                req.set(R.SENSOR_FRAME_DURATION,1_000_000_000L/mode.rate.upper)
            }
            "autoExposure"->{require(flag());req.set(R.CONTROL_AE_MODE,R.CONTROL_AE_MODE_ON)}
            "whiteBalance"->{
                val preset=integer()
                require(preset!=0 && c[C.CONTROL_AWB_AVAILABLE_MODES]?.contains(preset)==true)
                req.set(R.CONTROL_AWB_MODE,preset)
            }
            "exposure"->{require(c[C.CONTROL_AE_COMPENSATION_RANGE]?.contains(integer())==true);req.set(R.CONTROL_AE_EXPOSURE_COMPENSATION,integer())}
            "focus"->{
                require(value in 0.0..(c[C.LENS_INFO_MINIMUM_FOCUS_DISTANCE] ?: 0f).toDouble() && c[C.LENS_INFO_MINIMUM_FOCUS_DISTANCE]!=0f)
                req.set(R.CONTROL_AF_MODE,R.CONTROL_AF_MODE_OFF);req.set(R.LENS_FOCUS_DISTANCE,value.toFloat())
            }
            "autoFocus"->{require(c[C.CONTROL_AF_AVAILABLE_MODES]?.contains(R.CONTROL_AF_MODE_CONTINUOUS_VIDEO)==true);req.set(R.CONTROL_AF_MODE,R.CONTROL_AF_MODE_CONTINUOUS_VIDEO)}
            "aeLock"->{require(c[C.CONTROL_AE_LOCK_AVAILABLE]==true);req.set(R.CONTROL_AE_LOCK,flag())}
            "awbLock"->{require(c[C.CONTROL_AWB_LOCK_AVAILABLE]==true);req.set(R.CONTROL_AWB_LOCK,flag())}
            "stabilize"->{val v=integer();require(v in 0..1 && c[C.CONTROL_AVAILABLE_VIDEO_STABILIZATION_MODES]?.contains(v)==true);req.set(R.CONTROL_VIDEO_STABILIZATION_MODE,v)}
            "rotation"->{require(integer() in listOf(0,90,180,270));adjustment=integer();updateRotation();return value}
            else->error("Unsupported control")
        }
        applyRequest()
        return value
    }
    fun close(){
        closed=true
        displays.unregisterDisplayListener(listener)
        session?.close()
        device?.close()
        helper.stopListening()
        source.capturerObserver.onCapturerStopped()
        surface.release()
        helper.dispose()
    }
}






