# Verification log
Initial inspection found an empty target, VS 18, Windows 11 build 26300, .NET 10, OBS 33.0.3 and a Gradle cache. Shell runs at medium integrity. No active Android SDK or JDK on PATH.

## Foundation and virtual camera
Release x64 built locally with VS 18. Ring test passed with two readers and changing resolution. Pattern published 60 frames with zero reported drops. Direct COM test passed activation, selection, allocation, delivery, monotonic sample times, duration, stop and shutdown for 1280x720 RGB32 and NV12. Black/white samples read 0/255 and 16/235 respectively. MF enumeration returned 2 (absent) before installation. Elevated registration, session-zero mapping, DXGI branch and real client acceptance remain unverified.
