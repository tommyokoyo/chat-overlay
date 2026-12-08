using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using ChatOverlay.Core;

namespace ChatOverlay;

internal sealed class GlobalShortcutService : IGlobalShortcutRegistrar, IDisposable
{
    private const int HotKeyId = 0x5341;
    private const int WindowMessageHotKey = 0x0312;
    private const uint ModifierNoRepeat = 0x4000;
    private static readonly IntPtr MessageOnlyWindow = new(-3);
    private readonly Action _shortcutPressed;
    private readonly ShortcutRegistrationCoordinator? _coordinator;
    private HwndSource? _source;
    private bool _disposed;

    public GlobalShortcutService(Action shortcutPressed)
    {
        _shortcutPressed = shortcutPressed;
        try
        {
            var parameters = new HwndSourceParameters("ChatOverlay.GlobalShortcut")
            {
                ParentWindow = MessageOnlyWindow,
                WindowStyle = 0,
                Width = 0,
                Height = 0
            };
            _source = new HwndSource(parameters);
            if (_source.Handle == IntPtr.Zero)
                throw new Win32Exception("Windows did not create a valid global-shortcut message window.");
            _source.AddHook(WindowMessageHook);
            _coordinator = new ShortcutRegistrationCoordinator(this);
            StartupDiagnostics.Write("Global shortcut message target created.");
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or ArgumentException)
        {
            StartupDiagnostics.WriteException("Global shortcut message target unavailable", ex);
            _source?.Dispose();
            _source = null;
        }
    }

    public bool IsAvailable => _source is not null && _source.Handle != IntPtr.Zero && !_disposed;

    public bool IsRegistered => _coordinator?.IsRegistered == true;

    public GlobalShortcutCombination? ActiveCombination => _coordinator?.ActiveCombination;

    public string? UnavailableReason => IsAvailable ? null : "Windows could not create the shortcut message target.";

    public ShortcutRegistrationResult Enable(GlobalShortcutCombination combination) =>
        _coordinator?.Enable(combination) ?? new ShortcutRegistrationResult(false, false, null);

    public ShortcutRegistrationResult Disable() =>
        _coordinator?.Disable() ?? new ShortcutRegistrationResult(false, false, null);

    public ShortcutRegistrationResult Replace(GlobalShortcutCombination combination) =>
        _coordinator?.Replace(combination) ?? new ShortcutRegistrationResult(false, false, null);

    public bool TryRegister(GlobalShortcutCombination combination, out int errorCode)
    {
        if (!IsAvailable || !GlobalShortcutPolicy.IsValid(combination))
        {
            errorCode = 0;
            return false;
        }

        var modifiers = (uint)combination.Modifiers | ModifierNoRepeat;
        var registered = RegisterHotKey(_source!.Handle, HotKeyId, modifiers, (uint)combination.VirtualKey);
        errorCode = registered ? 0 : Marshal.GetLastWin32Error();
        return registered;
    }

    public bool TryUnregister(out int errorCode)
    {
        if (!IsAvailable)
        {
            errorCode = 0;
            return false;
        }

        var unregistered = UnregisterHotKey(_source!.Handle, HotKeyId);
        errorCode = unregistered ? 0 : Marshal.GetLastWin32Error();
        return unregistered;
    }

    public void Dispose()
    {
        if (_disposed) return;
        var result = _coordinator?.Release();
        if (result is { Succeeded: false })
            StartupDiagnostics.Write($"Global shortcut unregistration failed; Win32={result.ErrorCode}. The message window will be destroyed to release its registrations.");

        _disposed = true;
        if (_source is { } source)
        {
            source.RemoveHook(WindowMessageHook);
            source.Dispose();
            _source = null;
            StartupDiagnostics.Write("Global shortcut message hook removed and target destroyed.");
        }

        GC.SuppressFinalize(this);
    }

    private IntPtr WindowMessageHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (!_disposed && message == WindowMessageHotKey && wParam.ToInt32() == HotKeyId
            && _source is not null && _source.Handle != IntPtr.Zero && hwnd == _source.Handle)
        {
            handled = true;
            try
            {
                _shortcutPressed();
            }
            catch (Exception ex)
            {
                StartupDiagnostics.WriteException("Global shortcut callback failed", ex);
            }
        }

        return IntPtr.Zero;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr windowHandle, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr windowHandle, int id);
}
