# OVERLAY-007 — Windows Packaging and Release

## Accepted application baseline (user-reported)

The user reports that OVERLAY-005D is accepted with 133/133 Debug tests and 133/133 Release tests passed, zero failures or skips, successful restore/format/build/audit, WebView2 screenshot compatibility demonstrated for a tested route, and all eight final functional acceptance checks passed. The user also reports the previously recorded 20/20 OVERLAY-006A sampler checks and accepts the OVERLAY-006/006A performance evidence. These results have not been independently reproduced in this packaging phase. They do not establish universal capture compatibility or extended stability.

## Implemented packaging design

- Product version 1.0.0; Windows x64.
- Self-contained `.NET 10` WPF Release deployment using the SDK in `global.json` and the locked NuGet graph.
- WebView2 Evergreen SDK assemblies are included, but the Microsoft Evergreen Runtime is an external prerequisite and is never bundled or installed by ChatOverlay Setup.
- No trimming, Native AOT, or single-file publishing.
- Inno Setup per-user installer under `%LOCALAPPDATA%\Programs\ChatOverlay`, with a stable AppId, Start menu shortcut, optional desktop shortcut and optional post-install launch.
- Existing application data remains separate and is preserved by normal uninstall.
- Generated application icon has 16, 24, 32, 48, 64, 128 and 256 pixel entries.
- SHA-256 manifest for every publish file and a SHA-256 sidecar for the installer.
- Unsigned artifacts unless an authorized signing certificate is later configured.

## Local verification commands

From the repository root in normal PowerShell:

```powershell
.\scripts\restore.ps1
.\scripts\format.ps1
.\scripts\verify-format.ps1
.\scripts\build.ps1 -Configuration Debug
.\scripts\test.ps1 -Configuration Debug
.\scripts\build.ps1 -Configuration Release
.\scripts\test.ps1 -Configuration Release
.\scripts\audit.ps1
.\scripts\test-measure-performance.ps1
.\scripts\publish.ps1 -Version 1.0.0
.\scripts\build-installer.ps1 -Version 1.0.0
.\scripts\verify-release.ps1 -Version 1.0.0
```

The scripts retain process-only CLI/cache settings and use repository paths, `global.json`, and `NuGet.Config`. `build-installer.ps1` requires `ISCC.exe`.

## Manual acceptance

