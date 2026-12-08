# Repository guidance

- Keep ChatOverlay a native WPF shell around the public ChatGPT website.
- Use the .NET CLI and the SDK selected by `global.json`; do not build with the installed Visual Studio Build Tools 2022.
- Keep direct package versions pinned and update NuGet lock files after a successful restore.
- Keep WebView2 user data below `%LOCALAPPDATA%\ChatOverlay\WebView2`, never in the repository or an existing browser profile.
- Treat web content as untrusted. Do not inject scripts, expose host objects, inspect cookies, extract tokens, bypass TLS, or circumvent authentication restrictions.
- Do not log credentials, conversation text, or authentication URLs containing sensitive values.
- Add deterministic unit tests for first-party logic. Do not represent mocked tests as browser integration tests.
- Keep app work within the approved phase scope; do not add always-on-top, frameless, capture-exclusion, screen/audio analysis, or automation features without an approved phase.
