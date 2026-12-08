using System.Runtime.InteropServices;
using ChatOverlay.Core;

namespace ChatOverlay.Native;

internal sealed class WindowsCaptureProtectionApi : IWindowCaptureProtectionApi
{
    private const uint WindowDisplayAffinityNone = 0x00000000;
    private const uint WindowDisplayAffinityExcludeFromCapture = 0x00000011;

    public bool SupportsExcludeFromCapture =>
        OperatingSystem.IsWindows()
        && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041);

    public bool TrySetWindowAffinity(nint windowHandle, bool excludeFromCapture, out int errorCode)
    {
        if (!OperatingSystem.IsWindows())
        {
            errorCode = 0;
            return false;
        }

        var affinity = excludeFromCapture
            ? WindowDisplayAffinityExcludeFromCapture
            : WindowDisplayAffinityNone;
        try
        {
            var succeeded = SetWindowDisplayAffinity(windowHandle, affinity);
            errorCode = succeeded ? 0 : Marshal.GetLastWin32Error();
            return succeeded;
        }
        catch (DllNotFoundException)
        {
            errorCode = 126;
            return false;
        }
        catch (EntryPointNotFoundException)
        {
            errorCode = 127;
            return false;
        }
        catch (BadImageFormatException)
        {
            errorCode = 193;
            return false;
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowDisplayAffinity(nint windowHandle, uint displayAffinity);
}
