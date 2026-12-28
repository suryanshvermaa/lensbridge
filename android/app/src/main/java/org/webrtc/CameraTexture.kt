package org.webrtc

// Camera2 already applies sensor orientation to SurfaceTexture's transform.
// Undo it before attaching device-relative rotation, as Camera2Session does.
internal fun cameraFrame(frame:VideoFrame,front:Boolean,sensor:Int):VideoFrame {
    val normalized=CameraSession.createTextureBufferWithModifiedTransformMatrix(
        frame.buffer as TextureBufferImpl,front,-sensor
    )
    return VideoFrame(normalized,frame.rotation,frame.timestampNs)
}
