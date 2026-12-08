# OVERLAY-005D — Capture Protection acceptance

## Accepted baseline (user-reported)

The user reports the following accepted OVERLAY-006/006A and OVERLAY-005D results. These have not been independently reproduced in this editing session:

- Debug tests: 133/133 passed, zero failed or skipped.
- Release tests: 133/133 passed, zero failed or skipped.
- Performance sampler tests: 20/20 passed.
- OVERLAY-006 manual functional acceptance: 9/9 passed.
- Final OVERLAY-005D functional acceptance: 8/8 passed.
- Formatting, Debug/Release compilation, and the NuGet vulnerability audit passed.
- Windows Capture Protection screenshot compatibility was demonstrated.
- Reported performance reference: startup to browser reveal 2.18 seconds; expanded idle CPU 0.27%; collapsed idle CPU 0.01%; Hide Conversation idle CPU 0.30%; expanded private memory 543.12 MB; collapsed private memory 499.64 MB; Hide Conversation private memory 518.61 MB. These are user-reported values; process attribution for the private-memory figures was not specified. They are a reference snapshot, not a before/after comparison, and do not establish an optimization or extended stability result.

## Local automated verification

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
git diff --check
```

Expected: locked restore completes without unapproved dependency changes, format verification reports no changes, Debug and Release compile with warnings as errors, all 133 tests pass, and the dependency audit reports no vulnerable NuGet packages. The 133-test and screenshot results above are user-reported. Mocked native API tests are first-party state tests, not Windows capture integration tests.

The approved Windows feature gate is Windows 10 version 2004/build 19041 or later. Tests also exercise older version values through a deterministic version policy. Local compile and tests do not establish screen capture compatibility.

## Manual compatibility procedure

Use a non-sensitive demonstration page and ordinary Windows capture features only. Record Windows edition/build, ChatOverlay build configuration, capture method, and result for each step. Do not test against assessment monitoring or attempt to defeat tools that disregard the Windows API.

1. On Windows 10 2004/build 19041 or later, open Settings and confirm Capture Protection is unchecked by default and status reads **Capture Protection: Off**.
2. Leave Capture Protection off. Confirm ChatOverlay and the public demonstration page render locally and appear in a normal screenshot or screen recording.
3. Enable Capture Protection. Confirm the status says Windows accepted the request, then test a normal Windows screenshot and a normal screen recording. Record whether the main ChatOverlay window and its WebView2 content are absent, blanked, or visible. Do not treat a successful API call as a pass for all capture tools.
4. While enabled, confirm local ChatOverlay rendering remains normal. Use Settings, collapse/restore, Always on top, global shortcut, and WebView2 navigation; verify the feature does not reload or recreate the browser or affect authentication/session continuity.
5. Toggle Hide Conversation independently in both directions. Confirm it still hides/restores the WebView2 surface without changing Capture Protection's checkbox or status, and that capture affinity remains independently requested.
6. Disable Capture Protection. Confirm status reports Off after Windows accepts the reset and that the window is again visible in the same capture method.
7. Restart with Capture Protection enabled and confirm the saved preference is applied during native window initialization before the main window is shown. Restart with it disabled and confirm no affinity is requested.
8. On an unsupported Windows version, confirm enabling remains a visible requested preference but status reports unsupported/not applied. Do not try `WDA_MONITOR` as a fallback.
9. Exercise normal app close and reopen. Confirm clean shutdown and no stale affinity on a newly created window.

Record every capture route separately because behavior may differ by API, GPU path, remote-support implementation or OS revision. If WebView2 remains visible for any tested route, document that limitation accurately; do not add another exclusion mechanism to bypass that route.

## Acceptance status

Capture Protection is **accepted based on user-reported 005D evidence**. The reported screenshot demonstrates compatibility for the capture route used; it does not establish universal compatibility across every recorder, GPU path or remote-support tool. Microsoft states display affinity works only while DWM composes the desktop and provides no strict security/DRM guarantee. See [the capture-protection boundary](../security/capture-protection.md).
