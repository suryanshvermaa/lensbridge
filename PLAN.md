# LensBridge delivery plan
1. Bootstrap Windows x64 CMake, .NET and Android builds, frame ABI, synthetic publisher and repeatable tests.
2. Adapt the MIT VCamSample COM source. Exercise enumeration, streaming and removal in an elevated installation and a regular client.
3. Build the Kotlin foreground camera sender and capability picker. Check camera permissions, lens changes and interruption on hardware.
4. Connect the endpoints with pinned local TLS, short-lived pairing and WebRTC. Verify malformed inputs, expiry and network loss.
5. Publish decoded frames once. Verify multiple readers, controls and orientation.
6. Build libobs async input against matching headers and verify a recording with sound.
7. Package, test tray, fallback and installation lifecycle. Run compatibility and endurance matrix.
8. Gate multi-camera, GPU sharing, local recording and effects on measured single-camera reliability.
Each milestone records evidence and open checks in PROGRESS.md. No external publication.
