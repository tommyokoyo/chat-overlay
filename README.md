# ChatOverlay

<p align="center">
  <img src="assets/ChatOverlay-Logo.png" alt="ChatOverlay speech-bubble logo" width="112">
</p>

<p align="center"><strong>Your ChatGPT workspace, always within reach.</strong></p>

<p align="center">
  <img alt="Version 1.0.0" src="https://img.shields.io/badge/version-1.0.0-5267C3?style=flat-square">
  <img alt="Windows x64" src="https://img.shields.io/badge/platform-Windows%20x64-0078D4?style=flat-square">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4?style=flat-square">
  <img alt="Tests passed: 133 of 133 in Debug and Release" src="https://img.shields.io/badge/tests-133%2F133%20Debug%20%7C%20133%2F133%20Release-passed-2E8B57?style=flat-square">
  <img alt="Accepted for personal use" src="https://img.shields.io/badge/release-accepted%20for%20personal%20use-2E8B57?style=flat-square">
</p>

ChatOverlay is a small Windows desktop app that keeps the **official ChatGPT website** close while you work. It gives ChatGPT its own window, a movable floating launcher, and quick ways to bring the window back without hunting through browser tabs.

<p align="center">
  <img src="docs/images/chatoverlay-expanded.png" alt="Expanded ChatOverlay window with private conversation details redacted" width="700">
</p>
<p align="center"><em>The expanded ChatOverlay window. The conversation title and message text are hidden in this public documentation copy.</em></p>

## Contents

