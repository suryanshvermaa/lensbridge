# Third-party software

LensBridge code and the OBS input are distributed under GPL-2.0-or-later. See LICENSE. Keep all upstream notices when redistributing sources or binaries.

* windows/LensBridge.VirtualCamera adapts [Simon Mourier's VCamSample](https://github.com/smourier/VCamSample/tree/58b6d4b0e0c2c97fdffd66d23e7c8da6b89f570d), MIT. Full text is in that directory's LICENSE. The fork changes the CLSID, frame source, layout, pacing and state handling.
* [OBS Studio](https://github.com/obsproject/obs-studio/tree/33.0.3) 33.0.3 headers, GPL-2.0-or-later. OBS itself is supplied by the user. The import library is generated from the listed exports.
* [WIL](https://github.com/microsoft/wil) 1.0.260126.7 and [QRCoder](https://github.com/codebude/QRCoder) 1.8.0 use MIT. Microsoft Windows SDK, Windows App SDK and WebView2 components have their own Microsoft redistribution terms.
* Kotlin, AndroidX, Gradle and ZXing core 3.5.3 use Apache 2.0. [WebRTC Android](https://github.com/webrtc-sdk/android) 144.7559.15 packages native WebRTC and third-party codecs. Review its upstream BSD notices and third-party license inventory before distribution.

* Google MediaPipe Tasks Vision 0.10.22-rc.20250304, Apache 2.0, and the Google MediaPipe Selfie Segmenter and Hand Landmarker model bundles. Asset URLs and hashes are pinned in scripts/vision.ps1. Inference runs locally. FFmpeg is supplied separately by the user.

These are development bundles. Finish the transitive binary notice and source-offer review before publishing. No release has been published.
