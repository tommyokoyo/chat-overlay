# ChatOverlay security review

Review date: 2026-12-08. OVERLAY-005B/005C closure uses user-reported OVERLAY-006 evidence: 117 Debug and 117 Release tests passed with zero failed/skipped, formatting and compilation passed, dependency audit was clear, and 9 consolidated manual checks passed. These results were not independently rerun during OVERLAY-006/005D edits. No penetration test, Windows policy audit or broad website security test is claimed.

## Executive result

Implemented controls for OVERLAY-005B, OVERLAY-005C, and OVERLAY-005D are accepted based on the user-reported evidence recorded in the acceptance documents. SEC-003 and SEC-005 remain accepted residual risks. The reported Capture Protection screenshot demonstrates one tested route only; it is not a universal capture guarantee. Hide Conversation remains separate.

## Findings and status

| ID | Finding | Status | Source treatment / remaining evidence |
|---|---|---|---|
| SEC-001 | Arbitrary HTTP/S origins could render under the native title. | `VERIFIED` | User-reported OVERLAY-006 acceptance. `NavigationPolicy` permits only `https://chatgpt.com:443` and `https://auth.openai.com:443`; social-provider top-level origins remain a compatibility condition. |
| SEC-002 | Permission and download behavior was implicit. | `VERIFIED` | User-reported consolidated manual acceptance. Requests are eligible only from approved origins after a user gesture; WebView2's default consent and saved profile choices remain. |
| SEC-003 | Persistent browser profile contains sensitive authentication state. | `ACCEPTED_RESIDUAL_RISK` | Dedicated `%LOCALAPPDATA%\ChatOverlay\WebView2`; no custom credentials, cookie access, token extraction or browser-profile reuse. Windows account and backup access remain the confidentiality boundary. |
| SEC-004 | Empty LocalAppData could send diagnostics to the working directory. | `VERIFIED` | User-reported test acceptance; diagnostics skip writes if the root is unavailable. |
| SEC-005 | Concurrent same-account sessions may share browser/profile/log state. | `ACCEPTED_RESIDUAL_RISK` | Settings temp files are unique and writes replace atomically. WebView2 shared-profile concurrency across distinct Windows logon sessions remains unsupported and must not be used concurrently. |
| SEC-006 | Scripts could resolve another SDK or mutate lock files on normal restore. | `VERIFIED` | User-reported consolidated acceptance. Restore is locked by default; lock updates are explicit. |
| SEC-007 | A same-title window could receive secondary-instance restore messages. | `VERIFIED` | User-reported consolidated manual acceptance. A same-user process can still pre-create the SID-scoped mutex and cause denial of service. |
| SEC-008 | Evergreen runtime updates do not replace a running process's runtime. | `VERIFIED` | User-reported consolidated manual acceptance; update notification does not force a restart. |
| SEC-009 | Current package vulnerability data was not independently refreshed here. | `VERIFIED` | User-reported OVERLAY-006 NuGet audit reported no vulnerable packages; no claim is made about the OS or browser runtime. |
| SEC-010 | Conversation content could appear in ordinary window previews/shares. | `VERIFIED` | User-reported manual acceptance covers Hide Conversation presentation; it does not hide ChatOverlay from task switching or prevent capture. |
| SEC-011 | Optional Windows display-affinity request for the main window | `VERIFIED_USER_REPORTED` | User reports 133/133 Debug and Release tests, and screenshot compatibility demonstrated. The result applies to the tested capture route; other APIs, GPU paths and remote-support tools may behave differently. No universal capture guarantee is claimed. |

## Existing controls confirmed in source

- WPF shell only; `asInvoker` manifest; no elevation request.
- HTTPS only for embedded top-level navigation; default TLS validation and certificate behavior remain enabled.
- No injected script, host object, web-message handler, cookie API, token extraction or private ChatGPT API.
- DevTools disabled; context menu retained for normal browser use.
- Browser profile remains application-owned and in LocalAppData.
- Browser process recovery remains bounded; no reload is triggered by the runtime-update notification.
- User preferences are versioned JSON. Hide Conversation is session-only and does not enter persisted settings; the Capture Protection request is persisted independently.
- Native shortcuts and tray actions remain explicit OS/user interactions.

## Verification evidence

- User-reported final OVERLAY-005D baseline: 133 Debug and 133 Release tests passed, zero failures/skips, formatting and compilation passed, dependency audit found no vulnerable packages, 20/20 sampler checks passed, and 8 final functional checks passed. The user also reported screenshot compatibility for Capture Protection.
- The user later reported final 133/133 Debug and Release test results covering the accepted application baseline after OVERLAY-006/005D. These results are attributed in `docs/acceptance/overlay-005d.md` and have not been independently reproduced in this review.
- These test and audit reports are not independent evidence from the current source-editing execution.
- OVERLAY-005D acceptance is user-reported; the source and test results have not been independently reproduced in this review. The screenshot check does not establish universal Windows capture compatibility; see `docs/acceptance/overlay-005d.md`.

## External references

- [OpenAI network recommendations](https://help.openai.com/en/articles/9247338-network-recommendations-for-chatgpt-errors-on-web-and-apps) enumerate network destinations. This is not a top-level navigation allowlist.
- [OpenAI sign-in method guidance](https://help.openai.com/en/articles/4936824-changing-your-account-sign-in-method) documents supported sign-in providers; it does not establish their specific redirect hostnames.
- [WebView2 popup event arguments](https://learn.microsoft.com/en-us/microsoft-edge/webview2/reference/winrt/microsoft_web_webview2_core/corewebview2newwindowrequestedeventargs) require the supplied new WebView to share the opener's environment and profile.
- [WebView2 permission event arguments](https://learn.microsoft.com/en-us/microsoft-edge/webview2/reference/winrt/microsoft_web_webview2_core/corewebview2permissionrequestedeventargs) document the default permission state and profile persistence.
- [WebView2 download event arguments](https://learn.microsoft.com/en-us/microsoft-edge/webview2/reference/winrt/microsoft_web_webview2_core/corewebview2downloadstartingeventargs) describe keeping the default user-facing save flow when the host does not take it over.
- [WebView2 runtime update event](https://learn.microsoft.com/en-us/dotnet/api/microsoft.web.webview2.core.corewebview2environment.newbrowserversionavailable) indicates an updated runtime is available.
- [SetWindowDisplayAffinity limitations](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowdisplayaffinity) note capture exclusion is not a strict security/DRM boundary; ChatOverlay implements only an optional request for its main window, with compatibility reported by the user for one screenshot route.
