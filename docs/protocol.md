# Control protocol v1
Ordered WebRTC channel controls. Text JSON up to 4096 bytes. Example request
```json
{"version":1,"type":"camera.control","requestId":"test-1","payload":{"property":"zoom","value":2}}
```
camera.control.result echoes requestId and success with appliedValue or error. Acknowledgments reflect accepted capture requests. Sensor readback remains pending. Use 0/1 for torch, mute, aeLock, awbLock and stabilize. Focus uses diopters, exposure uses compensation steps, iso uses sensitivity, shutterUs uses microseconds, whiteBalance uses a supported nonzero AWB mode. Set autoExposure or autoFocus to 1 to reset. Rotation takes 0, 90, 180 or 270. Bitrate sets an upper bound in Mbps. camera.stats carries phone status text.
