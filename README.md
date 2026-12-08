# ChatOverlay

ChatOverlay is a Windows x64 WPF desktop shell that hosts the public ChatGPT website in Microsoft WebView2. It uses the user's normal website sign-in and does not use the OpenAI API.

## Requirements

- Windows x64.
- .NET SDK 10.0.404 (selected by `global.json`; patch roll-forward is allowed).
- Microsoft Edge WebView2 Evergreen Runtime.
- PowerShell 7 or Windows PowerShell 5.1.
- Network access to `https://api.nuget.org/v3/index.json` for first restore.

## Setup and commands

Run from the repository root in PowerShell:

```powershell
./scripts/restore.ps1
./scripts/build.ps1 -Configuration Debug
./scripts/build.ps1 -Configuration Release
./scripts/test.ps1
./scripts/verify-format.ps1
./scripts/run.ps1
./scripts/audit.ps1
```

The scripts work from any current directory, validate the SDK selected by `global.json`, set process-only .NET CLI and NuGet cache paths under `.local-tooling/`, and restore with the repository `NuGet.Config`. Normal restore uses `--locked-mode`; after an intentional dependency update use `./scripts/restore.ps1 -UpdateLockFiles` and review the lock-file changes. No administrator rights or permanent environment changes are required. Run restore before build/test/format because those scripts use `--no-restore`.

## Performance measurement

Use `./scripts/measure-performance.ps1 -Scenario 'Expanded idle' -Configuration Auto -DurationSeconds 60` to sample the discovered ChatOverlay build and descendant WebView2 processes. Run `./scripts/test-measure-performance.ps1` for deterministic sampler regression tests. Procedures and interpretation limits are documented in `docs/performance/baseline.md`.

## Release packaging

**ChatOverlay 1.0.0 — ACCEPTED_FOR_PERSONAL_USE. OVERLAY-007 — INSTALLED_APPLICATION_ACCEPTED.** The accepted installer is `artifacts/installer/ChatOverlay-Setup-1.0.0-x64.exe`; verify its SHA-256 using `docs/release/release-notes-1.0.0.md` before running it. Installation is per-user under `%LOCALAPPDATA%\Programs\ChatOverlay` and does not request elevation. Windows x64 and Microsoft Edge WebView2 Evergreen Runtime are required. The self-contained package includes .NET, but the WebView2 Runtime is separate and must already be installed; setup detects it and shows Microsoft's download guidance if it is missing. Do not treat the Edge browser alone as proof the runtime is installed.

The application hosts the public ChatGPT website and uses the user's existing authenticated session. It provides a floating launcher, system-tray controls, global shortcut, always-on-top, Hide Conversation, and a best-effort Windows Capture Protection request. Capture exclusion is limited to demonstrated methods and supported Windows behavior. The installer and application are unsigned; Windows may show publisher trust or SmartScreen warnings.

The release is accepted for personal use. Upgrade and uninstall data-preservation journeys, extended stability, and the missing-WebView2 prerequisite journey on a separate machine remain unverified. Inno Setup 7.1.1 has a deprecated architecture identifier warning and a non-commercial licensing restriction. A committed Git baseline is outstanding. See [release notes and verified checksums](docs/release/release-notes-1.0.0.md), [packaging](docs/release/packaging.md), [installation](docs/release/installation.md), [release checklist](docs/release/release-checklist.md), and [OVERLAY-007 acceptance](docs/acceptance/overlay-007.md).

## Architecture

- `src/ChatOverlay`: native WPF shell, WebView2 host, navigation and profile policy.
- `tests/ChatOverlay.Tests`: deterministic tests for first-party policy, settings migration, presentation actions, and shortcut registration coordination.
- `scripts`: repeatable restore, build, test, format and launch commands.
- `docs`: architecture decisions and manual acceptance procedure.

The WebView2 user data directory is `%LOCALAPPDATA%\ChatOverlay\WebView2`. It is application-owned and separate from Chrome and Edge user profiles. WebView2 owns persistence inside this directory.

The app enforces one instance per user in the current Windows logon session using a SID-scoped named mutex. A subsequent launch attempts to restore and foreground the existing `ChatOverlay` window. The mutex is released on application exit. This design does not coordinate separate simultaneous Windows logon sessions.

Browser process recovery is bounded to two automatic controller recreations. Renderer exits trigger a page reload. Recovery reuses the same profile and restores only a safe `chatgpt.com/c/...` path without query or fragment; otherwise it returns to the ChatGPT home page. No navigation URL is written to disk. If recovery is exhausted, the user can retry manually. Temporary network failures show an error and require user retry. Unsent drafts and interrupted responses are not guaranteed to survive. A detected WebView2 Evergreen update produces a tray notice and never interrupts an active session.

