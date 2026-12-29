# LensBridge Studio 0.2

## Set up

1. Exit the existing LensBridge tray instances and OBS before upgrading. Run the x64 MSI and select the **OBS Studio input** feature. Install the ARM64 APK on the phone. Start OBS normally, then add **LensBridge Camera** to the Program scene. The plugin supplies the composed feed even when that scene uses other sources.
2. For control, open **Tools → WebSocket Server Settings** in OBS. Enable the server on port 4455 and keep authentication enabled. Allow local connections only if possible. LensBridge connects to loopback. Do not share the password or expose the port to the internet.
3. In LensBridge on Windows enable **Share OBS Program and controls**, enter the OBS password, then pair. Only approve your own phone. The session can see everything in Program, change scenes, start or stop recordings, mute inputs and send large recordings to disk. The password stays on Windows. Turning off sharing stops the session.
4. On Android select a lens. Use **Capture size** while streaming to enter even dimensions, at least 720 pixels on each side. LensBridge selects a supported sensor mode, center crops and scales, then follows device rotation. The master keeps the sensor mode and orientation at take start. The network encoder can reduce stream dimensions independently. Finish the take before changing camera or sensor size.
5. Close the Windows dashboard to continue in the tray. Double-click the tray icon to restore it. Choose **Stop** or **Exit** to end the session. Run only one receiver.

## Monitor and control

The native plugin samples the OBS main mix and stereo peaks on demand. The return video uses a second WebRTC track on the approved connection. It is limited to a 640-pixel long edge, 15 fps and 850 kbps. The bars show mix peaks. No Program audio is played back on the phone. The phone can use fullscreen or Android picture-in-picture. Back exits fullscreen.

Drag to move or pinch to resize the first enabled, unlocked LensBridge source in the active scene. Select crop mode and pinch inward for symmetric cropping. **Fit** resets the crop and fits inside the canvas. Nested groups and rotated or locked sources may need adjustment in OBS. Controls use the OBS v5 protocol. The microphone buttons cover Windows audio input and LensBridge sources. The native plugin and OBS WebSocket are separate. Video still works with WebSocket off.

Open **LensBridge Monitor** from Start or **Floating OBS monitor** from the dashboard or tray. The monitor shows edge-to-edge video. Drag the image to move it, drag an edge to resize with the original aspect ratio, and double-click to switch size. Right-click for click-through, size and close controls. Ctrl+Alt+L toggles that mode when available. Double-click the monitor tray icon to unlock. The window stays above normal desktop windows. It checks Windows display affinity before showing video. Some capture tools, exclusive fullscreen and hardware recorders can bypass or ignore it. Make a short test recording with your actual capture source before relying on exclusion.

## Backdrop and Director

Choose **Backdrop** for Windows processing. Original bypasses processing. Green replaces the background with green. Chroma removes a physical green backdrop. Transparent emits alpha to the native OBS input. Blur, Solid and Media use a person mask. The video or photo picker accepts MP4, WebM, PNG, JPEG or WebP up to 32 MiB. Clips loop muted. Set softness and subject threshold on the phone and review the result in Program. The Windows virtual camera has no alpha channel. Keep the camera visible in Program to see the result.

**Director** starts in Manual. Map activities to your own scenes. Try Suggest first, then Automatic. MediaPipe person coverage and hand landmarks run locally at reduced resolution. Rules estimate writing from fingertip motion near a pinch, product display from hand size and position, speaking from phone audio peaks, a demo from recent PC input and absence from low person coverage. Scores are heuristic strengths. Loud noise, gestures, quiet speech, other people and unusual framing can cause false switches. The microphone must be enabled for speaking detection. The detector does not inspect keystrokes, read screen contents or identify objects. Missing scene mappings do nothing. Manual scene changes suspend switching for the cooldown. Use manual privacy controls for sensitive content.

## Local master and recovery

Start **Record local master** on the phone before recording in OBS. Enable phone microphone before pairing for a separate 48 kHz mono PCM track. The Android app keeps a high-bitrate MP4 in its app-specific Movies/Masters directory. It can continue after ICE failure as long as camera access and storage remain available. An abrupt app kill or power loss may leave an unfinalized file. Phone microphone data depends on the WebRTC audio device continuing to supply samples. Finishing the master while paired starts a verified transfer. Wait for **Master verified on Windows** before stopping the stream. After a lost session, finish the master, stop streaming, pair again, then use **Resume or copy master to this PC**. Older takes require explicit selection to avoid sending them to a different PC.

Windows saves files under Videos/LensBridge. Partial files resume from their byte offset and become final only after SHA-256 validation. Keep free space on both devices. Uninstalling the APK may remove local masters. Back up takes first. The local master is the unprocessed camera without Program graphics or background effects.

Install FFmpeg with libx264 on PATH. Choose **Review and recover a take** and select a transferred MP4. Export the master directly with its PCM audio, or choose an OBS recording to repair. LensBridge estimates clock skew using the lowest round-trip sample, logs decoded stalls over 500 ms, transport statistics and scene metadata, and suggests an output rectangle for straightforward top-left, uncropped sources. A positive offset means the master started after OBS. Check the timing against a clap. Use Preview to render up to eight seconds around the first gap, then export a new copy.

Repair retains the existing Program outside the gap and outside the replacement rectangle. Leaving the rectangle empty replaces the full frame during gaps. The default keeps OBS audio. Choosing phone audio replaces the soundtrack when PCM is available. Review any region where graphics overlap the camera. Pauses, scene changes, moving or cropped sources and missing layers can require manual editing. The tool does not reconstruct hidden layers or repair every isolated dropped frame. If the Windows process itself dies there may be no gap marker. The intact phone master can still be exported.

## Resource use and checks

On an 8 GB machine start at 1280 × 720, keep unused effects off and avoid running an emulator and a build during recording. One worker handles local inference and drops pending inference frames. Native capture stops shortly after the last monitor stops requesting frames. Test on the intended device, especially concurrent hardware encoders, PiP, heating and capture exclusion.

Run `scripts/vision.ps1` before standalone desktop builds to fetch hash-pinned assets. The main build script does this automatically. Run `node --test tests/studio.cjs`, `dotnet run --project windows/LensBridge.Tests -- --ffmpeg` and, with OBS closed, `python tests/program.py A:\obs-studio\bin\64bit`. Run the emulator probe with argument `vision-check` to execute both models. For a phone pairing test set LB_STUDIO_TEST=1 and LB_DECODE_ONLY=1 on the test probe. Its transferred files stay under TestMasters beside the probe.
