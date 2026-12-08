# ADR 0003: Application-owned browser profile

- Status: Accepted
- Decision: Place WebView2 data under `%LOCALAPPDATA%\ChatOverlay\WebView2`.
- Reason: Keep web state isolated from existing Chrome and Edge profiles and outside source control.
- Consequence: Sign-in state is persistent application data and must be protected as sensitive user data.

## Single-instance coordination

The application uses a named mutex containing the current Windows user SID in the current logon session. Only the mutex owner starts WPF and initializes WebView2. A later launch enumerates windows titled `ChatOverlay`, verifies the owning executable path and logon session, then posts a restore-only window message. No IPC endpoint is opened. The Local namespace scopes the mutex to an interactive session; separate concurrent Windows sessions for the same account can each run an instance. A same-user process may still pre-create the mutex and deny startup.
