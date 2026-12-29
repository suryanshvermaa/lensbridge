# LensBridge app setup

Use the Windows receiver and Android app on the same private network. OBS is optional for a webcam call. For OBS Program preview and remote controls, follow [OBS plugin setup](OBS_PLUGIN_SETUP.md) as well.

## Install or upgrade

1. On Windows 11 x64 24H2 or newer, install the .NET 10 Desktop Runtime x64, Visual C++ x64 runtime and Microsoft Edge WebView2 Runtime if setup reports them missing.
2. Exit LensBridge from its notification area icon. Close the floating monitor, OBS and other camera clients.
3. Run **LensBridge-Setup-x64.msi**. Keep **Virtual camera** selected. Select **OBS Studio input** if you use OBS. Accept the Windows elevation prompt. Start **LensBridge** from the Start menu.
4. On a 64-bit ARM phone running Android 10 or later, install **LensBridge-debug.apk**. The emulator APK is for x86-64 emulators. Keep your existing app data when updating. Back up local masters before uninstalling Android.
5. For a portable receiver, extract **LensBridge-Portable-x64.zip** before running LensBridge.exe. The portable receiver alone does not register the Windows virtual camera or install an OBS plugin. Only run one receiver.

## Pair and stream

1. Connect the laptop and phone to the same Wi-Fi, connect the laptop to the phone hotspot, or use USB tethering.
2. Select the matching adapter in LensBridge on Windows. Avoid VPN and virtual machine adapters. To use OBS controls, configure [the plugin and WebSocket](OBS_PLUGIN_SETUP.md) before pairing.
3. Click **Pair phone**. On Android tap **Scan QR code**, grant camera access and center the entire code. Check the address and choose a lens. Enable **Microphone for OBS** if needed. Tap **Stream** and approve the phone on the PC.
4. Confirm that frames are moving. In a calling app select **LensBridge Camera (Windows Virtual Camera)**. In OBS choose the native LensBridge source for transparency.
5. Closing the Windows dashboard normally keeps it running in the tray. Double-click the tray icon to restore it. Use **Stop** to disconnect or **Exit** to quit.

If pairing times out, generate a new QR. If ICE fails, check that the phone and PC can communicate over the selected network, allow LensBridge through the firewall on the trusted network and pair again. Keep the firewall enabled.

## Adjust the picture

| Setting | Effect |
| --- | --- |
| Android **Capture size** | Enter even dimensions of at least 720 pixels per side. The phone selects a supported sensor mode and center crops. Rotate the phone or use **Rotate 90°**. |
| Windows **Camera style** | Open the button in the preview. Select Rectangle, Square, Circle, Oval, Rounded or Hexagon. Changes appear in the receiver and camera output. |
| **Background** | Choose Follow phone, Original camera, Remove background, Green screen, Remove physical green screen, Blur, Solid color or Photo or video. Background processing runs locally on Windows. |
| **Camera output** | Choose Custom size and enter even dimensions from 64 to 3840 pixels, up to 8,294,400 pixels total. Click **Apply size**. For a circle the width is the diameter, up to 2880 pixels. |
| **Position in OBS** | Set the camera width and select a corner, center or full canvas. See [OBS setup](OBS_PLUGIN_SETUP.md) for access requirements. |
| **Reset style** | Restore the incoming dimensions and follow phone effects. OBS scene transforms remain in place. |

Photos and looping muted videos can be JPEG, PNG, WebP, MP4 or WebM up to 32 MiB. Use **Green screen** to replace the area behind you with green. Use **Remove physical green screen** for a green backdrop already visible in the camera. Transparent corners show the OBS layers below the camera. The Windows webcam has a fixed 1280 × 720 output without transparency.

## Floating monitor

Start **LensBridge Monitor** or select **Floating OBS monitor** in the dashboard. On a machine using the separate per-user build, launch **LensBridge Borderless Monitor**. OBS must be running with the plugin loaded.

- Drag the image to move it. Drag an edge to resize. Double-click to change size.
- Hover over the picture and click **×** to close only the monitor. Right-click or use the monitor tray menu for **Close monitor**.
- Press **Ctrl+Alt+L** to toggle click-through. While locked, unlock first or close it from the tray.
- The monitor hides during Alt+Tab and briefly while Alt or a Windows key is held. Always test a short recording with your actual capture method. Windows capture exclusion cannot cover every recorder.

## Recording and recovery

Use **Record local master** before starting OBS recording. Tap **Finish master** and wait for **Master verified on Windows**. If disconnected, finish the take, reconnect with Studio access and use **Resume or copy master to this PC**. Files arrive in Videos/LensBridge. Install FFmpeg with libx264 on PATH, choose **Review and recover a take** in Windows and preview before exporting. Use the original master for manual editing of changing scenes or complex overlays.