Use [the installed-app acceptance checklist](../release/release-checklist.md#installed-application-acceptance) for fresh installation, standard-user scope, shortcuts/icons, existing session and settings, browser functions, single-instance behavior, upgrades, uninstall data preservation, and trust warnings. Test upgrades on a separate test account/profile before touching the user's working installation.

## Current results and limitations

The packaging definition and scripts are implemented. The user reports successful V1.0.0 packaging and confirms that all 18 installed-application acceptance checks passed; the artifact verifier also passed during OVERLAY-007C. Upgrade, reinstall, and uninstall data-preservation journeys remain unverified, as do extended stability, a separate-machine missing-WebView2 scenario, and broader distribution readiness. Capture Protection remains limited to demonstrated methods and supported Windows behavior. The application and installer are unsigned, and no files were staged or committed.

**OVERLAY-007 — INSTALLED_APPLICATION_ACCEPTED. OVERLAY-007C closes V1.0.0 for personal use. Full distribution and installation lifecycle verification remain outstanding.**

## OVERLAY-007A — Runtime-specific lock correction

The publish restore requested `win-x64`, but the application lock file had been generated without runtime identifiers. NuGet therefore rejected locked restore with NU1004 before publishing.

The selected strategy is to declare `win-x64` in the application project's `RuntimeIdentifiers`. This keeps ordinary development builds framework-dependent while allowing NuGet to lock the app's runtime-specific graph. The test project does not publish an app host and retains its framework-only lock graph. Publish restore now supplies `SelfContained=true`, matching the subsequent self-contained publish invocation. The existing `scripts/restore.ps1 -UpdateLockFiles` command remains the only lock regeneration workflow; normal restore and publish stay locked.

OVERLAY-007A is accepted based on user-reported local verification: runtime-specific lock regeneration produced framework and win-x64 graphs, WebView2 remained pinned at `1.0.4370.26`, ordinary locked restore passed before and after publish, formatting passed, Debug and Release builds passed, both test runs passed 133/133, the audit found no vulnerable packages, and self-contained win-x64 publish plus its SHA-256 manifest succeeded. These results have not been independently reproduced here.

Run these commands from the repository root in normal PowerShell. First regenerate through the repository workflow, inspect the app lock-file diff, and confirm direct package versions remain unchanged. Then the rest of the regression sequence verifies that ordinary and runtime-specific restores coexist:

```powershell
.\scripts\restore.ps1 -UpdateLockFiles
.\scripts\restore.ps1
.\scripts\build.ps1 -Configuration Debug
.\scripts\test.ps1 -Configuration Debug
.\scripts\build.ps1 -Configuration Release
.\scripts\test.ps1 -Configuration Release
.\scripts\audit.ps1
.\scripts\publish.ps1 -Version 1.0.0
.\scripts\restore.ps1
```

The previously reported OVERLAY-007 restore, formatting, Debug/Release builds, 133/133 tests per configuration, 20/20 sampler tests, and clean audit remain accepted baseline evidence. OVERLAY-007A acceptance additionally covers the successful locked runtime restore and publish, as reported by the user.

## OVERLAY-007B — Inno Setup compiler compatibility

The user reported Inno Setup 7.1.1 rejecting `UninstallDisplayVersion` as an unknown `[Setup]` directive. That directive has been removed. `AppVersion={#AppVersion}` remains the authoritative application version metadata; Inno Setup uses `AppVersion` for the Add/Remove Programs Version field. Existing `AppVerName`, `VersionInfoVersion`, `VersionInfoProductVersion`, executable version checks, and installer filename version metadata are retained.

Static review found the remaining directives and Pascal Script constructs consistent with the official Inno Setup documentation: `PrivilegesRequired=lowest` keeps installation per-user/non-elevated, x64 architecture directives match the payload, `InitializeSetup`/`PrepareToInstall`/`InitializeUninstall` are supported events, and `ExecAndCaptureOutput`, `StrToVersion`, registry read functions, shortcut declarations, and post-install launch flags are documented. The user reports that Inno Setup 7.1.1 compilation succeeded after removing the unsupported directive.

After that earlier tool-environment limitation, the user reported successful Inno Setup 7.1.1 compilation and release verification. The current workspace contains the installer and checksum sidecar; `scripts/verify-release.ps1 -Version 1.0.0` was run successfully during OVERLAY-007C. It verified all 480 publish files and reported installer size 53,880,960 bytes and SHA-256 `5af3a34dde3abbefc707ae4598434dfa0f1103dbe4e610dec48c87833dfc75e6`. The installer signature is `NotSigned`. The deprecated Inno Setup architecture identifier warning remains outstanding.

Run the following in normal PowerShell from the repository root:

```powershell
.\scripts\build-installer.ps1 -Version 1.0.0
.\scripts\verify-release.ps1 -Version 1.0.0
```

The user reports that both commands succeeded locally. They are retained for reproducibility; do not regenerate or install the accepted artifacts as part of documentation closure.

## OVERLAY-007C — V1.0.0 personal-use release closure

**V1.0.0 — ACCEPTED_FOR_PERSONAL_USE**

**OVERLAY-007 — INSTALLED_APPLICATION_ACCEPTED**

The user reports successful locked restore, formatting, Debug/Release builds, Debug/Release test runs (133/133 each, no failures or skips), sampler tests (20/20), clean dependency audit, self-contained win-x64 publish, Inno Setup 7.1.1 compilation, and release artifact/checksum verification. The user also explicitly reports that all 18 installed-application checks in `docs/release/release-checklist.md` passed. These runtime and build/test results are user-reported acceptance evidence.

During this documentation task, the existing artifacts were read without regeneration. `scripts/verify-release.ps1 -Version 1.0.0` exited 0 and verified 480 publish files, PE architecture, product/file versions, included runtime/WebView2 files, publish manifest, and installer checksum. Artifact paths, sizes, and checksums are recorded in `docs/release/release-notes-1.0.0.md`.

Closure is for personal use only. Upgrade and uninstall data-preservation journeys, extended stability, and the missing-WebView2 prerequisite flow on a separate machine remain unverified. Capture Protection results apply only to the demonstrated capture methods and supported Windows behavior. The installer and application are unsigned. The Inno Setup 7.1.1 architecture identifier deprecation warning and compiler non-commercial licensing restriction remain disclosed. A committed Git baseline is still outstanding; no files were staged or committed.
