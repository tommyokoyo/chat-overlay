# ChatOverlay threat model

Review scope: source-level review of the Windows x64 WPF shell, its WebView2 host, local settings and process/window integrations. This is not a penetration test, code-signing review, operating-system policy audit, or runtime acceptance. Dynamic controls are marked pending until verified on the target Windows machine.

## Assets

- ChatGPT sign-in state, cookies, local storage and browser cache under `%LOCALAPPDATA%\ChatOverlay\WebView2`.
- Conversation text and uploaded/generated files shown by the public ChatGPT site.
- Always-on-top and global-shortcut settings under `%LOCALAPPDATA%\ChatOverlay`.
- Bounded diagnostic records under `%LOCALAPPDATA%\ChatOverlay\Logs`.
- Availability, process identity, user-controlled presentation and privacy state.

## Trust boundaries and controls

| Entry point | Boundary and treatment |
|---|---|
| Top-level website navigation | Only HTTPS `chatgpt.com:443` and `auth.openai.com:443` are embedded. Matching is exact after hostname normalization; HTTP, alternate ports, userinfo and malformed URIs are rejected. External links require a direct user gesture, an eligible HTTPS URL without query/fragment or sensitive path segments, and explicit confirmation showing the origin. Redirects to untrusted origins are blocked. |
| Popup requests | Non-user initiated popups are blocked. User-initiated trusted popups receive a short-lived WPF WebView2 using the same environment and profile; untrusted eligible popup links require native confirmation. Nested popup requests are blocked. |
| Browser permissions | Only user-initiated requests from exact approved origins reach WebView2's default permission behavior; all other requests are denied. Profile-scoped user choices remain managed by WebView2. The app never sets a permission to Allow automatically. |
| Downloads and uploads | WebView2's user-facing download flow remains enabled; the host does not set a destination, hide the save dialog, or execute files. The website's ordinary file upload flow remains available. |
| Local files and profile | Settings, diagnostics and browser data remain in LocalAppData. Settings writes use a unique sibling temporary file then replace the destination. Files inherit Windows ACLs; no custom ACL, encryption, or credential store is added. |
| Native UI and messages | Web content has no host objects, injected scripts, web messaging, or direct native callback. A secondary process must match the current executable and logon session before a restore message is posted to a ChatOverlay window. The message only restores the window. |
| Build and dependencies | .NET CLI is selected from repository `global.json`; normal restore is locked; NuGet source is explicitly nuget.org. Package audit is a separate script and must be run against current advisory data. |
| Desktop visibility | Hide Conversation hides the WebView2 control and shows a neutral native surface while keeping the same browser instance alive. Optional Capture Protection requests Windows display affinity for the main window when supported. Neither conceals the app from task switching nor guarantees that all capture paths exclude WebView2 or other window content. |

## Threat actors and assumptions

Threats include malicious or compromised web content, phishing links, network attackers, another process under the same Windows account, compromised dependencies/runtime, and people or capture tools that can view the desktop. Windows, the user's account, the WebView2 Evergreen Runtime and ChatGPT are external security dependencies. ChatOverlay is not a sandbox against same-user malware, administrators, or a compromised account.

## STRIDE summary

| Category | Abuse case | Control and residual risk |
|---|---|---|
| Spoofing | A look-alike page appears under the native title; a fake window is mistaken for ChatOverlay. | Exact embedded origins and process-image/session validation reduce this risk. No visible origin bar exists; UI spoofing by same-user software remains possible. |
| Tampering | Web content changes native settings, or a same-user process edits local files. | No web-to-native bridge; local files rely on inherited ACLs and can be altered by same-user software. |
| Repudiation | User actions or permission decisions cannot be reconstructed. | Diagnostics are not an audit log. Opt-in navigation diagnostics record normalized origin and policy outcome only, never URL paths or query strings. |
| Information disclosure | Profile data or visible conversation content is exposed. | Dedicated persistent profile and Hide Conversation reduce accidental display. Same-user access, backups, taskbar previews/capture paths, and ordinary screen shares remain relevant. |
| Denial of service | A pre-created mutex, WebView2 failure, profile contention or network failure prevents use. | SID-scoped mutex, identity checked activation, bounded recovery, retry and unique settings temp files help. A same-user process can still pre-create the mutex; simultaneous sessions sharing LocalAppData are unsupported. |
| Elevation of privilege | Remote content invokes a privileged native operation. | No host objects, injected scripts, web messages or privileged manifest. No administrator rights are required. |

## Residual limits

- Supported ChatGPT social sign-in providers are documented by OpenAI, but their actual top-level redirect origins are not inferred from network allowlists. Unverified origins remain blocked pending the bounded local discovery described in `navigation-policy.md`.
- The origin list is a top-level navigation policy; it does not claim to control WebView2 subresource connections.
- Windows display affinity is best-effort capture privacy, not a security/DRM boundary. It depends on DWM composition and the capture path honoring the OS request.
- Capture Protection applies only to the main ChatOverlay HWND; the Settings and floating launcher windows are not assigned affinity.
- Hide Conversation remains a separate presentation aid; it does not control capture affinity.
- Source tests do not establish runtime, authentication, WebView2 permission UI, popup, taskbar preview, or download behavior.
- The WebView2 profile contains sensitive browser-managed state. Do not copy, inspect, or commit it.
