using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows;
using ChatOverlay.Core;
using Application = System.Windows.Application;

namespace ChatOverlay;

public partial class App : Application, IDisposable
{
    private SingleInstanceLease? _instanceLease;
    private GlobalShortcutService? _shortcutService;
    private TrayIconController? _trayIcon;
    private bool _disposed;
    private bool _shutdownRequested;

    static App()
    {
        if (!System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.PerMonitorV2))
            throw new InvalidOperationException("Per-monitor DPI awareness could not be configured before WPF startup.");
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        StartupDiagnostics.Write("Application startup entered.");
        try
        {
            StartupDiagnostics.Write("Single-instance acquisition started.");
            var sid = WindowsIdentity.GetCurrent().User?.Value
                ?? throw new InvalidOperationException("Could not determine the current Windows user.");
            _instanceLease = SingleInstanceLease.TryAcquire($"Local\\ChatOverlay-{sid}");
            if (_instanceLease is null)
            {
                StartupDiagnostics.Write("Secondary instance determined.");
                await ActivateExistingWindowAsync();
                RequestShutdown();
                return;
            }

            StartupDiagnostics.Write("Primary instance determined.");
            base.OnStartup(e);
            StartupDiagnostics.Write("Native window creation started.");
            var chatWindow = new MainWindow();
            MainWindow = chatWindow;
            _shortcutService = new GlobalShortcutService(chatWindow.TogglePresentationFromShortcut);
            var shortcutResult = chatWindow.InitializeGlobalShortcut(_shortcutService);
            _trayIcon = new TrayIconController(
                () => chatWindow.CurrentPresentationState,
                () => chatWindow.IsAlwaysOnTop,
                () => chatWindow.IsHideConversationEnabled,
                chatWindow.SetHideConversation,
                chatWindow.OpenFromTray,
                chatWindow.CollapseFromTray,
                chatWindow.SetAlwaysOnTop,
                chatWindow.OpenSettings,
                RequestShutdown);
            chatWindow.SetRuntimeUpdateNotifier(_trayIcon.ShowRuntimeUpdateAvailable);
            if (chatWindow.SettingsSnapshot.GlobalShortcutEnabled && !shortcutResult.Succeeded)
            {
                var message = shortcutResult.ErrorCode == 1409
                    ? "Another application is using the saved shortcut. Open Settings to choose another combination."
                    : "Windows could not register the saved shortcut. Open Settings to choose another combination.";
                _trayIcon.ShowShortcutUnavailable(message);
                StartupDiagnostics.Write($"Global shortcut registration failed during startup; Win32={shortcutResult.ErrorCode}.");
            }
            StartupDiagnostics.Write("Native window created; display requested.");
            chatWindow.Show();
            StartupDiagnostics.Write("Main window first presentation completed.");
        }
        catch (Exception ex)
        {
            StartupDiagnostics.WriteException("Startup failed", ex);
            throw;
        }
    }

    public void RequestShutdown()
    {
        if (_shutdownRequested) return;
        _shutdownRequested = true;
        StartupDiagnostics.Write("Application shutdown requested.");
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _shutdownRequested = true;
        StartupDiagnostics.Write("Application exit.");
        Dispose();
        base.OnExit(e);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _trayIcon?.Dispose();
        _trayIcon = null;
        _shortcutService?.Dispose();
        _shortcutService = null;
        _instanceLease?.Dispose();
        _instanceLease = null;
        StartupDiagnostics.Write("Single-instance lease released.");
        GC.SuppressFinalize(this);
    }

    private static async Task ActivateExistingWindowAsync()
    {
        const int restoreWindowMessage = 0x8051;
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var previous = IntPtr.Zero;
            IntPtr handle;
            while ((handle = FindWindowEx(IntPtr.Zero, previous, null, "ChatOverlay")) != IntPtr.Zero)
            {
                if (IsExpectedPrimaryWindow(handle))
                {
                    if (IsExpectedPrimaryWindow(handle) && PostMessage(handle, restoreWindowMessage, IntPtr.Zero, IntPtr.Zero))
                        StartupDiagnostics.Write("Existing primary window activation requested.");
                    else
                        StartupDiagnostics.Write($"Existing primary window activation failed; Win32={Marshal.GetLastWin32Error()}.");
                    return;
                }
                previous = handle;
            }
            await Task.Delay(100);
        }
        StartupDiagnostics.Write("Primary window was not found before activation timeout.");
    }

    private static bool IsExpectedPrimaryWindow(IntPtr handle)
    {
        _ = GetWindowThreadProcessId(handle, out var processId);
        if (processId == 0) return false;
        try
        {
            using var candidate = Process.GetProcessById((int)processId);
            using var current = Process.GetCurrentProcess();
            var currentPath = Environment.ProcessPath;
            var candidatePath = candidate.MainModule?.FileName;
            return SingleInstanceActivationPolicy.IsSameApplicationInstance(
                currentPath,
                candidatePath,
                current.SessionId,
                candidate.SessionId);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
            StartupDiagnostics.Write($"Existing-window identity check failed: {ex.GetType().Name}.");
            return false;
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr childAfter, string? className, string windowName);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
}