Presentation preferences are stored in `%LOCALAPPDATA%\ChatOverlay\presentation-settings.json`. The app retains the always-on-top preference, Capture Protection request, and global shortcut enabled state and combination. Capture Protection is off by default and requests Windows `WDA_EXCLUDEFROMCAPTURE` for the main ChatOverlay window on Windows 10 version 2004/build 19041 or later. Settings distinguish the requested preference from the last confirmed native API result. Version 1 and 2 settings migrate to version 3; older settings leave Capture Protection disabled. The default shortcut is Ctrl+Alt+Space. Launcher position, window geometry, and opacity are not persisted. The expanded window uses 480 × 720 DIP defaults; launcher placement is initially 16 DIP from the bottom-right of the expanded window's monitor work area. A dragged launcher position is kept in memory for repeated collapse and restore during the current run and resets to the default on the next launch. Window opacity is fixed at 100%. The browser profile is separate and remains under `%LOCALAPPDATA%\ChatOverlay\WebView2`.

The notification-area icon provides Open, Collapse, Always on top, Hide Conversation, Settings, and Exit actions. Double-clicking it restores the main window. The floating launcher also provides Settings. Settings is a single native WPF window. Hide Conversation hides the WebView2 control and shows a neutral panel while preserving the same browser session. Capture Protection separately asks Windows to exclude the main ChatOverlay window from supported capture APIs. Windows may reject the request, and a successful API response does not guarantee exclusion by every capture method. Share only the intended application window instead of broadcasting the entire desktop where the meeting software permits it. The global shortcut uses `RegisterHotKey` with a message-only window and `MOD_NOREPEAT`; it does not install a keyboard hook. Reserved and unsupported combinations are rejected. If a new registration conflicts, ChatOverlay attempts to restore the previous registration and reports whether rollback succeeded. Windows may reserve additional combinations or another application may acquire a shortcut after it has been configured.

## Security and navigation

Embedded top-level navigation is HTTPS-only and restricted to the exact origins `https://chatgpt.com:443` and `https://auth.openai.com:443`. Untrusted redirects are blocked. Eligible direct user links to other HTTPS origins require a native confirmation that displays the origin before opening the system browser; sensitive URL shapes are blocked. User-initiated trusted popups use a separate WebView2 in the same environment/profile. Other popups are blocked. See [navigation policy](docs/security/navigation-policy.md); supported social sign-in top-level hosts remain a manual compatibility check rather than a wildcard trust rule.

Non-user-initiated browser permission requests are denied. User-initiated requests use WebView2's default consent behavior and preserve its profile-managed user choices; the application never sets a permission to Allow. Downloads retain WebView2's user-facing save dialog, and uploads remain the normal website file picker flow. DevTools and web messaging are disabled. No host objects, injected scripts, cookie access, token extraction or private APIs are used. WebView2's normal TLS validation remains enabled.

Navigation failures and browser process failures are presented in the window without logging credentials, URL query strings, or conversation content. The browser profile is persistent and contains sensitive sign-in state, so protect the Windows account and do not copy or commit that directory.

## Dependencies

- Microsoft.Web.WebView2 `1.0.4370.26` (stable, pinned).
- Microsoft.NET.Test.Sdk `17.14.1`, xunit `2.9.3`, xunit.runner.visualstudio `3.1.4`, coverlet.collector `6.0.4` from the existing xUnit template.

Package versions are declarations. They become restored dependencies only after `scripts/restore.ps1` succeeds. `packages.lock.json` files are generated and retained after restore.

## Limitations

The global shortcut responds while the main window is collapsed because its native message target is independent of the window's visibility. The shortcut and tray icon are registered per running process and are released during application shutdown. Browser initialization, authentication, ChatGPT conversations, and rendering require manual desktop acceptance on the target machine. Unit tests exercise first-party state and registration coordination; they do not verify native hotkey delivery, notification-area behavior, or WebView2 runtime integration.

See [manual acceptance](docs/acceptance/manual-browser.md), [OVERLAY-005B acceptance](docs/acceptance/overlay-005b.md), [OVERLAY-006 acceptance](docs/acceptance/overlay-006.md), [OVERLAY-005D Capture Protection acceptance](docs/acceptance/overlay-005d.md), and the architecture records in `docs/decisions/`.

Security architecture, findings, origin policy, permission policy, remediation status and privacy limits are documented in the [threat model](docs/security/threat-model.md), [source review](docs/security/security-review.md), [remediation register](docs/security/security-remediation.md), [navigation policy](docs/security/navigation-policy.md), [browser permissions](docs/security/browser-permissions.md), [privacy boundaries](docs/security/privacy-boundaries.md), and [Capture Protection boundaries](docs/security/capture-protection.md).
