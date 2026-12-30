<p align="center"><img src="assets/lensbridge.png" width="104" height="104" alt="LensBridge icon"></p>
<h1 align="center">LensBridge</h1>

<p align="center"><a href="CONTRIBUTING.md">Contribute</a> · <a href="docs/build-from-source.md">Build from source</a> · <a href="LICENSE">GPL-2.0-or-later</a></p>

An experimental, local Android webcam pipeline for Windows 11 and OBS Studio. No account or cloud service is required. One phone per desktop session. **Hardware acceptance is open.** See [verification](PROGRESS.md) and the [compatibility matrix](docs/compatibility.md).

```mermaid
flowchart LR
  Camera2 --> WebRTC
  WebRTC -->|H.264 and optional Opus| WebView2
  WebView2 -->|BGRA| Bridge
  Bridge --> OBS
  Bridge --> FrameServer
  WebView2 -->|PCM| OBS
  WinUI -->|DataChannel| Camera2
```

## Studio 0.2

Start with the [app setup guide](.md/APP_SETUP.md) and [OBS plugin setup guide](.md/OBS_PLUGIN_SETUP.md).

See the [Studio guide](docs/studio.md) for Android Program monitoring, OBS controls, background effects, local masters, FFmpeg recovery, scene suggestions and the floating Windows monitor. Select the OBS feature during MSI setup. Enable sharing before pairing to grant Studio access.

## Try the development build

1. Use Windows 11 x64 build 26100 or newer with the .NET 10 Desktop Runtime, Visual C++ x64 runtime and Edge WebView2 Runtime. Close OBS and calling apps. Double-click LensBridge-Setup-x64.msi, accept the license, leave Virtual camera selected and optionally enable OBS Studio input for OBS 33.0.3 x64. Choose Install and approve elevation. Open LensBridge from Start. Remove the MSI through Settings → Apps → Installed apps using the same Windows account.
2. The following ZIP instructions are an alternative for users without the MSI. Do not mix installers. Open elevated x64 PowerShell in the extracted folder as the intended user. Run `./Install.ps1`. Append `-ObsRoot 'A:\obs-studio'` with your actual OBS 33.0.3 installation directory for the optional plugin. Close OBS first. Add `-LaunchAtLogin` only if desired. To remove, close all clients and run the installed Uninstall.ps1 from Program Files/LensBridge as the same administrator. Registration and removal still require validation.
3. Install the debug APK on an ARM64 Android 10+ phone with hardware H.264. Grant camera access. Microphone access is optional. Choose the same private Wi-Fi network or enable Android USB tethering and select that adapter in Windows. USB debugging is unnecessary.
4. Select the PC address and **Pair phone**. Scan within two minutes. Check the address, choose the lens and capture mode, tap **Stream** and approve the phone IP on the PC. Pair again after a disconnect.
5. Choose **LensBridge Camera** in your calling app or add the native input in OBS. Select close-to-tray to keep receiving. Stop explicitly to release the phone session. Physical fallback is off until an eligible USB camera is selected and enabled in WinUI.

See [camera controls](docs/protocol.md), [OBS](docs/obs-plugin.md), [build instructions](docs/build-from-source.md), [performance](docs/performance.md) and [troubleshooting](docs/troubleshooting.md).

The virtual camera outputs 1280×720 at 30 fps. OBS receives decoded dimensions. Capture requests do not guarantee encoder or network throughput. Start with 720p30. Multi-phone, saved pairing, discovery and automatic reconnection remain open.

## Contributing

New contributors can run the Studio tests with Node.js 22+ from the repository root using `node --test tests/studio.cjs`. No camera or OBS installation is needed. See the [contributor guide](CONTRIBUTING.md) for first tasks, component checks and pull requests.

Follow the [code of conduct](CODE_OF_CONDUCT.md) and [report security issues privately](SECURITY.md). LensBridge uses [GPL-2.0-or-later](LICENSE). Retain [third-party notices](THIRD_PARTY_NOTICES.md).


