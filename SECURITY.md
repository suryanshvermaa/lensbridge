# Security

LensBridge is experimental. Security fixes target the current main branch. Use trusted devices on a private network and read the [trust model](docs/security.md) before testing.

## Report a vulnerability privately

On GitHub, open **Security → Report a vulnerability**. If unavailable, use a private contact listed by the repository owner. If neither is available, request a private reporting channel in a public issue without describing the flaw. Keep details and fixes out of public issues and pull requests until coordinated disclosure.

Include the affected commit, platform versions, prerequisites, impact and minimal reproduction with synthetic inputs. Remove pairing QR images, tokens, SDP, ICE addresses, OBS credentials, personal media, device IDs and local paths. Avoid uploading raw logs or crash dumps.

If a credential leaks, stop the session, invalidate the exposed credential and notify the maintainer privately. Removing a file from a new commit leaves its earlier versions in history.
