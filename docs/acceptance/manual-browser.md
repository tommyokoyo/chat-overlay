# OVERLAY-001 manual browser acceptance record

Status: user-confirmed complete (reported in the OVERLAY-002 handoff).

OVERLAY-002 closure evidence reported by the user: Debug and Release builds passed, formatting verification passed, and 29 tests passed with zero failures or skips. Runtime acceptance reported: normal startup, persistent authenticated session, single-instance behavior including minimized restoration, network recovery, conversation continuity, early shutdown, repeated lifecycle, process cleanup and browser process recovery. These are user-reported results, not independently reproduced in this workspace. Previous Smart App Control behavior remains an environment limitation only.

The OVERLAY-003 brief carries this as accepted prior-phase evidence; the figures and runtime checks above remain attributed to the user's report.

The user reports that the native app launched, WebView2 initialized, ChatGPT loaded, normal authentication succeeded, conversations and messages worked, authentication persisted across restarts, navigation and resizing worked, and the app closed successfully. These are manual acceptance results reported by the user, not independently observed in this workspace.

Automated evidence separately reported by the user: restore succeeded; Debug build succeeded; 10 tests passed. Formatting verification failed on line endings, encoding, imports and generated/template source formatting. The CA1816 correction was subsequently made by adding `GC.SuppressFinalize(this)` to `MainWindow.Dispose()`; that final correction has not yet been independently compiled here.

Smart App Control blocked locally compiled assemblies during development. The user disabled it independently. This is an environment limitation, not an application requirement or production recommendation.

Remaining verification: rerun Debug and Release builds, tests and formatting after the CA1816 change and the current phase's edits. Confirm generated lock files are current.

## OVERLAY-002 lifecycle checklist

1. Run `./scripts/run.ps1`; confirm the window appears before browser initialization finishes and inspect `%LOCALAPPDATA%\ChatOverlay\Logs\startup.log` for startup milestones.
2. While the primary window is minimized, launch `./scripts/run.ps1` again. Confirm the second process exits promptly and the primary window is restored/foregrounded.
3. Repeat two near-simultaneous launches. Confirm one primary app window and one browser profile owner.
4. With a normal conversation open, disconnect the network using the Windows network UI. Use Reload once. Confirm a readable error appears and the window remains responsive. Reconnect, press Reload, and confirm the existing profile and sign-in state remain available.
5. Confirm automatic browser-controller recovery displays bounded progress and eventually exposes manual Retry. Do not repeatedly force failures to test the bound.
6. For shutdown-during-initialization, launch when WebView2 startup is delayed by an ordinary machine load, then close the native window. Confirm shutdown finishes without an unhandled exception.
7. Repeat normal open/close cycles. In Task Manager, inspect the ChatOverlay process and its process tree immediately after close; confirm the ChatOverlay process exits. WebView2 processes can be shared/managed by the runtime, so do not terminate them manually.
8. Confirm recovery does not delete `%LOCALAPPDATA%\ChatOverlay\WebView2`.
9. Confirm the app does not claim to restore unsent drafts or interrupted responses.

### Controlled process-failure tests

The app does not provide a process-kill test button. To test renderer or browser-process failure, use a disposable Windows development VM with a dedicated Windows account and no other WebView2 applications running. Identify only processes whose parent/command line belongs to the ChatOverlay WebView2 instance using Process Explorer's process tree. Record the PID and parent PID before acting. Terminate only the specifically identified child in that disposable VM, observe recovery, then close ChatOverlay normally. Never kill all `msedgewebview2.exe` processes or use a broad `Stop-Process` command. If ownership is ambiguous, skip this test. This is a real process-failure test, separate from the automated deterministic policy tests.

Do not deliberately terminate production browser processes. If process failure testing is needed, perform it only in a controlled development environment and stop if unrelated processes could be affected.

## OVERLAY-001 acceptance checklist

Run `./scripts/restore.ps1`, `./scripts/build.ps1 -Configuration Release`, then `./scripts/run.ps1` from the repository root. Do not provide credentials to anyone assisting with the test.

Verify and record each item:

1. ChatOverlay opens as a standard resizable Windows application.
2. WebView2 initializes and the public `https://chatgpt.com/` site loads.
3. Normal login is available and completes without bypassing provider restrictions.
4. The authenticated ChatGPT interface appears.
5. A new conversation can be started, a message submitted, and the response rendered.
6. Existing conversation history is accessible.
7. Resizing the window keeps the browser usable.
8. Back, forward, reload, and home behave appropriately.
9. Closing the app closes its WebView cleanly and leaves no uncontrolled ChatOverlay process.
10. The profile exists under `%LOCALAPPDATA%\ChatOverlay\WebView2` and is separate from browser profiles.

If the identity provider rejects embedded browser authentication or WebView2 fails, record the visible error and stop. Do not try alternate authentication mechanisms or disable browser security.
