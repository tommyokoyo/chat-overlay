using System.Runtime.InteropServices;

namespace ChatOverlay.Core;

public static class MonitorWorkArea
{
    public static WorkArea ForWindow(IntPtr window, WorkArea fallback)
    {
        try
        {
            var monitor = MonitorFromWindow(window, 2);
            if (monitor == IntPtr.Zero) return fallback;
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(monitor, ref info)) return fallback;
            var dpi = GetDpiForWindow(window);
            if (dpi == 0 && (GetDpiForMonitor(monitor, 0, out dpi, out _) != 0 || dpi == 0))
                return fallback;

            var scale = 96d / dpi;
            return new WorkArea(
                info.Work.Left * scale,
                info.Work.Top * scale,
                info.Work.Right * scale,
                info.Work.Bottom * scale);
        }
        catch (DllNotFoundException)
        {
            return fallback;
        }
        catch (EntryPointNotFoundException)
        {
            return fallback;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);
}
