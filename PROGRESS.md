# Verification log
Initial inspection found an empty target, VS 18, Windows 11 build 26300, .NET 10, OBS 33.0.3 and a Gradle cache. Shell runs at medium integrity. No active Android SDK or JDK on PATH.

## Foundation and virtual camera
Release x64 built locally with VS 18. Ring test passed with two readers and changing resolution. Pattern published 60 frames with zero reported drops. Direct COM test passed activation, selection, allocation, delivery, monotonic sample times, duration, stop and shutdown for 1280x720 RGB32 and NV12. Black/white samples read 0/255 and 16/235 respectively. MF enumeration returned 2 (absent) before installation. Elevated registration, session-zero mapping, DXGI branch and real client acceptance remain unverified.

## Android and transport
ARM64 debug APK built and APK v2 signature verified. Local build used cached Gradle artifacts and the CRC-checked manifest, classes and ARM64 entries from WebRTC 144.7559.15 plus ZXing. The full clean Maven restore and release signing remain unverified. ADB listed zero devices. No phone tests. Target SDK 35 is behind the requested current SDK.
TLS loopback passed valid and invalid token paths, pin match, approval, expiry and framing. Synthetic WebRTC integration passed on Windows with H.264, audio and a control message. An actual Android-to-Windows call is outstanding.

## Desktop and OBS
Both Windows hosts built in Release. WinUI integration ran in a separate build. libobs 33.0.3 rendered expected BGRA through D3D11 on two sources and delivered nonzero audio callbacks. Recording, sync, external virtual camera selection, physical fallback and long sessions are unverified. Installer syntax checked only. See docs/compatibility.md.

## Open scope
Additional virtual output formats and rates, hardware encoder recovery, full camera controls, NSD, persistent pairing, bounded reconnection, complete metrics and logs, settings persistence, installer lifecycle checks, full OBS properties and end-to-end reliability remain open. Multi-camera, local master recording, GPU shared textures, third-party SDK and AI remain gated. No production release.

## Windows MSI
Built the x64 WiX installer with desktop and virtual camera selected by default and OBS optional. Final WiX ICE validation, Windows Installer AppSearch and LaunchConditions, administrative extraction and extracted WinUI startup passed locally. The development MSI is unsigned. Interactive installation, OBS discovery from ProgramData, camera registration and uninstall still require elevated testing.

## 0.1.1 emulator and registered camera retest
Supersedes the initial local results above. Rebuilt both ABIs with all entries from the published WebRTC AAR in a local Gradle repository. Verified the APK v2 signatures and respective native ABIs. The phone download remains ARM64. Android 11 x86_64 used the software MediaCodec H.264 path.

The first real scan exposed texture orientation and cropping problems. The first connected test then stalled with mDNS-only WebRTC addresses. With the fixes applied, a real desktop pairing QR supplied through the emulator camera scanned in portrait and landscape. Tested denial and subsequent grant of camera permission, automatic rotation through four positions, a manual quarter turn, front lens switching and release of both cameras. The loopback test harness uses the production receiver with an emulator-only invitation and automated approval. It received 1,330 frames in one run and confirmed a bitrate command. Microphone was off.

The existing installed LensBridge Camera was enumerated and opened via Media Foundation. Synthetic black/white readback passed. During the emulator call 64 of 69 samples matched the portrait chart test at 1280 × 720 NV12. Physical-device optics, actual LAN/firewall behavior, hardware encoder compatibility, MSI upgrade and third-party video-call apps remain unverified.