- [Why I built ChatOverlay](#why-i-built-chatoverlay)
- [What you can do](#what-you-can-do)
- [Your ChatGPT account](#your-chatgpt-account)
- [Install and get started](#install-and-get-started)
- [Everyday use](#everyday-use)
- [Privacy and security](#privacy-and-security)
- [Troubleshooting](#troubleshooting)
- [Release status](#release-status)
- [Build from source](#build-from-source)

## Why I built ChatOverlay

I wanted to reach ChatGPT while I was working without constantly switching browser tabs or breaking my train of thought. I started with a small personal experiment and shaped it into a standalone Windows application: one focused window, a launcher I can move out of the way, and a shortcut that brings it back when I need it.

## What you can do

| Feature | How it helps |
|---|---|
| Always-on-top window | Keep ChatGPT visible above other windows when that suits your workflow. |
| Floating launcher | Drag the compact launcher where it is convenient, then click it to restore ChatOverlay. Its dragged position lasts for the current run and resets on the next launch. |
| Collapse and restore | Collapse the browser window without ending the session, then restore it from the launcher, tray, or shortcut. |
| Custom global shortcut | Use `Ctrl+Alt+Space` by default, record another supported combination, or turn the shortcut off in Settings. |
| Persistent sign-in and conversations | Continue using your existing ChatGPT session and open previous conversations through the website. |
| System tray | Open or collapse the app, change Always on top or Hide Conversation, open Settings, or exit. |
| Saved preferences | Keep Always on top, Capture Protection preference, and your shortcut selection between launches. |
| Hide Conversation | Temporarily replace the browser surface with a neutral panel while leaving the browser session open. |
| Optional Capture Protection | Ask Windows to exclude the main ChatOverlay window from supported capture APIs. This is best-effort and may not work with every capture method. |
| Browser recovery | Recover from some WebView2 failures with bounded automatic recovery and a manual retry path. |
| Single-instance behavior | A second launch activates the existing ChatOverlay window in the current Windows logon session. |
| Native Windows installer | Install per-user without an elevation prompt, with an optional desktop shortcut. |

## Your ChatGPT account

ChatOverlay hosts the **official ChatGPT website** using Microsoft WebView2. It uses your existing ChatGPT account and website sign-in:

- No OpenAI API key is needed.
- There are no separate API credits, ChatOverlay subscription, or ChatOverlay account.
- ChatOverlay does not operate a custom backend service.

ChatGPT models, subscriptions, features, and usage limits remain governed by your existing ChatGPT account. ChatOverlay does not provide unrestricted or free access to paid ChatGPT features.

## Install and get started

### Requirements

- **Windows x64** on an operating-system version supported by .NET 10. Current .NET support limits Windows 10 to Enterprise/LTSC editions; see [Microsoft's Windows support matrix](https://learn.microsoft.com/en-us/dotnet/core/install/windows).
- **Microsoft Edge WebView2 Evergreen Runtime.** [Download WebView2 from Microsoft](https://developer.microsoft.com/microsoft-edge/webview2/). Having the Edge browser installed by itself does not confirm that the runtime is available.
- The packaged app is self-contained: you do **not** need the .NET SDK, Visual Studio, Git, PowerShell, or Inno Setup to install and use it.

### Installer

The accepted installer is `artifacts/installer/ChatOverlay-Setup-1.0.0-x64.exe` in the release workspace. A public GitHub Releases download has not been established; the `artifacts/` directory is local build output and may not be present in a source checkout. If you receive the installer separately, use a source you trust and verify its SHA-256 before running it. The installer and application are unsigned, so Windows may show a publisher trust or SmartScreen warning.

Expected installer SHA-256:

```text
5af3a34dde3abbefc707ae4598434dfa0f1103dbe4e610dec48c87833dfc75e6
```

In PowerShell, compare the calculated checksum with the value above:

```powershell
$actual = (Get-FileHash .\artifacts\installer\ChatOverlay-Setup-1.0.0-x64.exe -Algorithm SHA256).Hash.ToLowerInvariant()
if ($actual -ne '5af3a34dde3abbefc707ae4598434dfa0f1103dbe4e610dec48c87833dfc75e6') { throw 'Checksum mismatch' }
$actual
```

### Install and sign in

1. Confirm that the WebView2 Evergreen Runtime is installed. If it is missing, install it from [Microsoft's WebView2 download page](https://developer.microsoft.com/microsoft-edge/webview2/), then start Setup again. ChatOverlay Setup does not install the runtime for you.
2. Run `ChatOverlay-Setup-1.0.0-x64.exe`. Setup installs per-user under `%LOCALAPPDATA%\Programs\ChatOverlay`; administrator elevation is not required.
3. Choose whether to create the optional desktop shortcut. The Start menu shortcut is created by default.
4. Start ChatOverlay from the Start menu or desktop shortcut.
5. Sign in using ChatGPT's normal website flow if needed. ChatOverlay does not ask for or store a separate password.

<p align="center">
  <img src="docs/images/chatoverlay-desktop-shortcut.png" alt="ChatOverlay shortcut on the Windows desktop" width="150">
</p>
<p align="center"><em>The installed desktop shortcut, shown with its ChatOverlay icon.</em></p>

## Everyday use

- **Bring it forward:** click the ChatOverlay taskbar/window entry, the floating launcher, or the tray icon. Double-clicking the tray icon opens the main window.
- **Collapse and restore:** click the title-bar minimize control to show the floating launcher; click and drag the launcher to move it, then click it to restore the app. The launcher menu also has Settings and Exit.
- **Keep it above other windows:** open Settings from the tray menu or launcher menu and toggle **Always on top**. This preference is saved.
- **Use the shortcut:** press `Ctrl+Alt+Space` to toggle ChatOverlay's presentation. To change it, open Settings, choose **Record**, press a modifier combination and a key, and leave **Enable global shortcut** on. Use **Restore default shortcut** to return to `Ctrl+Alt+Space`, or turn the shortcut off. Windows or another app may reserve a combination.
- **Hide the browser surface:** turn on **Hide Conversation** in Settings or the tray menu; use the same control to restore it. This does not sign you out or close the browser session.
- **Exit completely:** choose **Exit ChatOverlay** from the tray menu or floating-launcher menu.

<p align="center">
  <img src="docs/images/chatoverlay-floating-launcher.png" alt="Circular ChatOverlay floating launcher on the desktop" width="280">
</p>
<p align="center"><em>The floating launcher remains available after the main window collapses.</em></p>

<p align="center">
  <img src="docs/images/chatoverlay-settings.png" alt="ChatOverlay Settings showing Always on top, Hide Conversation, Capture Protection, and shortcut controls" width="540">
</p>
<p align="center"><em>Settings keep the window, privacy, and shortcut controls together.</em></p>

<p align="center">
  <img src="docs/images/chatoverlay-system-tray-menu.png" alt="ChatOverlay notification-area menu with Open, Collapse, Always on top, Hide Conversation, Settings, and Exit" width="340">
</p>
<p align="center"><em>The tray menu provides quick access to the same presentation and privacy controls.</em></p>

Settings also includes **Capture Protection**. It is off by default; see [Privacy and security](#privacy-and-security) before enabling it.

## Privacy and security

- **Website-managed sign-in:** authentication and session state are managed by the ChatGPT website in a dedicated WebView2 profile at `%LOCALAPPDATA%\ChatOverlay\WebView2`. This profile is separate from Chrome and Edge profiles. Preferences are stored in `%LOCALAPPDATA%\ChatOverlay\presentation-settings.json`.
- **Local diagnostics:** the startup log is `%LOCALAPPDATA%\ChatOverlay\Logs\startup.log`. Do not share the browser profile, credentials, or private conversations. If reporting a problem, share only relevant diagnostic lines after reviewing and redacting them.
- **Navigation and links:** embedded navigation is limited to the app's approved HTTPS origins. Eligible user-opened external links ask for confirmation and then open in the system browser. See [navigation policy](docs/security/navigation-policy.md).
- **Permissions:** non-user-initiated browser permission requests are denied. User-initiated prompts remain under WebView2's normal consent flow; the app does not silently grant browser permissions. See [browser permission policy](docs/security/browser-permissions.md).
- **Transport and integration:** standard TLS validation remains enabled. ChatOverlay does not inject scripts, expose a native JavaScript bridge, inspect cookies, extract credentials/tokens, or use private APIs.

### Hide Conversation and Capture Protection are different

**Hide Conversation** changes what ChatOverlay displays: it hides the WebView2 surface and shows a neutral panel while preserving the same browser and session.

**Capture Protection** is an optional request to Windows using `SetWindowDisplayAffinity` (`WDA_EXCLUDEFROMCAPTURE`) for the **main application window**. It is disabled by default and requires Windows 10 version 2004/build 19041 or later. Windows and individual capture methods may not honor it consistently. It does not bypass monitoring, recording, or assessment systems and is not universal capture protection. See [Capture Protection boundaries](docs/security/capture-protection.md) and [privacy boundaries](docs/security/privacy-boundaries.md).

<p align="center">
  <img src="docs/images/chatoverlay-capture-protection.png" alt="Capture Protection enabled in ChatOverlay Settings, with Windows-accepted status and a warning that capture methods may still expose content" width="540">
</p>
<p align="center"><em>This demonstrates the enabled setting and reported Windows status. The user reported compatibility on a tested capture route; it is not proof of universal capture exclusion.</em></p>

## Troubleshooting

| Problem | What to try |
|---|---|
| ChatOverlay does not start | Check that another instance is not already running in the tray. Confirm WebView2 Evergreen Runtime is installed. If needed, review `startup.log` and share only redacted, relevant lines. |
| Setup says WebView2 is missing | Install the [Evergreen Runtime from Microsoft](https://developer.microsoft.com/microsoft-edge/webview2/), then rerun Setup. This flow has not been tested on a separate missing-runtime machine. |
| ChatGPT stays on the loading or error surface | Check connectivity, wait briefly, and use the app's Retry control. Complete sign-in through the normal ChatGPT website. Browser recovery is bounded; some interrupted responses or unsent drafts may not be recoverable. |
| Shortcut does not work | Another application or Windows may own the combination. Open Settings from the tray or launcher, choose a different shortcut, or disable it. |
| A second launch appears to do nothing | ChatOverlay enforces one instance per user in the current Windows logon session and attempts to foreground the existing window. Check the tray if it is collapsed. |
| Conversation content is hidden | Turn off **Hide Conversation** from Settings or the tray menu. This feature does not end the session. |

When reporting an issue, include the ChatOverlay version, Windows version, and steps to reproduce. Never send your WebView2 profile, passwords, authentication data, or private conversation content. See [privacy guidance](docs/security/privacy-boundaries.md).

## Release status

**V1.0.0 — ACCEPTED_FOR_PERSONAL_USE**

The user reports 133/133 Debug tests, 133/133 Release tests, 20/20 performance sampler tests, all 18 installed-application checks, a clean dependency audit, successful packaging, and successful compiler verification. During release closure, the release verifier independently verified the existing 480-file publish payload and installer checksum. See the [release notes and checksums](docs/release/release-notes-1.0.0.md) and [acceptance record](docs/acceptance/overlay-007.md). Passing tests and one accepted runtime setup do not establish complete security or universal compatibility.

Outstanding limits are documented: the app and installer are unsigned; upgrade, reinstall, and uninstall data-preservation journeys and extended stability remain unverified; the missing-WebView2 flow has not been tested on a separate machine; Capture Protection varies by Windows behavior and capture method; broader Windows compatibility remains unverified; and the Inno Setup 7.1.1 compiler has a deprecated architecture identifier warning and a non-commercial licensing restriction. A committed Git baseline is also outstanding.

## Build from source

### Developer prerequisites

- Windows x64 and PowerShell 5.1 or later.
- Git and the **.NET 10 SDK selected by `global.json`** (currently SDK `10.0.404`).
- Network access to the configured NuGet source for package restoration.
- WebView2 Evergreen Runtime to run the desktop application.
- Inno Setup 7.1.1 only to build the Windows installer. Its compiler licensing is restricted to non-commercial use.

Visual Studio and Visual Studio Build Tools are not required; use the .NET CLI. The packaged application does not require source-build tools.

### Clone and build

Replace `<repository-url>` with the repository's clone URL:

```powershell
git clone <repository-url>
cd chat-overlay
.\scripts\restore.ps1
.\scripts\build.ps1 -Configuration Debug
.\scripts\run.ps1 -Configuration Debug
.\scripts\test.ps1 -Configuration Debug
.\scripts\build.ps1 -Configuration Release
.\scripts\test.ps1 -Configuration Release
.\scripts\verify-format.ps1
.\scripts\audit.ps1
```

Normal restore uses the checked-in NuGet configuration and locked dependency graph. Build, test, formatting verification, and audit scripts use `--no-restore`; restore first. To intentionally update locks after a dependency change, run `.\scripts\restore.ps1 -UpdateLockFiles` and review the diff. Package versions are pinned; do not update them as part of an ordinary build.

To run the deterministic performance sampler tests, use `.\scripts\test-measure-performance.ps1`. For local sampling instructions, see the [performance baseline](docs/performance/baseline.md).

### Build a release package

Release scripts resolve the repository and SDK relative to their own locations. They refuse to overwrite existing release output:

```powershell
.\scripts\publish.ps1 -Version 1.0.0
.\scripts\build-installer.ps1 -Version 1.0.0
.\scripts\verify-release.ps1 -Version 1.0.0
```

See [packaging](docs/release/packaging.md), [installation](docs/release/installation.md), and the [release checklist](docs/release/release-checklist.md).

### Repository map

| Path | Contents |
|---|---|
| `src/ChatOverlay` | WPF shell, WebView2 hosting, navigation policy, and Windows integration. |
| `tests/ChatOverlay.Tests` | Deterministic tests for first-party application logic. |
| `scripts` | Restore, build, test, formatting, audit, run, performance, and packaging workflows. |
| `docs/decisions` | Architecture decisions. |
| `docs/security` | Threat model, navigation, permissions, and privacy boundaries. |
| `docs/performance` | Measurement method and performance findings. |
| `docs/release` | Installation instructions, packaging, checklist, and release notes. |

## Project information

Created by **tommyokoyo**.

No `LICENSE` file is included. This repository does not declare an open-source license or grant commercial redistribution rights; contact the author for permission before redistributing the software.

ChatOverlay is an independent project and is not affiliated with, endorsed by, or sponsored by OpenAI or Microsoft. ChatGPT and Microsoft WebView2 are products and marks of their respective owners.
