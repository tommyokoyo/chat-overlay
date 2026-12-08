# Browser permission and file-flow policy

## Permissions

ChatOverlay handles WebView2 permission requests in `MainWindow` and the same-profile popup host. A request is eligible for WebView2's prompt only when it was user initiated and its requesting origin is exactly `chatgpt.com:443` or `auth.openai.com:443`; untrusted-frame requests are denied:

| Permission type | Policy |
|---|---|
| Camera and microphone | No automatic grant. A request without a user gesture is denied. A user-initiated request keeps WebView2's default consent behavior; an earlier user-approved profile choice remains WebView2-managed. |
| Geolocation | Same user-initiated default consent behavior; automatic/background request denied. |
| Notifications | Same user-initiated default consent behavior; automatic/background request denied. |
| Clipboard read/write | Same user-initiated default consent behavior; automatic/background request denied. User gesture alone is not treated as consent by ChatOverlay. |
| Other or future WebView2 permission kinds | Same deny-automatic / defer-user-initiated policy. No kind is set to Allow by app code. |

For user-initiated requests, the host leaves `State` at WebView2's `Default` and does not take over the prompt. WebView2 documents that the default behavior normally prompts users and that a permission state can be stored in the profile. This preserves browser-managed user choices without ChatOverlay inventing a grant. The user must still make the permission choice in WebView2's normal UI. A browser-runtime acceptance check is required to verify the exact prompt and persistence behavior with the installed Evergreen Runtime.

## Downloads and uploads

- The `DownloadStarting` handler does not set a path and leaves WebView2's default user-facing save dialog enabled. ChatOverlay does not start, rename, overwrite, open or execute a download on the user's behalf.
- Downloads initiated by page script still require the WebView2 save flow where the runtime presents it. Runtime/manual verification must confirm the installed runtime's UI behavior; source code alone cannot prove it.
- Uploads remain the public website's ordinary browser flow. The user selects a file through WebView2/Windows UI. ChatOverlay does not enumerate local files or inspect upload contents.
- No private ChatGPT API, custom upload transport, credential field inspection or cookie access is added.
