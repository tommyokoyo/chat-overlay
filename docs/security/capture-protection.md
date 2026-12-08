# Windows Capture Protection

## Behavior

Capture Protection is an optional, persisted request applied to the ChatOverlay main top-level window. It is off by default. When enabled, ChatOverlay calls the supported Windows `SetWindowDisplayAffinity` API with `WDA_EXCLUDEFROMCAPTURE` (`0x11`) for its own HWND. Disabling the setting asks Windows to restore `WDA_NONE` (`0x00`) on that same HWND. The setting is independent of Hide Conversation and does not navigate, reload, pause or recreate WebView2.

Windows documents `WDA_EXCLUDEFROMCAPTURE` beginning with Windows 10 version 2004, build 19041. On earlier Windows versions Microsoft documents compatibility behavior as `WDA_MONITOR`, which can leave a blanked window in captures rather than exclude the window. ChatOverlay therefore declines to issue the exclude request on older systems and reports the setting as requested but unsupported. [Microsoft API reference](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowdisplayaffinity)

The API accepts a top-level HWND belonging to the calling process. ChatOverlay applies it to its own WPF main window during native source initialization when the persisted preference is enabled, before the window is shown. User changes are applied synchronously to the existing HWND. A native API failure or unavailable handle does not crash the app; Settings reports requested and last-confirmed applied state separately, with the Win32 error when available. If disabling protection fails after it had been applied, the UI warns that the affinity may remain active until the window closes.

## Compatibility and limitations

- The API is designed for Windows display-affinity behavior while Desktop Window Manager (DWM) composes the desktop. The OS API's successful return confirms that Windows accepted the requested affinity; it does not confirm the behavior of every recorder, remote-support tool, GPU capture path, camera, or future Windows build.
- Microsoft explicitly says display affinity is not a security feature or DRM guarantee. It cannot prevent someone from photographing the physical display.
- The affinity request targets the WPF main top-level window. WebView2 content is rendered through native child/airspace mechanisms; actual capture behavior for the embedded browser must be verified on supported Windows versions with ordinary capture tools. ChatOverlay does not claim universal browser-surface exclusion before that acceptance.
- The separate floating launcher and Settings window are not assigned this affinity. They do not display conversation content. Capture Protection does not detect capture tools, alter other processes, change system settings, or interfere with browser activity.
- Hide Conversation remains a separate local presentation action: it hides WebView2 inside ChatOverlay while preserving the browser session. It does not itself request Windows capture affinity.

Use the control only for ordinary user-directed confidentiality in supported capture scenarios. For sensitive presentations, share only the intended application window where the meeting software permits it, and verify its actual output. Do not rely on this option as the only protection for highly sensitive content.

## Verification state

The controller's state policy and error handling have deterministic tests using mocked native API outcomes. The user reports that the OVERLAY-005D functional acceptance passed and screenshot compatibility was demonstrated on a tested route. This does not prove behavior in every third-party capture tool, GPU path, or future Windows build. See [OVERLAY-005D acceptance](../acceptance/overlay-005d.md) for the reported evidence and limits.
