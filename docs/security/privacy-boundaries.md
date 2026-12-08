# Privacy boundaries for ChatOverlay

## Normal presentation and Hide Conversation

ChatOverlay displays the public ChatGPT website in a normal desktop window. Conversation text, uploaded content, generated responses and sign-in state can be visible while the browser is shown. Windows or meeting software may also show taskbar previews, screenshots, recordings, remote-support sessions or shared desktop content.

Hide Conversation is a session-only presentation control available in Settings and the notification-area menu. When enabled, ChatOverlay hides the WebView2 control and shows a neutral native panel. This avoids relying on a WPF overlay rendering above WebView2's native airspace. The existing WebView2, profile and session remain alive; enabling or disabling this control does not navigate, reload, create another main browser, or clear authentication. Turn it off in Settings or the tray menu to restore the same browser surface.

Hide Conversation does not conceal that ChatOverlay is running, remove it from task switching, detect monitoring, or prevent screenshots, screen recording, capture, remote support or a camera view. For confidential presentations, share only the intended application window rather than broadcasting the entire desktop where the meeting software permits it. Check taskbar previews and the actual share mode on the target Windows system.

Capture Protection is an optional setting that asks Windows `SetWindowDisplayAffinity` to exclude the ChatOverlay main top-level window from supported capture APIs. It is persisted separately from session-only Hide Conversation. Settings reports the requested state separately from the last confirmed API state. The feature requires Windows 10 version 2004/build 19041 or later for `WDA_EXCLUDEFROMCAPTURE`; failures and unsupported OS versions are reported without claiming that protection is active. The separate launcher and Settings windows are not assigned affinity. The user reports screenshot compatibility on the tested route; compatibility may differ on other capture paths and Windows builds.

Windows documents that display affinity works only while Desktop Window Manager composes the desktop and explicitly does not guarantee capture prevention or act as DRM. A successful API return confirms the request was accepted for the window; it does not establish that every capture API, GPU path, remote-support tool, or recording method will honor it. See [Capture Protection details and acceptance](capture-protection.md) and the official [`SetWindowDisplayAffinity` reference](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowdisplayaffinity).

## Local data

- `%LOCALAPPDATA%\ChatOverlay\WebView2`: WebView2-managed persistent browser state, which may include cookies, site storage and cache. Treat it as sensitive authentication data. The app does not inspect cookies, extract tokens, use custom credential storage or reuse Edge/Chrome profiles.
- `%LOCALAPPDATA%\ChatOverlay\presentation-settings.json`: always-on-top, Capture Protection request, and global shortcut preferences. Hide Conversation is intentionally not persisted. No conversation content or window geometry is stored.
- `%LOCALAPPDATA%\ChatOverlay\Logs\startup.log`: lifecycle events and bounded diagnostics. Navigation diagnostics are opt-in with process-only `CHATOVERLAY_NAV_DIAGNOSTICS=1` and contain normalized origin, policy disposition and reason only, without paths, query/fragment, credentials or content.

These paths inherit Windows LocalAppData ACLs. The app adds no encryption or custom ACL. Same-user processes, administrators, malware under the account, and backups can access local data. Settings writes use a unique temporary sibling file and replace the target; malformed or unsupported settings fall back to defaults. Simultaneous ChatOverlay use in separate logon sessions that share the same WebView2 profile is unsupported.

## Data handling choices

- Keep the Windows account locked when unattended.
- Do not copy the browser profile, diagnostic log, or settings into a shared folder or source control.
- Sign out through ChatGPT's normal controls if appropriate; clearing or deleting the WebView2 user-data folder will remove browser-managed session data and is not performed by ChatOverlay.
- Do not send the entire startup log when investigating navigation. Share only the origin-only diagnostic lines needed for the specific issue.
