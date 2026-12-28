# Compatibility
| Client | Result |
|---|---|
| libobs 33.0.3 x64 | D3D11 raw video and source PCM callbacks passed with synthetic data on two instances |
| OBS recording, DirectShow | Unverified |
| Meet in Chrome and Edge | Unverified |
| Teams, Zoom, Discord | Unverified |
| Windows Camera and Firefox | Unverified |
| Android 11 emulator x86_64 | Camera2 QR scan, TLS, H.264, rotation and control acknowledgment passed |
| Installed LensBridge Camera | NV12 720p sample readback passed through Windows Media Foundation |
| Physical Android over Wi-Fi or tethering | Unverified |

For each client record version, OS, negotiated format, output motion, orientation, interruption, resume and clean release. Repeat with camera permissions off. Run 30-minute and two-hour sessions and compare handle count and working set.

