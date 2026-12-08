# OVERLAY-005B verification and acceptance

## Reported acceptance evidence

The user reported successful restore, formatting, Debug and Release builds, 90 passing tests, a clean direct/transitive package vulnerability audit, and ten OVERLAY-004 manual checks before OVERLAY-005B. For the consolidated OVERLAY-006 review, the user subsequently reported 117 Debug tests and 117 Release tests passed with zero failed/skipped, formatting and compilation passed, the dependency audit found no vulnerable packages, and all 9 consolidated manual checks passed. These are user-reported acceptance results; see [OVERLAY-006](overlay-006.md) and [security closure](../security/security-remediation.md) for attribution and scope. They were not rerun during OVERLAY-006/005D source edits.

## Local PowerShell verification

From the repository root, run in order:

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
git status --short
git check-ignore -v .local-tooling\nuget\probe
```

The restore script uses locked mode by default. If a deliberate direct package version update is approved, edit that package declaration, then run `.\scripts\restore.ps1 -UpdateLockFiles`, inspect both lock-file diffs, run audit and commit no generated cache. Do not change package versions only to work around an unrelated error.

To prove scripts resolve `global.json` independently of caller working directory, from a different directory use:

```powershell
$repo = 'C:\Users\ADMIN\Documents\Projects\Windows\chat-overlay'
Push-Location $env:TEMP
& "$repo\scripts\verify-format.ps1"
Pop-Location
```

Expected: selected SDK is in the `global.json` feature band, locked restore is unchanged, builds succeed with warnings as errors, all deterministic tests pass, formatting reports no changes, and the audit reports no current vulnerable packages. Any nonzero command exit is a failure to investigate. These commands do not install software or request elevation.

## Manual acceptance on Windows

Record each result with OS/runtime versions, but do not attach the browser profile or full diagnostic log.

1. **Startup and browser state:** launch the app. Confirm the existing startup dimensions/position, native title bar, opacity, always-on-top preference and loading presentation remain as accepted. Confirm one initial ChatGPT navigation and no reload after readiness.
2. **Primary origins:** confirm `chatgpt.com` and `auth.openai.com` render embedded over HTTPS and normal account sign-in works with the intended method.
3. **Supported social sign-in discovery:** only if a supported provider is needed, opt in to origin-only diagnostics as documented in `security/navigation-policy.md`; manually try the provider and note the exact blocked top-level origin. Do not copy full URLs or profile data. Review an exact origin before any trust-set change.
4. **Untrusted navigation:** verify untrusted redirects are blocked. A direct user click to a safe external HTTPS destination prompts with origin only; choosing No does not launch it, choosing Yes opens the system browser. HTTP, alternate ports, malformed URIs, user-info URLs, query/fragment URLs and callback-like paths do not open externally.
5. **Popups:** verify a user-initiated trusted sign-in popup opens a distinct owned WebView using the same profile and closes cleanly. Verify non-user-initiated and nested popups are blocked and external popup links require native confirmation.
6. **Permissions:** exercise camera, microphone, geolocation, notifications and clipboard only if a normal website flow asks. Confirm the app never grants automatically, non-user requests are denied, the normal user prompt appears, and a user-approved profile choice remains effective after restart. Test an unknown permission request if practical.
7. **Downloads and uploads:** verify the WebView2 save prompt remains visible, the user chooses the destination, downloaded content is not auto-opened, and the normal file picker/upload flow works.
8. **Hide Conversation:** toggle it from Settings and the tray. Confirm WebView2 content is replaced by the neutral panel without a reload or sign-out; restore the same page/session. Confirm it persists through collapse/launcher/restore but resets after application restart. Check taskbar and task-switch previews and the share mode actually used. Treat any visible content as a reminder to close the app before sharing; this mode is not capture protection.
9. **Runtime update:** when Evergreen reports `NewBrowserVersionAvailable`, confirm a single tray notice appears and the current response/navigation is not interrupted. Close and reopen at a convenient time to load the updated runtime.
10. **Secondary instance and lifecycle:** launch a second process and confirm only the real ChatOverlay window is restored. Test while expanded and collapsed, then close from title bar/tray/launcher paths; no stale callbacks or WebView2 crash should occur.
11. **Local state:** inspect only the settings/log directory names and ACL behavior if needed; do not inspect cookies, profile files or authentication state. Confirm settings survive restart, malformed settings fall back safely, and no `.tmp` settings artifacts remain.
12. **Developer workflow:** confirm `.local-tooling/` is ignored, repository lock files are unchanged, and scripts work from another current directory.

## Evidence boundary

Unit tests cover deterministic policies and first-party state only. They do not prove WebView2 runtime prompts, browser rendering, OpenAI authentication, popup origin behavior, taskbar previews, Evergreen update notifications, Win32 message identity, or desktop-sharing behavior. Mark those checks separately as manual runtime acceptance.
