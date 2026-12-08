# OVERLAY-003 manual acceptance

The user has functionally accepted the OVERLAY-003F loading presentation and approved proceeding to OVERLAY-004. Automated verification and explicit loading timeout/retry acceptance evidence remain outstanding.

Run `./scripts/restore.ps1`, `./scripts/build.ps1 -Configuration Release`, then `./scripts/run.ps1`.

1. Launch, wait for WebView2 initialization, then close directly without collapsing.
2. Launch, collapse, restore, and close. Confirm no duplicate restore or crash occurs.
3. Repeat collapse and restore ten times, then close.
4. Exit from the collapsed launcher context menu. Confirm all ChatOverlay windows and the process exit.
5. Close during browser initialization and during an automatic browser recovery. Confirm shutdown finishes without a callback exception.
6. Launch a second process while the first is collapsed. Confirm it restores the existing window and exits.
7. Confirm startup uses the approved 480 × 720 DIP size and original top-right position before the first visible presentation. Confirm no temporary positioning/resize or startup status overlay appears.
8. Confirm the browser begins immediately below the compact title bar. Collapse and check that the 52 DIP launcher is 16 DIP from the bottom-right of the expanded window's monitor work area, above the taskbar.
9. Drag the launcher, restore, collapse again, and confirm the position is retained during the session. Relaunch and confirm the launcher resets to the default.
10. Confirm normal ChatGPT sign-in and conversation continuity, always-on-top behavior, resizing, and dragging.
11. Repeat minimize/restore and close while monitoring the process. Confirm no native callback exception is logged.
12. Confirm no ChatOverlay process remains after each exit path.
13. On a fresh launch, confirm the native title bar and centered “Loading ChatGPT” spinner appear over a stable dark surface while WebView2 initializes. Confirm the browser is revealed once only after a successful top-level navigation and nonzero, valid host layout. Website-controlled redirects may still occur.
14. Confirm initialization or initial navigation failure stops the spinner and displays a readable error with a working Retry button. Wait through the startup timeout and confirm it also exposes recovery.
15. Collapse and restore during loading; confirm the loading presentation remains visible. After success, repeat collapse and restore and confirm the loading presentation does not return.
16. Close during initialization and confirm the process exits without late callback exceptions.

The loading panel is shown while the standard WebView2 WPF control is `Hidden`, not `Collapsed`, so the native browser surface does not cover the WPF panel and keeps its host layout space. The dispatcher reveals the browser and removes the loading panel after successful top-level navigation and valid host layout. A successful top-level navigation only establishes browser navigation success; it does not mean all ChatGPT website-controlled asynchronous rendering has completed.

These are manual checks. Unit tests do not establish real WPF monitor/DPI behavior, streaming continuity, or WebView2 process recovery behavior.
