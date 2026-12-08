# ChatOverlay V1.0.0 release checklist

## Release verification

The user reports successful locked restore, runtime-specific lock regeneration, formatting verification, Debug and Release compilation, Debug and Release tests (133/133 each; zero failed or skipped), performance sampler tests (20/20), clean dependency vulnerability audit, self-contained win-x64 publishing, Inno Setup 7.1.1 installer compilation, and artifact/checksum verification.

During OVERLAY-007C, `scripts/verify-release.ps1 -Version 1.0.0` was independently run and exited successfully. It verified the 480-file publish manifest, x64 architecture, version metadata, required .NET/WPF/WebView2 files, installer checksum, and unsigned status. See [release notes](release-notes-1.0.0.md) for paths, sizes, and SHA-256 values.

## Installed application acceptance — user-reported

The user explicitly confirmed these 18 checks passed:

- [x] Installation completes successfully.
- [x] Installation does not require administrator elevation.
- [x] ChatOverlay appears in Windows Installed Apps.
- [x] Start menu shortcut launches ChatOverlay.
- [x] Desktop shortcut works when selected.
- [x] Application icon displays correctly.
- [x] ChatGPT opens with the existing authenticated session.
- [x] Existing preferences are preserved.
- [x] Existing conversations load and new responses stream.
- [x] Always-on-top functionality works.
- [x] Floating launcher collapses and restores the window.
- [x] Global keyboard shortcut works.
- [x] System tray controls work.
- [x] Hide Conversation works independently.
- [x] Capture Protection setting and status work as documented.
- [x] Single-instance enforcement works.
- [x] Application closes cleanly.
- [x] Installed application launches again after closing.

These are user-reported runtime acceptance results, not independently reproduced by the documentation task.

## Outstanding limitations — not accepted as completed checks

- [ ] Upgrade and reinstall data-preservation journeys are unverified.
- [ ] Normal uninstall data-preservation journey is unverified.
- [ ] Extended stability testing is incomplete.
- [ ] Capture Protection compatibility is limited to demonstrated capture methods and supported Windows behavior; universal capture exclusion is not claimed.
- [ ] Missing-WebView2 prerequisite handling has not been tested on a separate machine.
- [ ] The Inno Setup compiler reports a deprecated architecture identifier warning.
- [ ] A committed Git baseline is outstanding; no files were staged or committed.
- [ ] Inno Setup 7.1.1 compiler use is subject to its non-commercial licensing restriction.
- [ ] The application and installer are unsigned; Windows may show publisher trust or SmartScreen warnings.

Do not begin broader distribution or describe the full installation lifecycle as verified until these limits are resolved or explicitly accepted for that distribution scope. V1.0.0 is **ACCEPTED_FOR_PERSONAL_USE**; OVERLAY-007 is **INSTALLED_APPLICATION_ACCEPTED**.

## Reproduction commands

From the repository root in PowerShell:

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

The commands above reproduce build outputs; the accepted V1.0.0 release artifacts already exist. Do not rerun publish or installer build when preserving those exact artifacts. Never run the installer over a working installation as an unattended build step.
