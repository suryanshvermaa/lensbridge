# LensBridge OBS plugin setup

For OBS Studio 33.0.3 x64 on Windows. Start with [app installation](APP_SETUP.md) if you also need the Android app or receiver.

## Install the native input

1. Stop recording and exit OBS. Close the monitor and LensBridge receiver, including its tray icon.
2. Run **LensBridge-Setup-x64.msi**, select **OBS Studio input** and complete setup. The managed DLL is under `C:\ProgramData\obs-studio\plugins\lensbridge-obs\bin\64bit\lensbridge-obs.dll`.
3. Restart OBS in normal mode. In **Sources** click **+ → LensBridge Camera**. Choose Create new and click OK. A blank image is expected until the receiver is publishing video.
4. Start the phone stream. Put the camera above Display Capture or other background layers. Enable phone audio on one LensBridge source only to avoid duplicate sound.

For manual installation without the MSI plugin feature, extract **LensBridge-OBS-33-x64.zip** and place the DLL at the same ProgramData path. Create the directories if needed. Do not also copy the plugin into a second OBS plugin directory. To remove a manual install, close OBS and remove only the manually installed DLL. Use the installer to manage an MSI installation.

## Enable authenticated controls

1. In OBS open **Tools → WebSocket Server Settings**. Enable the server on port **4455** and keep authentication enabled. Use **Show Connect Info** to view the password privately.
2. On the PC open LensBridge. Enable **Share OBS Program and controls** and enter the OBS password. LensBridge connects to 127.0.0.1 on the same computer. The phone never needs the OBS password.
3. Choose the correct network adapter, click **Pair phone**, scan the QR on the phone and approve the intended phone. Re-pair after changing access or the password.
4. Confirm the phone shows the composed Program feed. Test the recording indicator, pause, resume, scene switch and mute on a test scene. Stop the recording before leaving the test.

Only approve trusted phones. Sharing exposes everything visible in Program and allows remote control and master transfers. Do not forward port 4455 to the internet. The overlay and native source can work with WebSocket disabled. Scene controls require WebSocket.

## Size, shape and background from the laptop

1. Open **Camera style** on the Windows receiver preview. Select **Circle** for a round camera or choose a different shape. Adjust **Background** and **Camera output**. The preview controls stay outside the camera frames.
2. Expand **Position in OBS**. Enter a width in canvas pixels, choose a placement and click **Set OBS layout**. A 360-pixel circle in the bottom right is a useful starting point.
3. The layout command targets the first enabled LensBridge camera at the top level of the active Program scene. Unlock it first. The command resets its crop and rotation and fits the picture into the selected box.
4. Alternatively, select the source in OBS and use **Transform → Edit Transform** for manual positioning and scaling. Use the native source for transparent masks. For a physical green screen you can also use an OBS **Chroma Key** filter. Avoid applying two chroma keys to the same feed.

## Check the result

Open the floating monitor from LensBridge. Make a short test recording with the monitor over Display Capture and play it back. The monitor should stay out of the recording on supported capture methods. Hover and click **×** to close it. In click-through mode use the tray menu or press **Ctrl+Alt+L** to unlock.

| Symptom | Check |
| --- | --- |
| Source missing | In **Help → Log Files → View Current Log**, look for lensbridge-obs.dll. Confirm OBS version, normal mode, one DLL copy and a full OBS restart. |
| Source present but camera blank | Check the live Windows preview, scene visibility and source order. Run one receiver in the same Windows session as OBS. |
| Monitor waiting for OBS | Check that the updated native plugin is loaded. Restart OBS and reopen the monitor if needed. |
| Program visible but controls offline | Verify port 4455, authentication, the current password and the Windows sharing switch. Pair again. |
| No **Camera style** button | Exit the older receiver in the tray and launch the updated Windows receiver. Installing only the plugin does not update the receiver. |
