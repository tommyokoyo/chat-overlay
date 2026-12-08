# Installing and removing ChatOverlay

## Prerequisites

- Windows x64 on an OS version supported by .NET 10. Windows 10 support is limited to Enterprise/LTSC versions under Microsoft's current support matrix; see [supported Windows versions for .NET](https://learn.microsoft.com/en-us/dotnet/core/install/windows).
- Microsoft Edge WebView2 Evergreen Runtime. The installer checks its documented 64-bit Windows runtime registry entries. If the runtime is missing, install the Evergreen Runtime from the [official Microsoft WebView2 download page](https://developer.microsoft.com/microsoft-edge/webview2/) and then rerun ChatOverlay Setup. Installing the Edge browser alone is not accepted as runtime evidence.
- No .NET SDK, .NET Desktop Runtime, PowerShell, source checkout, or administrator rights are required to run or install the packaged application.

The installer package does not include the browser runtime and does not install it automatically. Organization-managed devices may require administrator or IT approval to install the runtime; follow local policy.

## Install

Run `ChatOverlay-Setup-1.0.0-x64.exe`. Setup installs the app under `%LOCALAPPDATA%\Programs\ChatOverlay`, creates an Installed Apps entry and Start menu shortcut, and offers an unchecked desktop-shortcut option. The completion page offers an optional one-time launch. ChatOverlay is not registered to start automatically with Windows.

If ChatOverlay is running, Setup asks you to close it normally and run Setup again. It never force-closes the window or WebView2 processes. Wait for the app to exit before retrying.

The installed app keeps its own data in `%LOCALAPPDATA%\ChatOverlay`. This includes the ChatOverlay-only WebView2 profile, authentication session, preferences, and diagnostics. It does not use an existing Edge or Chrome profile.

## Upgrade and reinstall

Future installers must retain the same Inno Setup AppId, product name and per-user installation scope. Close ChatOverlay normally before running an upgrade. Application files are replaced under the program directory; the separate data directory is not part of the installer and is preserved. A future upgrade must be verified against existing settings and browser-session persistence before release.

## Uninstall

Use Installed Apps or the ChatOverlay Start menu uninstall entry. Close ChatOverlay first; the uninstaller does not terminate it. Uninstall removes registered program files and shortcuts while leaving `%LOCALAPPDATA%\ChatOverlay` intact, including the persistent WebView2 sign-in session. No data-removal checkbox is currently provided. To erase that local data, use a separate, deliberate user action after uninstall and understand that the browser session and preferences will be lost.

## Trust and limitations

The initial release is unsigned because no authorized ChatOverlay signing certificate is configured. Windows may show a publisher trust or SmartScreen warning. Verify the checksum from the same release source and obtain the installer only from a source you trust. Do not turn off SmartScreen, Smart App Control, Defender, or other Windows protections.

Capture Protection is best-effort Windows display affinity. A successful request and one compatible screenshot route do not guarantee exclusion from all screen recorders, remote-support tools, GPU paths, cameras, or future OS versions. See [Capture Protection boundaries](../security/capture-protection.md).
