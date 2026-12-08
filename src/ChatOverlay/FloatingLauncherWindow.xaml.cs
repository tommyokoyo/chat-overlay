using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using ChatOverlay.Core;
using Application = System.Windows.Application;
using Point = System.Windows.Point;

namespace ChatOverlay;

public partial class FloatingLauncherWindow : Window
{
    public const double LauncherSize = 52;
    private const double WorkAreaMargin = 16;
    private const int DisplayChangeMessage = 0x007E;
    private readonly MainWindow _mainWindow;
    private Point _pressPoint;
    private Point _lastPoint;
    private bool _pressed;
    private bool _dragged;
    private bool _closing;

    public FloatingLauncherWindow(MainWindow mainWindow, Point initialPosition)
    {
        InitializeComponent();
        _mainWindow = mainWindow;
        Left = initialPosition.X;
        Top = initialPosition.Y;
        SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            if (handle != IntPtr.Zero)
            {
                HwndSource.FromHwnd(handle)?.AddHook(WindowMessageHook);
                StartupDiagnostics.Write("Launcher native hook installed.");
            }
        };
        Closing += (_, _) => RemoveNativeHook();
        Closed += (_, _) => StartupDiagnostics.Write("Launcher window closed.");
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        RevalidatePosition();
    }

    public void RevalidatePosition()
    {
        if (!IsLoaded || _closing) return;
        ClampToCurrentMonitor(WorkAreaMargin);
    }

    private void Launcher_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _pressPoint = PointToScreen(e.GetPosition(this));
        _lastPoint = _pressPoint;
        _pressed = true;
        _dragged = false;
        Mouse.Capture(LauncherButton);
        e.Handled = true;
    }

    private void Launcher_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_pressed || e.LeftButton != MouseButtonState.Pressed) return;
        var point = PointToScreen(e.GetPosition(this));
        var totalDelta = point - _pressPoint;
        var pixelDelta = point - _lastPoint;
        _lastPoint = point;
        var transform = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice;
        var delta = transform?.Transform(pixelDelta) ?? pixelDelta;
        var totalDipDelta = transform?.Transform(totalDelta) ?? totalDelta;
        if (!_dragged && (Math.Abs(totalDipDelta.X) > SystemParameters.MinimumHorizontalDragDistance
            || Math.Abs(totalDipDelta.Y) > SystemParameters.MinimumVerticalDragDistance))
            _dragged = true;
        if (!_dragged) return;
        Left += delta.X;
        Top += delta.Y;
        ClampToCurrentMonitor(0);
    }

    private void Launcher_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_pressed) return;
        _pressed = false;
        Mouse.Capture(null);
        if (!_dragged) RestoreMainWindow();
        else _mainWindow.RememberLauncherPosition(Left, Top);
        e.Handled = true;
    }

    private void Launcher_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Space)
        {
            RestoreMainWindow();
            e.Handled = true;
        }
    }

    private void OpenMenuItem_Click(object sender, RoutedEventArgs e) => RestoreMainWindow();
    private void SettingsMenuItem_Click(object sender, RoutedEventArgs e) => _mainWindow.OpenSettings();
    private void ExitMenuItem_Click(object sender, RoutedEventArgs e) => ((App)Application.Current).RequestShutdown();

    private void RestoreMainWindow()
    {
        _mainWindow.ExpandFromLauncher();
    }

    private void ClampToCurrentMonitor(double margin)
    {
        if (_closing) return;
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;
        var fallback = new WorkArea(SystemParameters.WorkArea.Left, SystemParameters.WorkArea.Top,
            SystemParameters.WorkArea.Right, SystemParameters.WorkArea.Bottom);
        var area = MonitorWorkArea.ForWindow(handle, fallback);
        var minLeft = area.Left + margin;
        var minTop = area.Top + margin;
        var maxLeft = Math.Max(minLeft, area.Right - Width - margin);
        var maxTop = Math.Max(minTop, area.Bottom - Height - margin);
        Left = Math.Clamp(Left, minLeft, maxLeft);
        Top = Math.Clamp(Top, minTop, maxTop);
        _mainWindow.RememberLauncherPosition(Left, Top);
    }

    private IntPtr WindowMessageHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (!_closing && message == DisplayChangeMessage
            && !Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!_closing && IsLoaded) RevalidatePosition();
            }));
        }
        return IntPtr.Zero;
    }

    private void RemoveNativeHook()
    {
        if (_closing) return;
        _closing = true;
        var handle = new WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero)
        {
            HwndSource.FromHwnd(handle)?.RemoveHook(WindowMessageHook);
            StartupDiagnostics.Write("Launcher native hook removed before HWND destruction.");
        }
    }
}
