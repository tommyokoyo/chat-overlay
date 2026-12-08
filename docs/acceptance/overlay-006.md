# OVERLAY-006 acceptance and verification

## Accepted prior evidence

The user reported and accepted this baseline before the OVERLAY-006 source changes:

- 117 Debug tests and 117 Release tests passed, with zero failed or skipped.
- The performance sampler regression suite passed 20/20 checks.
- Formatting and compilation passed.
- The dependency vulnerability audit reported no vulnerable packages.
- All 9 consolidated OVERLAY-006 manual functional acceptance checks passed.
- The user reported a performance reference snapshot recorded in [baseline.md](../performance/baseline.md).

This report records those results as user-reported. They are not independently reproduced by the current editing session and do not verify the changes made for OVERLAY-006. Later user-reported OVERLAY-005D acceptance (133 tests per configuration and screenshot compatibility for a tested route) is recorded in [005D acceptance](overlay-005d.md); it does not imply universal capture exclusion. See [security closure](../security/security-remediation.md) for current control status.

## User-reported OVERLAY-006 manual acceptance

The user reports that all nine application-level OVERLAY-006 manual functional acceptance checks below passed. This records the user's result; it is not an independent runtime observation by this editing session.

| # | Check | Result |
|---:|---|---|
| 1 | Hide Conversation wording in Settings, tray and neutral surface | PASS — user-reported |
| 2 | Hide/restore retains the same page and authentication without reload | PASS — user-reported |
| 3 | Loading animation stops while hidden/collapsed and resumes during incomplete startup | PASS — user-reported |
| 4 | Ready browser remains visible through collapse/restore; loading surface does not reappear | PASS — user-reported |
| 5 | Hide Conversation during startup does not duplicate navigation or recreate WebView2 | PASS — user-reported |
| 6 | Closing during startup exits without a late-callback crash | PASS — user-reported |
| 7 | Repeated collapse/restore, Settings, Hide Conversation, popup, interruption/recovery, and restart cycles | PASS — user-reported |
| 8 | Extended idle operation showed no unexpected growth or stale UI | PASS — user-reported |
| 9 | Sharing only the intended app window and checking the actual capture flow | PASS — user-reported; this predates OVERLAY-005D and is not an acceptance result for the new Capture Protection setting |

These are functional checks; the performance figures are a separate user-reported reference snapshot and have unknown private-memory process attribution. Neither set is independently reproduced in this workspace.

## Source changes in this phase

- Renamed the former feature label to Hide Conversation throughout user-facing text and first-party identifiers while keeping the session-only behavior and the same WebView2 instance/profile.
- Suspended the startup spinner animation while the window is invisible or Hide Conversation is active; visibility restoration resumes it only if startup is still loading.
- Removed the duplicate settings write performed on collapse. Persisted preference changes and shutdown save remain.
- Added duration markers for settings load, WebView2 environment creation, and controller initialization.
- Added `scripts/measure-performance.ps1`, performance procedure and optimization review.
- Added deterministic spinner-state tests.

At the time this record was first written, compilation, formatting, and test status for these edits was **pending local PowerShell verification**. The user later reported a final OVERLAY-005D run of 133/133 tests in each configuration, successful formatting/build/audit, and the final manual acceptance; see [005D acceptance](overlay-005d.md). Those results have not been independently reproduced here. No new performance measurements were collected by this editing session; the earlier user-reported reference values remain in `../performance/baseline.md`.

## Local verification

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

Expected: restore succeeds in locked mode without lock-file changes; format verification reports no changes; both solution builds complete with warnings as errors; all 117 accepted baseline tests plus the Capture Protection deterministic controller/platform/settings tests pass; audit reports no vulnerable packages. Any failed command is a blocker to marking subsequent source edits verified. The 117-test baseline is user-reported evidence for the previously accepted source only.

## Performance collection

The sampler defaults to automatic configuration discovery. It reports the running PID, executable path, and Debug/Release build where determinable. This matters because ChatOverlay is single-instance: a Debug instance can remain active when `scripts/run.ps1 -Configuration Release` is attempted. The sampler does not launch or switch processes. Launch the desired build normally, then in another PowerShell window run:

```powershell
.\scripts\measure-performance.ps1 -Scenario 'Expanded idle' -Configuration Auto -DurationSeconds 60 -OutputPath "$env:TEMP\chat-overlay-expanded-1.csv"
```

