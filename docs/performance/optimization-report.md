# OVERLAY-006 performance and lifecycle review

Review date: 2026-12-08. This report separates source inspection and changes from actual measurements. The user supplied the OVERLAY-006 reference measurements recorded in `baseline.md`; they have not been independently reproduced here. No before/after CPU, memory, startup or shutdown benchmark was collected for these source changes.

## Findings and changes

| Area | Source finding | Change / status |
|---|---|---|
| Settings load | The presentation settings store is loaded once in the MainWindow constructor before display. | Added a duration marker around this existing load; no additional I/O or synchronous work was introduced. |
| Startup | WebView2 environment creation and controller initialization are asynchronous; initial navigation is gated once; navigation completion and content reveal already have bounded milestone diagnostics. | Added elapsed markers for environment creation and controller initialization. Existing navigation gate, profile, redirect policy and reveal sequence are unchanged. |
| Startup animation | A repeating WPF rotation could remain active while the main window was collapsed or Hide Conversation obscured the startup panel. | Animation now runs only while startup presentation is Loading, the window is visible, and Hide Conversation is off. Visibility restoration reevaluates the state. It does not pause WebView2 or web activity. |
| Collapse persistence | Collapse took a settings snapshot and wrote settings even though persisted changes already save when Always on top or shortcut settings change. | Removed the duplicate collapse-time save. Shutdown still performs a final save; each committed preference mutation still saves immediately. No geometry is persisted. |
| Dispatcher and timers | Startup readiness uses one queued dispatcher evaluation, a temporary layout subscription removed on reveal, and a 45-second timeout stopped on success/failure/shutdown. | No polling or repeated readiness dispatcher work was found. Kept these guards unchanged. |
| WebView2 lifetime | Main WebView2 is retained across collapse, restore and Hide Conversation. Recovery recreation is bounded to two automatic retries and reuses the dedicated environment/profile. Popup windows are tracked and closed with the owner. | No browser recreation or forced process termination was added. Existing cleanup paths remain. |
| Native resources | Tray icon, shortcut target/hook, main HWND hook, launcher HWND hook, settings windows and startup timer have explicit cleanup or detach paths in source. | Source-reviewed; repeated-cycle growth remains a manual measurement/acceptance task. |

## Expected effect (not measured)

Stopping the invisible startup spinner should eliminate its recurring animation work while the main window is collapsed or Hide Conversation is active. Removing the redundant collapse save avoids a settings file write per successful collapse. These are narrow expected reductions; no quantitative improvement is claimed. WebView2 remains active while hidden/collapsed so streaming responses, downloads, authentication and session continuity are not interrupted.

## Measurement and validation

The measurement sampler now discovers and validates the running Debug or Release executable, reports its PID/path/configuration, and handles the single-instance case where the requested `run.ps1` configuration is not the process that actually remains running. Missing counters are blank/null with available-sample coverage; processes that exit make the affected sample or overall run incomplete rather than recording zero. Its testable logic is in `scripts/PerformanceMeasurement.psm1`; run `scripts/test-measure-performance.ps1` for deterministic mocked tests. In the current environment, 20 checks passed under PowerShell 7.6.9; Windows PowerShell 5.1 execution was blocked by its authorization manager and remains unverified.

Use [the baseline procedure](baseline.md) and `scripts/measure-performance.ps1` to collect repeated expanded-idle, collapsed-idle, Hide Conversation, active-response and repeated-cycle samples. Use startup diagnostics for settings, environment, controller, navigation, and browser-content reveal milestones. Shutdown requires a normal UI close while observing process exit because the measurement sampler attaches to a running process. The measurements already supplied by the user remain reference values only; no measurements comparing this phase's changes have been collected.

New deterministic tests assert the spinner policy for visible loading, collapsed/hidden loading, Hide Conversation, and ready state. These test state decisions only; they do not measure animation CPU, verify WPF rendering, or establish WebView2 runtime behavior. Run the local restore/format/build/test/audit scripts listed in `docs/acceptance/overlay-006.md` before treating the source changes as verified.
