# ChatOverlay Windows packaging

## Release design

ChatOverlay 1.0.0 is published as a self-contained `win-x64` .NET 10 WPF application directory, then wrapped in an Inno Setup installer executable. The publish operation uses the SDK selected by `global.json`, the existing pinned NuGet dependencies, locked restore, and the repository `NuGet.Config`. It does not publish tests, source, local tooling, credentials, or user/browser data.

The publish is intentionally not trimmed, Native AOT, or single-file. WPF and WebView2 remain ordinary files in the application directory. .NET and Windows Desktop runtimes are included in the self-contained deployment, so the target does not need the .NET SDK or shared .NET runtime. The Microsoft WebView2 Evergreen Runtime remains a separate prerequisite and is not bundled.

Release outputs are local only:

```text
artifacts/
  publish/win-x64/ChatOverlay.exe
  installer/ChatOverlay-Setup-1.0.0-x64.exe
  checksums/ChatOverlay-Publish-1.0.0-win-x64.sha256
  checksums/ChatOverlay-Setup-1.0.0-x64.exe.sha256
```

The checksum manifest covers each published application file. A separate sidecar covers the installer. `verify-release.ps1` checks both, along with PE architecture, version metadata, included frameworks, WebView2 assemblies/loader, and excluded development/user-data files. The scripts refuse to overwrite an existing publish directory or installer; move or remove only the generated output being replaced.

The project version defaults to `1.0.0`. Stable `major.minor.patch` values can be supplied to publish and installer scripts, and must match between them. Assembly and file versions use a fourth component of zero. The executable and main window use the generated multi-resolution icon in `assets/ChatOverlay.ico`; `scripts/generate-app-icon.py` regenerates it using only Python's standard library. The mark is an original ChatOverlay speech-bubble design and does not use OpenAI branding.

## Inno Setup and installer behavior

Inno Setup 7.1.1 x64 compiled the accepted V1.0.0 installer, as reported by the user. The compiler is a build-time prerequisite only; users do not need it to install ChatOverlay. The compiler reports a deprecated architecture identifier warning, retained as an outstanding limitation. Its non-commercial licensing restriction applies to the compiler. See [official Inno Setup downloads](https://jrsoftware.org/inno-setup/downloads) and [per-user privileges](https://jrsoftware.org/inno-setup/documentation/topic_setup_privilegesrequired.htm).

`installer/ChatOverlay.iss` uses a stable AppId so later builds with the same identity are treated as upgrades. Install is per-user to `%LOCALAPPDATA%\Programs\ChatOverlay`, does not request elevation, registers an uninstall entry in Installed Apps, and creates a Start menu shortcut. A desktop shortcut is optional and unchecked by default. The completion page offers an optional one-time launch. No startup entry, service, or scheduled task is installed.

The installer checks the WebView2 Evergreen Runtime registration values documented by [Microsoft for 64-bit Windows](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution#detect-if-a-webview2-runtime-is-already-installed). If missing, it blocks installation and directs the user to Microsoft's download page; it does not download or install the runtime. The full Microsoft Edge browser is not used as a substitute for this runtime check.

Setup and uninstall check for a process named `ChatOverlay.exe`. They stop and ask the user to close ChatOverlay normally, and fail closed if process enumeration cannot be completed. They do not terminate/restart the app, interfere with browser work, or permit Inno Setup's Restart Manager to close it automatically. This filename check can conservatively block if an unrelated process uses the same executable name.

Only the published application directory is installed. User data remains in `%LOCALAPPDATA%\ChatOverlay`, including the dedicated WebView2 profile and sign-in session, presentation settings, and bounded diagnostics. The installer never reads or packages that directory. The uninstaller has no user-data deletion rule, so normal uninstall preserves it. No separate user-data removal option is provided.

## Signing, support and scope

No authorized ChatOverlay signing certificate is configured or supplied for this release. The executable and installer are unsigned unless a later authorized signing process is added. Windows may show publisher trust or SmartScreen warnings. Do not disable Windows security controls; a successful build or checksum does not establish publisher trust.

The installer has a technical minimum of Windows 10 build 14393 x64. Product support remains limited to Windows x64 versions currently supported by .NET 10; Microsoft's current support matrix notes Windows 10 support is limited to Enterprise/LTSC versions. Capture Protection specifically requires Windows 10 version 2004/build 19041 or later and remains best-effort. Evergreen WebView2 updates independently.

The repository currently has no committed Git baseline: project files remain untracked. This was recorded rather than resolved; no files were staged or committed for this release work. The V1.0.0 artifact sizes and verified SHA-256 values are listed in [release notes](release-notes-1.0.0.md).

See [installation](installation.md), [release checklist](release-checklist.md), and [OVERLAY-007 acceptance](../acceptance/overlay-007.md).