The deterministic script tests cover discovery/selection, configuration mismatch, null records, missing diagnostics/markers, app termination, missing WebView2 descendants, CPU normalization, missing counters, empty summaries, and optional/successful CSV export. They use mocked process and counter records; they do not launch the app. Repeat the performance sampler for `Collapsed idle`, `Hide Conversation idle`, `Active response`, and `Repeated collapse/restore`, changing the label and CSV path. Collect three samples per scenario. Follow [baseline.md](../performance/baseline.md) for cold/warm startup, process attribution, and shutdown timing. The sampler monitors only the validated ChatOverlay executable and its descendant WebView2 processes.

The OVERLAY-006A script test run passed **20 checks, 0 failed** under PowerShell 7.6.9. The module and harness declare PowerShell 5.1 compatibility, but the installed Windows PowerShell 5.1 host refused to run the test script with `AuthorizationManager check failed`; this was not bypassed. This verifies deterministic script logic under PowerShell 7, not a live performance sample.

### OVERLAY-006A correction record

The reported null-method exception is consistent with the original script filtering only the Release executable, finding zero processes when `run.ps1` had left its default Debug instance running, then dereferencing `$initialProcess[0].ProcessId` and calling `StartTime.ToUniversalTime()` on the missing result. The reported output does not include the full stack trace, so this root cause is strongly indicated by the code path rather than independently confirmed from that trace. The process discovery has been changed to enumerate ChatOverlay instances, resolve CIM paths with a `Get-Process.Path` / `MainModule.FileName` fallback, validate the executable against this repository's Debug and Release outputs, and default to a single valid process automatically. It reports discovered PID, path source and configuration. Ambiguous instances require `-ProcessId`; explicit configuration mismatches explain the single-instance constraint. Nothing launches, closes or restarts the application automatically.

The sampler represents unavailable metrics as null/blank and shows per-metric sample coverage; it does not substitute zero for missing counters or process disappearance. Startup log and recognized milestone absence have explicit statuses. The deterministic regression harness covers mocked process inventory/selection, null and missing properties, configuration mismatch, multiple instances, explicit PID, missing diagnostics/markers, process termination, absent/appearing/disappearing WebView2 descendants, separate normalized CPU, unavailable counters, empty result summaries, and optional/successful CSV output.

Run the same local script tests in Windows PowerShell 5.1 after its execution policy permits the repository script normally; do not use an execution-policy bypass for this verification:

```powershell
powershell.exe -NoProfile -File .\scripts\test-measure-performance.ps1
```

The current editing environment has PowerShell 7.6.9, where all 18 script checks passed. The installed Windows PowerShell 5.1 host was present but rejected execution with `AuthorizationManager check failed`; Windows PowerShell runtime compatibility therefore remains to be confirmed in a normally authorized terminal.

## Manual acceptance

The user reports all nine checks below passed. They are retained here as the acceptance record; the sampler-only OVERLAY-006A changes do not alter application behavior.

1. Settings and tray display **Hide Conversation**; the neutral surface uses that same name and explains that the existing session remains open.
2. Enabling/disabling Hide Conversation preserves the same visible page and authentication without reload; the preference resets after app restart as before.
3. While startup is loading, hide or collapse the window and confirm the spinner animation stops; restore it and confirm loading presentation resumes while navigation is incomplete.
4. Complete startup, collapse and restore repeatedly; browser content remains and the loading presentation does not reappear.
5. Hide Conversation during startup and restore it; browser initialization continues, with no duplicate navigation or new WebView2 instance.
6. Close through the normal UI during startup; verify safe exit without a late callback crash.
7. Run 10 collapse/restore cycles, 10 Settings open/close cycles, 10 Hide Conversation toggles, 10 supported popup open/close cycles, a network interruption/recovery, and multiple normal restarts. Record process counts and memory before/after each group.
8. Leave the app idle for at least 30 minutes and verify no unexpected resource growth or stale UI. Do not interrupt an active response to simulate recovery.
9. For confidential presentations, share only the intended application window where available. Hide Conversation remains a local presentation action. Capture Protection is a separate best-effort Windows request; its capture output must be checked per method under [OVERLAY-005D acceptance](overlay-005d.md).

Record OS/runtime/build configuration, scenario, sample duration, repeated-run range, and manual pass/fail. Do not attach the WebView2 profile or unfiltered diagnostics log.

## Evidence boundaries

The added OVERLAY-006 unit tests exercise deterministic animation-policy state only. The measurement script uses Windows process counters and process-tree attribution; it cannot prove GPU usage, website work, actual pixels presented, or all descendant process attribution. WebView2 authentication, browser rendering, active streaming, recovery, capture behavior and UI lifecycle require manual desktop checks. Capture Protection is implemented in OVERLAY-005D but remains pending that phase's local and Windows capture verification.
