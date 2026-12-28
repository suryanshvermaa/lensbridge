package org.webrtc

import android.media.MediaCodecInfo
import android.media.MediaCodecList

// The pinned WebRTC SDK filters software MediaCodec implementations out of
// HardwareVideoEncoderFactory. Reuse its AVC wrapper, with byte-buffer input,
// when Android exposes no hardware AVC encoder (including the stock emulator).
internal class SoftwareAvc private constructor(val codec:MediaCodecInfo, private val color:Int): VideoEncoderFactory {
    companion object {
        fun find():SoftwareAvc? {
            for (codec in MediaCodecList(MediaCodecList.REGULAR_CODECS).codecInfos) {
                if(!codec.isEncoder || codec.isHardwareAccelerated || "video/avc" !in codec.supportedTypes) continue
                val caps=codec.getCapabilitiesForType("video/avc")

                val color=MediaCodecUtils.selectColorFormat(MediaCodecUtils.ENCODER_COLOR_FORMATS,caps) ?: continue
                return SoftwareAvc(codec,color)
            }
            return null
        }
    }
    override fun getSupportedCodecs()=arrayOf(H264Utils.DEFAULT_H264_BASELINE_PROFILE_CODEC)
    override fun createEncoder(info:VideoCodecInfo):VideoEncoder? {
        if(!info.name.equals("H264",true)) return null
        return HardwareVideoEncoder(MediaCodecWrapperFactoryImpl(),codec.name,VideoCodecMimeType.H264,
            null,color,info.params,2,0,BaseBitrateAdjuster(),null)
    }
}


