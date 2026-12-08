# OVERLAY-005B / OVERLAY-005C / OVERLAY-005D security closure

Review date: 2026-12-08. Closure evidence below is user-reported from the accepted OVERLAY-006 baseline: 117 Debug tests and 117 Release tests passed, zero failed or skipped, formatting and compilation passed, the dependency vulnerability audit found no vulnerable packages, and all 9 consolidated manual acceptance checks passed. These results were not independently rerun during OVERLAY-006/005D source changes.

| ID | Control / outcome | Status | Evidence / remaining boundary |
|---|---|---|---|
| SEC-001 | Exact HTTPS embedded origins, redirect and recovery boundaries, user-confirmed external links, popup handling | `VERIFIED` | User-reported OVERLAY-006 acceptance; social sign-in compatibility remains limited to approved origins. |
| SEC-002 | Permission defaults, download and upload behavior | `VERIFIED` | User-reported consolidated manual acceptance. No automatic permission grant is introduced. |
| SEC-003 | Persistent dedicated profile | `ACCEPTED_RESIDUAL_RISK` | Profile remains `%LOCALAPPDATA%\ChatOverlay\WebView2`; Windows account/backup access remains the confidentiality boundary. |
| SEC-004 | Diagnostics path validation and origin-only opt-in navigation records | `VERIFIED` | User-reported test and manual acceptance; diagnostics remain bounded and opt-in for navigation origins. |
| SEC-005 | Unique settings temp path and profile concurrency boundary | `ACCEPTED_RESIDUAL_RISK` | Concurrent distinct logon sessions sharing the profile remain unsupported. |
| SEC-006 | Root-independent scripts, selected SDK, locked restore and explicit lock update | `VERIFIED` | User-reported consolidated acceptance. |
| SEC-007 | Same executable/session secondary-instance identity verification | `VERIFIED` | User-reported consolidated manual acceptance. A same-user process can still pre-create the mutex and cause denial of service. |
| SEC-008 | Non-disruptive WebView2 runtime-update notice | `VERIFIED` | User-reported consolidated manual acceptance. No forced shutdown or navigation is used. |
| SEC-009 | NuGet dependency advisory review | `VERIFIED` | User-reported OVERLAY-006 audit found no vulnerable packages; this is not a Windows, WebView2 runtime, or website vulnerability audit. |
| SEC-010 | Hide Conversation native presentation behavior | `VERIFIED` | User-reported consolidated manual acceptance. Hides the WebView2 surface without replacing the profile or session. |
| SEC-011 | Optional Windows display-affinity request for the main ChatOverlay window | `VERIFIED_USER_REPORTED` | User reports 133/133 Debug and Release tests, eight final functional checks, and screenshot compatibility. The screenshot demonstrates the tested route only and does not guarantee behavior for every capture path. |

## Closure statement

OVERLAY-005B, OVERLAY-005C, and OVERLAY-005D are accepted on the basis of user-reported test and manual evidence. SEC-003 and SEC-005 remain accepted residual risks. Capture Protection is a narrowly scoped Windows display-affinity request; it is not a guarantee against all capture methods.

No dependency versions were changed. OS, Windows SDK, WebView2 Evergreen runtime, OpenAI website, and third-party software outside the NuGet dependency graph are outside the reported package audit scope.
