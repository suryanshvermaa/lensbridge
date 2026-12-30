<p align="center">
  <img src="assets/lensbridge.png" width="104" height="104" alt="LensBridge icon">
</p>

<h1 align="center">LensBridge</h1>

<p align="center"><strong>Turn your Android phone into a webcam for Windows and OBS.</strong></p>

<p align="center">
  <a href="https://github.com/suryanshvermaa/lensbridge/releases/latest/download/LensBridge-Setup-x64.msi"><img src="https://img.shields.io/badge/Windows_Installer-MSI-0969da?style=for-the-badge" alt="Download Windows installer (MSI, x64)"></a>
  <a href="https://github.com/suryanshvermaa/lensbridge/releases/latest/download/LensBridge-debug.apk"><img src="https://img.shields.io/badge/Android-APK-16794c?style=for-the-badge&amp;logo=android&amp;logoColor=white" alt="Download Android app (debug APK, ARM64)"></a>
  <a href="https://github.com/suryanshvermaa/lensbridge/releases/latest/download/LensBridge-OBS-33-x64.zip"><img src="https://img.shields.io/badge/OBS_Plugin-ZIP-6842b5?style=for-the-badge&amp;logo=obsstudio&amp;logoColor=white" alt="Download OBS Studio 33 plugin (ZIP, x64)"></a>
</p>

Install the **Windows MSI** on your PC and the **Android APK** on your phone. The MSI includes the optional OBS plugin. Use the **OBS ZIP** for manual installation only.

<p align="center">
  <a href="https://github.com/suryanshvermaa/lensbridge/releases">Releases</a> ·
  <a href="#quick-start">Quick start</a> ·
  <a href="#with-obs">With OBS</a> ·
  <a href="CONTRIBUTING.md">Contribute</a>
</p>

Set your phone up as a face camera, overhead desk camera, or product camera. Pair it with your PC by scanning a QR code. The camera stream stays on your local network and requires no account or cloud service.

```mermaid
flowchart TD
    Phone["Android phone<br/>Choose a lens and scan the QR code"]
    PC["Windows receiver<br/>Preview and style your camera"]
    Webcam["Video calls<br/>Select LensBridge Camera"]
    OBS["OBS Studio<br/>Add LensBridge Camera as a source"]
    Phone -->|"Live camera over your local network"| PC
    PC --> Webcam
    PC --> OBS
```

## Quick start

**What you need.** A 64-bit ARM phone running Android 10 or newer with hardware H.264 encoding, and a Windows 11 x64 PC running 24H2 or newer. The PC needs the .NET 10 Desktop Runtime, Visual C++ x64 runtime, and Edge WebView2 Runtime. OBS is optional for video calls.

| Step | What to do |
| --- | --- |
| **1. Install** | Run **LensBridge-Setup-x64.msi** on the PC. Keep **Virtual camera** selected and add **OBS Studio input** if you use OBS. Install **LensBridge-debug.apk** on your phone. The APK uses a debug signing key. Back up local recordings before uninstalling an older build. |
| **2. Connect** | Use the same private Wi-Fi, connect the PC to your phone hotspot, or use USB tethering. Open LensBridge on Windows and select the matching network adapter. |
| **3. Pair** | Click **Pair phone** on Windows. Tap **Scan QR code** on Android, scan within two minutes, then choose a lens and tap **Stream**. Approve the phone on your PC. |
| **4. Go live** | Check that the preview moves on Windows. In your video app, select **LensBridge Camera**. In OBS, add **LensBridge Camera** from the Sources menu. |

Start at 1280 × 720 at 30 fps. You can enter a custom **Capture size** on Android. The Windows virtual webcam outputs 720p at 30 fps, while the native OBS input can use the decoded feed dimensions and transparency.

The Windows receiver can keep streaming from the system tray when you close the dashboard. Choose **Stop** to disconnect or **Exit** to quit. See the [app setup guide](.md/APP_SETUP.md) for installer options, camera settings, and pairing help.

## With OBS

The native plugin targets **OBS Studio 33.0.3 x64**. To see the final OBS scene on your phone and control it remotely, enable authenticated OBS WebSocket and turn on **Share OBS Program and controls** in LensBridge before pairing. Follow the [OBS setup guide](.md/OBS_PLUGIN_SETUP.md).

| Feature | What you can do |
| --- | --- |
| **Program preview and remote controls** | Watch the composed OBS output on your phone in fullscreen or picture-in-picture. See audio meters and recording status, start or pause recording, switch scenes, mute inputs, and move, resize, or crop the LensBridge source. |
| **Background Studio** | Remove or blur your background, use chroma key, or add a color, photo, or video. On Windows, choose a camera shape such as circle or rounded rectangle and set the output size. Use the native OBS source for transparency. |
| **Floating monitor** | Keep a borderless OBS preview on top of your Windows apps. Hover and click **×** to close it. Test capture exclusion with a short recording using your capture method. |
| **Recording recovery** | Record a local master on the phone while streaming. Resume the transfer after reconnecting, then use FFmpeg to preview and export repairs to a new file. Complex scene changes and overlays may need manual editing. |
| **AI Production Director** | Use local activity detection to suggest or switch between configured scenes. Choose automatic, suggestion-only, or manual mode. |

See the [Studio guide](docs/studio.md) for detailed controls and limitations.

## Help and project status

LensBridge is experimental and supports one phone per Windows session. Generate a new QR code after a disconnect. Check [troubleshooting](docs/troubleshooting.md) if pairing stalls or the preview stays blank. See the [compatibility matrix](docs/compatibility.md) and [verification notes](PROGRESS.md) for tested and unverified setups.

## Contribute

Setup feedback, compatibility reports, and pull requests are welcome. Start with the [contributor guide](CONTRIBUTING.md), [build instructions](docs/build-from-source.md), or [architecture overview](docs/architecture.md).

LensBridge is licensed under [GPL-2.0-or-later](LICENSE). See the [third-party notices](THIRD_PARTY_NOTICES.md), [code of conduct](CODE_OF_CONDUCT.md), and [private security reporting policy](SECURITY.md).
