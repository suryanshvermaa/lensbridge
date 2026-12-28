# Build from source
Use x64 PowerShell, VS 2026 with Desktop C++, Windows 11 SDK 28000, CMake 4.4, Git and .NET 10. Run `./scripts/build.ps1 -Integration -ObsBin 'A:\obs-studio\bin\64bit'` from the repository. Omit ObsBin without OBS or Python. Stop active LensBridge sessions before tests since synthetic publishers share the production channel. The script fetches pinned OBS headers and WIL, then builds the native targets, tests and Windows hosts.

For the APK use JDK 17, Android SDK 35, build tools 34.0.0 and ANDROID_HOME. Run `./gradlew assembleDebug` inside android or add -Android to the Windows build. Gradle 8.9 and AGP 8.5.2 warn about API 35. For signed builds set LB_KEYSTORE, LB_KEY_ALIAS, LB_STORE_PASSWORD and LB_KEY_PASSWORD through your secret manager and run assembleRelease. Verify the result with apksigner.

Run `./scripts/package.ps1 -Android` after both builds. The out directory contains development ZIPs, APK and checksums. CI uploads artifacts only. No publishing or signing credentials are included.
