# ChatOverlay 1.0.0 — Personal-use release

**Release status:** ACCEPTED_FOR_PERSONAL_USE  
**Application acceptance:** OVERLAY-007 — INSTALLED_APPLICATION_ACCEPTED  
**Release date:** 2026-12-08  
**Platform:** Windows x64; .NET 10 self-contained WPF deployment.

## What is included

ChatOverlay is a native WPF desktop shell hosting the public ChatGPT website in WebView2. It uses the user's existing website account and authenticated session; it does not use the OpenAI API. The release includes a compact desktop window, floating launcher, system-tray controls, global shortcut, always-on-top preference, Hide Conversation, Capture Protection request/status, and persistent application-owned browser profile and preferences.

Navigation is restricted by the app's HTTPS origin policy. Web content is treated as untrusted: no scripts or host objects are injected, and the app does not inspect cookies, extract tokens, or access private APIs.

## Requirements

- Windows x64 on an operating system version supported by .NET 10. Windows 10 support is limited to Enterprise/LTSC editions under the .NET support matrix.
- Microsoft Edge WebView2 Evergreen Runtime. It is a separate prerequisite; the installer checks for it and provides Microsoft's download guidance if missing. ChatOverlay Setup does not bundle or install the runtime.
- .NET is self-contained in the published application. No .NET SDK or shared .NET runtime is required on the target machine.
- Installation is per-user under `%LOCALAPPDATA%\Programs\ChatOverlay` and does not request administrator elevation.

## Install

Use `artifacts/installer/ChatOverlay-Setup-1.0.0-x64.exe`. Optionally verify it with the SHA-256 value below before running. The installer offers an optional desktop shortcut and a one-time post-install launch. It does not install startup registration. Close ChatOverlay normally before installing or upgrading; setup does not terminate a running instance.

The application stores its WebView2 profile, preferences, and diagnostics in `%LOCALAPPDATA%\ChatOverlay`. It does not reuse Edge or Chrome profiles. Normal uninstall is intended to preserve this user data, but upgrade, reinstall, and uninstall data-preservation journeys have not been verified for this release.

## Release artifacts

Checksums below were read from the existing artifacts and verified by `scripts/verify-release.ps1 -Version 1.0.0` during OVERLAY-007C. The release verifier exited successfully, validating 480 published files and the installer sidecar.

| Artifact | Path | Size | SHA-256 |
|---|---|---:|---|
| Self-contained application executable | `artifacts/publish/win-x64/ChatOverlay.exe` | 171,520 bytes | `762332c2d38f1f7278aba39cd360170885ec7a16b8c14298f317a4a3f221906d` |
| Publish file manifest | `artifacts/checksums/ChatOverlay-Publish-1.0.0-win-x64.sha256` | 48,631 bytes | `76f6fd8736bfd59dc985ecfb9f2f289e6eb0766b103a75b5c1394d8c9cc95259` |
| Inno Setup installer | `artifacts/installer/ChatOverlay-Setup-1.0.0-x64.exe` | 53,880,960 bytes | `5af3a34dde3abbefc707ae4598434dfa0f1103dbe4e610dec48c87833dfc75e6` |
| Installer checksum sidecar | `artifacts/checksums/ChatOverlay-Setup-1.0.0-x64.exe.sha256` | 99 bytes | `1cd920ac78b36d3c340c25ffd81d3e118df6fc3890eee833744abcce9ce97760` |

The executable metadata is product version `1.0.0`, file version `1.0.0.0`. The installer and application are unsigned (`NotSigned`); checksums establish file integrity relative to these values, not publisher identity or trust.

Verify the installer hash in PowerShell from the repository root:

```powershell
Get-FileHash .\artifacts\installer\ChatOverlay-Setup-1.0.0-x64.exe -Algorithm SHA256
```

To check the complete release package, run `.\scripts\verify-release.ps1 -Version 1.0.0`. This is a verification-only operation.

## Verification and limitations

The user reports that locked restore, runtime-specific lock correction, formatting, Debug/Release builds, Debug/Release tests (133/133 each with no failed or skipped tests), performance sampler tests (20/20), package vulnerability audit, self-contained publishing, Inno Setup 7.1.1 compilation, and release artifact verification succeeded. The user also reports that all 18 installed-application checks in the [release checklist](release-checklist.md) passed. Those build/test/compiler and runtime acceptance results are user-reported. The checksum and release structure were additionally verified during OVERLAY-007C.

This release is accepted for personal use only. Outstanding limitations:

- Upgrade, reinstall, and uninstall data-preservation journeys remain unverified.
- Extended stability testing is incomplete.
- Capture Protection compatibility is limited to demonstrated capture methods and supported Windows behavior; universal capture exclusion is not claimed.
- Missing-WebView2 prerequisite handling was not tested on a separate machine.
- The Inno Setup compiler reports a deprecated architecture identifier warning. Inno Setup 7.1.1 is subject to its non-commercial licensing restriction.
- No committed Git baseline exists.
- Artifacts are unsigned and may trigger Windows publisher trust or SmartScreen warnings.

See [installation guidance](installation.md), [packaging details](packaging.md), [acceptance checklist](release-checklist.md), and [OVERLAY-007 acceptance record](../acceptance/overlay-007.md).
