# Contributing

First contributions are welcome. You can improve a setup step, add a regression test, or report a reproducible result for the [compatibility matrix](docs/compatibility.md). Follow the [code of conduct](CODE_OF_CONDUCT.md). Use [private reporting](SECURITY.md) for security issues.

## Make a change

1. Search existing issues and pull requests. Discuss changes to the [pairing protocol](docs/protocol.md), permissions, dependencies or installer before investing in a large patch.
2. Fork the project, clone your fork and run `git switch -c fix/short-description` at the repository root.
3. Keep each commit focused. Match the surrounding style and add a regression test for a bug when practical. Keep temporary QR charts and recordings in ignored `out/`. Inspect `git diff --cached` for private data before committing.
4. Push your branch to your fork and open a pull request against `main`. Describe the user impact, checks run and any untested devices. A draft is welcome if you need help testing hardware.

## Choose checks for your change

These independent checks run from the repository root without a phone, OBS or a camera installation. Use Node.js 22+ for Studio and the .NET 10 SDK for the receiver.

```sh
node --test tests/studio.cjs
dotnet run --project windows/LensBridge.Tests
```

| Area | Where to start | Additional verification |
| --- | --- | --- |
| Phone camera and pairing | `android/app` | In `android`, run `./gradlew assembleDebug` or `.\gradlew.bat assembleDebug` on Windows. Check portrait and landscape for camera changes. |
| Desktop, overlay and effects | `windows/LensBridge.Desktop`, `windows/LensBridge.Overlay` | Build Windows and check the changed controls in a disposable session. |
| Virtual camera, native input and IPC | `windows/LensBridge.VirtualCamera`, `obs-plugin`, `windows/LensBridge.IPC` | Stop active streams first. Run `./scripts/build.ps1` in x64 PowerShell. Synthetic tests share the live channel. |
| Documentation | `.md/`, `docs/` | Preview Markdown and follow the changed links. |

See [build instructions](docs/build-from-source.md) for prerequisites, emulator, integration and installer checks. Use synthetic examples and sanitize screenshots and logs.

## Licensing

By submitting your work you agree to license your original contribution under [GPL-2.0-or-later](LICENSE). Only include material you have permission to contribute. Document new dependencies, models and assets in [third-party notices](THIRD_PARTY_NOTICES.md) and preserve upstream licenses.
