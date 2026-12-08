using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ChatOverlay.Core;
using ChatOverlay.Native;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;
using Point = System.Windows.Point;

namespace ChatOverlay;

public partial class MainWindow : Window, IDisposable
{
    private const int MaximumAutomaticRecoveries = 2;
    private WebView2? _webView;
    private CoreWebView2Environment? _browserEnvironment;
    private BrowserInitializationState _state;
    private bool _closed;
    private bool _disposed;
    private bool _shutdownStarted;
    private int _recoveryAttempts;
    private bool _recoveryRequested;
    private readonly PresentationSettingsStore _settingsStore = new();
    private PresentationSettings _settings;
    private FloatingLauncherWindow? _launcher;
    private Point? _sessionLauncherPosition;
    private readonly PresentationLifecycle _presentation = new();
    private readonly CaptureProtectionController _captureProtection = new(new WindowsCaptureProtectionApi());
    private bool _settingsReady;
    private const int RestoreWindowMessage = 0x8051;
    private readonly BrowserStartupGate _startupGate = new();
    private readonly Stopwatch _startupElapsed = Stopwatch.StartNew();
    private int _webViewCreationCount;
    private int _controllerInitializationCount;
    private int _initialNavigationRequestCount;
    private int _navigationStartedCount;
    private int _navigationRedirectCount;
    private int _navigationCompletedCount;
    private int _navigationFailureCount;
    private NavigationSource? _pendingApplicationNavigationSource;
    private int _reloadRequestCount;
    private int _preNavigationSizeChangeCount;
    private int _preNavigationLocationChangeCount;
    private int _preNavigationVisibilityChangeCount;
    private bool _startupNavigationCompleted;
    private bool _firstContentRendered;
    private readonly StartupPresentationLifecycle _startupPresentation = new();
    private readonly DispatcherTimer _startupTimeout = new() { Interval = TimeSpan.FromSeconds(45) };
    private readonly System.Windows.Media.RotateTransform _spinnerRotation = new();
    private bool _browserAwaitingFirstSuccessfulNavigation;
    private bool _readinessEvaluationQueued;
    private bool _layoutWaitSubscribed;
    private GlobalShortcutService? _shortcutService;
    private SettingsWindow? _settingsWindow;
    private bool _synchronizingTopmostToggle;
    private bool _hideConversationEnabled;
    private bool _loadingAnimationRunning;
    private Action? _runtimeUpdateNotifier;
    private readonly HashSet<BrowserPopupWindow> _popupWindows = [];

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var windowHandle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (windowHandle != IntPtr.Zero && System.Windows.Interop.HwndSource.FromHwnd(windowHandle) is { } source)
            source.AddHook(WindowMessageHook);
        if (_settings.CaptureProtectionEnabled)
            ApplyCaptureProtectionPreference(requested: true, persist: false);
        StartupDiagnostics.Write($"Main window native source initialized at {_startupElapsed.ElapsedMilliseconds} ms.");
        ApplyNativeWindowAppearance();
    }

    public MainWindow()
    {
        var settingsLoad = Stopwatch.StartNew();
        _settings = _settingsStore.Load();
        settingsLoad.Stop();
        StartupDiagnostics.Write($"Presentation settings loaded in {settingsLoad.Elapsed.TotalMilliseconds:0.0} ms.");
        InitializeComponent();
        LoadingSpinnerArc.RenderTransform = _spinnerRotation;
        _startupTimeout.Tick += StartupTimeout_Tick;
        StartupDiagnostics.Write($"Main window constructed at {_startupElapsed.ElapsedMilliseconds} ms.");
        var workArea = SystemParameters.WorkArea;
        var startupSize = PresentationSettings.GetStartupSize(workArea.Width, workArea.Height);
        MinWidth = Math.Min(360, workArea.Width);
        MinHeight = Math.Min(400, workArea.Height);
        Width = startupSize.Width;
        Height = startupSize.Height;
        Opacity = PresentationSettings.ExpandedOpacity;
        Topmost = _settings.AlwaysOnTop;
        TopmostToggle.IsChecked = _settings.AlwaysOnTop;
        PositionInitialWindow();
        StartupDiagnostics.Write($"Initial geometry applied before display at {_startupElapsed.ElapsedMilliseconds} ms ({Width:0}x{Height:0} DIP at {Left:0},{Top:0}).");
        _settingsReady = true;
        Loaded += MainWindow_Loaded;
        StateChanged += MainWindow_StateChanged;
        LocationChanged += MainWindow_LocationChanged;
        SizeChanged += MainWindow_SizeChanged;
        IsVisibleChanged += MainWindow_IsVisibleChanged;
        ContentRendered += MainWindow_ContentRendered;
        Closing += MainWindow_Closing;
        Closed += (_, _) => Dispose();
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        var shouldInitialize = _startupGate.TryBeginInitialization();
        StartupDiagnostics.Write($"Main window Loaded notification {_startupGate.LoadedNotifications} at {_startupElapsed.ElapsedMilliseconds} ms; initialization requested={shouldInitialize}.");
        if (shouldInitialize)
        {
            _startupTimeout.Start();
            await InitializeBrowserAsync();
        }
    }

    private void MainWindow_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!_startupNavigationCompleted) _preNavigationSizeChangeCount++;
        KeepWindowAccessible();
    }

    private void MainWindow_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!_startupNavigationCompleted) _preNavigationVisibilityChangeCount++;
        UpdateLoadingAnimationState();
    }

    private void MainWindow_LocationChanged(object? sender, EventArgs e)
    {
        if (!_startupNavigationCompleted) _preNavigationLocationChangeCount++;
        KeepWindowAccessible();
    }

    private void MainWindow_ContentRendered(object? sender, EventArgs e)
    {
        if (_firstContentRendered) return;
        _firstContentRendered = true;
        StartupDiagnostics.Write($"Main window first content rendered at {_startupElapsed.ElapsedMilliseconds} ms.");
    }

    private void StartupTimeout_Tick(object? sender, EventArgs e)
    {
        if (!_startupPresentation.TryMarkInitializationFailed()) return;
        if (_state == BrowserInitializationState.Initializing)
        {
            SetState(BrowserInitializationState.Failed);
            DisposeBrowser();
        }
        ShowStartupFailure("ChatGPT is taking longer than expected to load. Check your connection, then retry.");
        StartupDiagnostics.Write($"Startup loading timed out at {_startupElapsed.ElapsedMilliseconds} ms.");
    }

    private void UpdateLoadingAnimationState()
    {
        var shouldRun = _startupPresentation.ShouldAnimateLoading(IsVisible, _hideConversationEnabled);
        if (shouldRun == _loadingAnimationRunning) return;
        _loadingAnimationRunning = shouldRun;
        _spinnerRotation.BeginAnimation(
            System.Windows.Media.RotateTransform.AngleProperty,
            shouldRun
                ? new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.2)) { RepeatBehavior = RepeatBehavior.Forever }
                : null);
    }

    private void StopLoadingAnimation() => UpdateLoadingAnimationState();

    private void ShowStartupLoading()
    {
        StartupLoadingContent.Visibility = Visibility.Visible;
        StartupErrorContent.Visibility = Visibility.Collapsed;
        StartupPanel.Visibility = Visibility.Visible;
        ErrorPanel.Visibility = Visibility.Collapsed;
        UpdateLoadingAnimationState();
        _startupTimeout.Start();
    }

    private void ShowStartupFailure(string message)
    {
        _startupTimeout.Stop();
        StopLoadingAnimation();
        StartupErrorText.Text = message;
        StartupLoadingContent.Visibility = Visibility.Collapsed;
        StartupErrorContent.Visibility = Visibility.Visible;
        StartupPanel.Visibility = Visibility.Visible;
    }

    private void QueueBrowserReveal()
    {
        if (_readinessEvaluationQueued || _closed || _disposed) return;
        _readinessEvaluationQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            _readinessEvaluationQueued = false;
            TryRevealBrowserAfterLayout();
        }));
    }

    private void TryRevealBrowserAfterLayout()
    {
        if (_closed || _disposed || _webView is null || !_browserAwaitingFirstSuccessfulNavigation) return;
        if (!BrowserHost.IsArrangeValid || BrowserHost.ActualWidth <= 0 || BrowserHost.ActualHeight <= 0)
        {
            if (!_layoutWaitSubscribed)
            {
                BrowserHost.LayoutUpdated += BrowserHost_LayoutUpdated;
                _layoutWaitSubscribed = true;
            }
            return;
        }

        if (_layoutWaitSubscribed)
        {
            BrowserHost.LayoutUpdated -= BrowserHost_LayoutUpdated;
            _layoutWaitSubscribed = false;
        }

        if (_startupPresentation.State == StartupPresentationState.Loading)
        {
            if (!_startupPresentation.TryMarkReady()) return;
            _startupTimeout.Stop();
            StopLoadingAnimation();
            StartupPanel.Visibility = Visibility.Collapsed;
        }
        else if (_startupPresentation.State != StartupPresentationState.Ready)
        {
            return;
        }

        _browserAwaitingFirstSuccessfulNavigation = false;
        _webView.Visibility = _hideConversationEnabled ? Visibility.Hidden : Visibility.Visible;
        ErrorPanel.Visibility = Visibility.Collapsed;
        StartupDiagnostics.Write($"Browser content revealed after successful top-level navigation and host layout at {_startupElapsed.ElapsedMilliseconds} ms.");
    }

    private void BrowserHost_LayoutUpdated(object? sender, EventArgs e) => QueueBrowserReveal();

    private async void StartupRetryButton_Click(object sender, RoutedEventArgs e) => await RetryBrowserAsync();

    private async Task RetryBrowserAsync()
    {
        if (_closed || _disposed) return;
        var startupRetry = _startupPresentation.TryBeginRetry();
        if (startupRetry) ShowStartupLoading();
        if (_state == BrowserInitializationState.Ready && _webView?.CoreWebView2 is { } core)
        {
            ErrorText.Text = "Retrying the current page…";
            if (!startupRetry) RetryButton.Visibility = Visibility.Collapsed;
            _reloadRequestCount++;
            StartupDiagnostics.Write($"User-requested browser reload; count={_reloadRequestCount}.");
            if (startupRetry) _browserAwaitingFirstSuccessfulNavigation = true;
            core.Reload();
            return;
        }

        _recoveryAttempts = 0;
        _recoveryRequested = false;
        await InitializeBrowserAsync();
    }

    private void PositionInitialWindow()
    {
        WindowStartupLocation = WindowStartupLocation.Manual;
        var area = SystemParameters.WorkArea;
        var position = WindowPlacement.TopRight(
            new WorkArea(area.Left, area.Top, area.Right, area.Bottom), Width, 24);
        Left = position.Left;
        Top = position.Top;
    }

    private void KeepWindowAccessible()
    {
        if (!IsLoaded || WindowState == WindowState.Minimized) return;
        var left = SystemParameters.VirtualScreenLeft;
        var top = SystemParameters.VirtualScreenTop;
        var right = left + SystemParameters.VirtualScreenWidth;
        var bottom = top + SystemParameters.VirtualScreenHeight;
        Left = Math.Clamp(Left, left - Width + MinWidth, right - MinWidth);
        Top = Math.Clamp(Top, top - Height + MinHeight, bottom - MinHeight);
    }

    private void MainWindow_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized && _presentation.State == PresentationState.Expanded)
            Collapse();
        else if (WindowState != WindowState.Minimized && _presentation.State == PresentationState.Collapsed)
            ExpandFromLauncher();
    }

    private void CollapseButton_Click(object sender, RoutedEventArgs e) => Collapse();

    private void Collapse()
    {
        if (!_presentation.CanProcessCallbacks || !_presentation.TryBeginCollapse()) return;
        StartupDiagnostics.Write("Collapse requested.");
        try
        {
            if (_launcher is null)
            {
                var defaultPosition = GetDefaultLauncherPosition();
                var position = LauncherPlacement.ResolveSessionPosition(
                    _sessionLauncherPosition is { } session ? (session.X, session.Y) : null,
                    (defaultPosition.X, defaultPosition.Y));
                _sessionLauncherPosition = new Point(position.Left, position.Top);
                _launcher = new FloatingLauncherWindow(this, _sessionLauncherPosition.Value);
            }
            _launcher.RevalidatePosition();
            _launcher.Show();
            StartupDiagnostics.Write("Floating launcher displayed.");
            ShowInTaskbar = false;
            Hide();
            _presentation.CompleteCollapse();
            StartupDiagnostics.Write("Main window hidden after collapse.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception)
        {
            StartupDiagnostics.WriteException("Collapse failed", ex);
            if (!_presentation.CancelCollapse()) return;
            ShowInTaskbar = true;
            WindowState = WindowState.Normal;
            Show();
            ErrorText.Text = "The floating launcher could not be displayed. ChatOverlay remains expanded.";
            ErrorPanel.Visibility = Visibility.Visible;
        }
    }

    public void ExpandFromLauncher()
    {
        if (!_presentation.CanProcessCallbacks) return;
        var restoring = _presentation.TryBeginRestore();
        if (!restoring && _presentation.State != PresentationState.Expanded) return;
        StartupDiagnostics.Write("Restore requested.");
        try
        {
            ShowInTaskbar = true;
            WindowState = WindowState.Normal;
            Topmost = _settings.AlwaysOnTop;
            Show();
            StartupDiagnostics.Write("Main window displayed after restore.");
            Activate();
            _launcher?.Hide();
            if (restoring) _presentation.CompleteRestore();
            StartupDiagnostics.Write("Floating launcher hidden after restore.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception)
        {
            StartupDiagnostics.WriteException("Restore failed", ex);
            if (_shutdownStarted || (restoring && !_presentation.CancelRestore())) return;
            ShowInTaskbar = false;
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => ((App)Application.Current).RequestShutdown();

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e) => BeginShutdown();

    private void BeginShutdown()
    {
        if (_shutdownStarted) return;
        _shutdownStarted = true;
        _closed = true;
        _startupPresentation.BeginShutdown();
        _startupTimeout.Stop();
        StopLoadingAnimation();
        _presentation.BeginShutdown();
        StartupDiagnostics.Write("Shutdown requested; presentation callbacks disabled.");
        _settingsWindow?.Close();
        _settingsWindow = null;
        foreach (var popup in _popupWindows.ToArray()) popup.Close();
        _popupWindows.Clear();
        SaveSettings();
        RemoveNativeWindowHook();
        if (_launcher is not null)
        {
            StartupDiagnostics.Write("Launcher cleanup delegated to application shutdown.");
            _launcher = null;
        }
    }

    private void RemoveNativeWindowHook()
    {
        var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero && System.Windows.Interop.HwndSource.FromHwnd(handle) is { } source)
        {
            source.RemoveHook(WindowMessageHook);
            StartupDiagnostics.Write("Main window native hook removed before HWND destruction.");
        }
    }

    private void Header_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed
            && e.OriginalSource is not System.Windows.Controls.Primitives.ButtonBase)
            DragMove();
    }

    private void Controls_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e) => e.Handled = true;

    private void TopmostToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_synchronizingTopmostToggle || TopmostToggle.IsChecked is not { } enabled) return;
        SetAlwaysOnTop(enabled);
    }

    internal PresentationState CurrentPresentationState => _presentation.State;

    internal bool IsAlwaysOnTop => Topmost;

    internal PresentationSettings SettingsSnapshot => _settings;

    internal bool IsHideConversationEnabled => _hideConversationEnabled;

    internal void SetRuntimeUpdateNotifier(Action notifier) => _runtimeUpdateNotifier = notifier;

    internal void ToggleHideConversation() => SetHideConversation(HideConversationPolicy.Toggle(_hideConversationEnabled));

    internal void SetHideConversation(bool enabled)
    {
        if (_closed || _disposed || _hideConversationEnabled == enabled) return;
        _hideConversationEnabled = enabled;
        HideConversationPanel.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        if (_webView is not null)
        {
            _webView.Visibility = enabled || _startupPresentation.State != StartupPresentationState.Ready
                ? Visibility.Hidden
                : Visibility.Visible;
        }

        _settingsWindow?.UpdateHideConversation(enabled);
        UpdateLoadingAnimationState();
        StartupDiagnostics.Write($"Hide Conversation {(enabled ? "enabled" : "disabled")}.");
    }

    internal ShortcutRegistrationResult InitializeGlobalShortcut(GlobalShortcutService service)
    {
        _shortcutService = service;
        return _settings.GlobalShortcutEnabled
            ? service.Enable(_settings.ShortcutCombination)
            : new ShortcutRegistrationResult(true, false, null);
    }

    internal void TogglePresentationFromShortcut()
    {
        if (_shutdownStarted || _closed || !_presentation.CanProcessCallbacks) return;
        switch (_presentation.GetToggleAction())
        {
            case PresentationToggleAction.Collapse:
                Collapse();
                break;
            case PresentationToggleAction.Restore:
                ExpandFromLauncher();
                break;
        }
    }

    internal void CollapseFromTray()
    {
        if (!_closed && !_shutdownStarted && _presentation.CanProcessCallbacks) Collapse();
    }

    internal void OpenFromTray()
    {
        if (!_closed && !_shutdownStarted && _presentation.CanProcessCallbacks) ExpandFromLauncher();
    }

    internal void OpenSettings()
    {
        if (_shutdownStarted || _closed || !_presentation.CanProcessCallbacks) return;
        if (_presentation.State == PresentationState.Collapsed) ExpandFromLauncher();

        if (_settingsWindow is { } existing)
        {
            if (!existing.IsVisible) existing.Show();
            existing.Activate();
            return;
        }

        var shortcutIsRegistered = _shortcutService?.IsRegistered == true;
        var shortcutStatus = _settings.GlobalShortcutEnabled
            ? shortcutIsRegistered ? "The global shortcut is active." : "The shortcut is enabled in settings but is not registered. Choose another combination or disable it."
            : "The global shortcut is disabled.";
        var window = new SettingsWindow(
            _settings,
            shortcutIsRegistered,
            shortcutStatus,
            SetAlwaysOnTop,
            _hideConversationEnabled,
            SetHideConversation,
            _settings.CaptureProtectionEnabled,
            _captureProtection.Status,
            SetCaptureProtection,
            SetGlobalShortcutEnabled,
            SetGlobalShortcutCombination)
        {
            Owner = this
        };
        _settingsWindow = window;
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_settingsWindow, window)) _settingsWindow = null;
        };
        window.Show();
        window.Activate();
    }

    private CaptureProtectionStatus SetCaptureProtection(bool enabled)
    {
        if (_closed || _disposed) return _captureProtection.Status;
        _settings = _settings with { CaptureProtectionEnabled = enabled };
        var status = ApplyCaptureProtectionPreference(enabled, persist: true);
        _settingsWindow?.UpdateCaptureProtection(enabled, status);
        return status;
    }

    private CaptureProtectionStatus ApplyCaptureProtectionPreference(bool requested, bool persist)
    {
        var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        var status = _captureProtection.SetRequested(requested, handle);
        if (persist && _settingsReady) SaveSettings();
        StartupDiagnostics.Write($"Capture protection request: requested={status.IsRequested}, applied={status.IsApplied}, outcome={status.Outcome}, Win32={status.NativeErrorCode?.ToString(CultureInfo.InvariantCulture) ?? "none"}.");
        return status;
    }

    internal void SetAlwaysOnTop(bool enabled)
    {
        Topmost = enabled;
        if (TopmostToggle.IsChecked != enabled)
        {
            _synchronizingTopmostToggle = true;
            TopmostToggle.IsChecked = enabled;
            _synchronizingTopmostToggle = false;
        }

        _settings = _settings with { AlwaysOnTop = enabled };
        _settingsWindow?.UpdateAlwaysOnTop(enabled);
        if (_settingsReady) SaveSettings();
    }

    private ShortcutSettingsUpdateResult SetGlobalShortcutEnabled(bool enabled)
    {
        if (enabled)
        {
            var result = _shortcutService?.Enable(_settings.ShortcutCombination)
                ?? new ShortcutRegistrationResult(false, false, null);
            if (result.Succeeded)
            {
                _settings = _settings with { GlobalShortcutEnabled = true };
                SaveSettings();
                return CreateShortcutUpdate(result, true, "Global shortcut enabled.");
            }

            return CreateShortcutUpdate(result, _settings.GlobalShortcutEnabled, DescribeShortcutFailure(result));
        }

        var disableResult = _shortcutService?.Disable()
            ?? new ShortcutRegistrationResult(false, false, null);
        if (disableResult.Succeeded)
        {
            _settings = _settings with { GlobalShortcutEnabled = false };
            SaveSettings();
            return CreateShortcutUpdate(disableResult, false, "Global shortcut disabled.");
        }

        return CreateShortcutUpdate(disableResult, _settings.GlobalShortcutEnabled, DescribeShortcutFailure(disableResult));
    }

    private ShortcutSettingsUpdateResult SetGlobalShortcutCombination(GlobalShortcutCombination combination)
    {
        if (GlobalShortcutPolicy.GetValidationError(combination) is { } validationError)
            return CreateShortcutUpdate(
                new ShortcutRegistrationResult(false, _shortcutService?.IsRegistered == true, _shortcutService?.ActiveCombination),
                _settings.GlobalShortcutEnabled,
                validationError);

        if (!_settings.GlobalShortcutEnabled)
        {
            _settings = _settings with
            {
                GlobalShortcutModifiers = (int)combination.Modifiers,
                GlobalShortcutVirtualKey = combination.VirtualKey
            };
            SaveSettings();
            return CreateShortcutUpdate(
                new ShortcutRegistrationResult(true, false, null),
                false,
                "Shortcut saved. Enable it to register this combination.");
        }

        var result = _shortcutService?.Replace(combination)
            ?? new ShortcutRegistrationResult(false, false, null);
        if (result.Succeeded)
        {
            _settings = _settings with
            {
                GlobalShortcutModifiers = (int)combination.Modifiers,
                GlobalShortcutVirtualKey = combination.VirtualKey
            };
            SaveSettings();
            return CreateShortcutUpdate(result, true, "Global shortcut updated.");
        }

        var enabledPreference = _settings.GlobalShortcutEnabled;
        if (!result.IsRegistered)
        {
            enabledPreference = false;
            _settings = _settings with { GlobalShortcutEnabled = false };
            SaveSettings();
        }

        return CreateShortcutUpdate(result, enabledPreference, DescribeShortcutFailure(result));
    }

    private ShortcutSettingsUpdateResult CreateShortcutUpdate(
        ShortcutRegistrationResult result,
        bool enabledPreference,
        string message) =>
        new(result.Succeeded, enabledPreference, result.IsRegistered, _settings.ShortcutCombination, message);

    private static string DescribeShortcutFailure(ShortcutRegistrationResult result)
    {
        var reason = result.ErrorCode == 1409
            ? "Another application is using that shortcut."
            : result.ErrorCode == 0
                ? "Windows could not create or update the shortcut registration."
                : $"Windows could not register the shortcut (error {result.ErrorCode}).";

        if (result.RollbackErrorCode != 0)
            return $"{reason} Windows also could not restore the previous shortcut (error {result.RollbackErrorCode}); the global shortcut is now disabled.";
        if (result.ActiveCombination.HasValue)
            return $"{reason} The previous shortcut remains active.";
        return $"{reason} The global shortcut is not active.";
    }

    private Point GetDefaultLauncherPosition()
    {
        var fallback = new WorkArea(SystemParameters.WorkArea.Left, SystemParameters.WorkArea.Top, SystemParameters.WorkArea.Right, SystemParameters.WorkArea.Bottom);
        var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        var area = MonitorWorkArea.ForWindow(handle, fallback);
        var point = LauncherPlacement.BottomRight(area, FloatingLauncherWindow.LauncherSize, FloatingLauncherWindow.LauncherSize);
        return new Point(point.Left, point.Top);
    }

    public void RememberLauncherPosition(double left, double top) => _sessionLauncherPosition = new Point(left, top);

    private PresentationSettings CaptureSettings() => _settings with
    {
        AlwaysOnTop = TopmostToggle.IsChecked == true
    };

    private void SaveSettings()
    {
        try
        {
            _settingsStore.Save(CaptureSettings());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StartupDiagnostics.Write($"Presentation settings save failed: {ex.GetType().Name}.");
        }
    }

    private async Task InitializeBrowserAsync(bool recovering = false, string? restoreAddress = null)
    {
        if (_closed || _disposed || _state is BrowserInitializationState.Initializing or BrowserInitializationState.Recovering) return;
        if (recovering ? (!_recoveryRequested || _state is not (BrowserInitializationState.Ready or BrowserInitializationState.Failed))
            : _state is BrowserInitializationState.Ready or BrowserInitializationState.Closed) return;
        StartupDiagnostics.Write($"WebView2 initialization requested at {_startupElapsed.ElapsedMilliseconds} ms; recovery={recovering}.");
        SetState(recovering ? BrowserInitializationState.Recovering : BrowserInitializationState.Initializing);
        ErrorPanel.Visibility = recovering ? Visibility.Visible : Visibility.Collapsed;
        RetryButton.Visibility = Visibility.Collapsed;
        if (recovering) ErrorText.Text = "Recovering the browser…";
        DisposeBrowser();
        var webView = new WebView2
        {
            DefaultBackgroundColor = System.Drawing.Color.FromArgb(255, 23, 27, 39),
            Visibility = Visibility.Hidden
        };
        _webViewCreationCount++;
        _webView = webView;
        BrowserHost.Content = webView;

        try
        {
            var profile = BrowserProfile.GetUserDataDirectory();
            Directory.CreateDirectory(profile);
            if (_browserEnvironment is null)
            {
                var environmentInitialization = Stopwatch.StartNew();
                var createdEnvironment = await CoreWebView2Environment.CreateAsync(userDataFolder: profile);
                environmentInitialization.Stop();
                if (_closed || _disposed || !ReferenceEquals(_webView, webView)) return;
                _browserEnvironment = createdEnvironment;
                createdEnvironment.NewBrowserVersionAvailable += BrowserEnvironment_NewBrowserVersionAvailable;
                StartupDiagnostics.Write($"WebView2 environment initialization completed in {environmentInitialization.Elapsed.TotalMilliseconds:0.0} ms.");
            }
            var environment = _browserEnvironment;
            if (_closed || _disposed || !ReferenceEquals(_webView, webView)) return;
            var controllerInitialization = Stopwatch.StartNew();
            await webView.EnsureCoreWebView2Async(environment);
            controllerInitialization.Stop();
            _controllerInitializationCount++;
            if (_closed || _disposed || !ReferenceEquals(_webView, webView)) return;
            StartupDiagnostics.Write($"WebView2 controller initialization completed in {controllerInitialization.Elapsed.TotalMilliseconds:0.0} ms.");

            var core = webView.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = true;
            core.Settings.IsWebMessageEnabled = false;
            core.NavigationStarting += Core_NavigationStarting;
            core.NavigationCompleted += Core_NavigationCompleted;
            core.ProcessFailed += Core_ProcessFailed;
            core.NewWindowRequested += Core_NewWindowRequested;
            core.PermissionRequested += Core_PermissionRequested;
            core.DownloadStarting += Core_DownloadStarting;
            StartupDiagnostics.Write("Browser event subscriptions attached.");
            SetState(BrowserInitializationState.Ready);
            var destination = recovering
                ? NavigationPolicy.GetSafeRecoveryDestination(restoreAddress).AbsoluteUri
                : NavigationPolicy.HomeUri.AbsoluteUri;
            if (!recovering && _initialNavigationRequestCount == 0 && !_startupGate.TryRequestInitialNavigation()) return;
            if (!recovering) _initialNavigationRequestCount++;
            _browserAwaitingFirstSuccessfulNavigation = true;
            StartupDiagnostics.Write($"Application-initiated {(recovering ? "recovery" : "initial")} navigation requested at {_startupElapsed.ElapsedMilliseconds} ms; initial request count={_initialNavigationRequestCount}.");
            _pendingApplicationNavigationSource = recovering ? NavigationSource.Recovery : NavigationSource.Initial;
            core.Navigate(destination);
            ErrorPanel.Visibility = Visibility.Collapsed;
            StartupDiagnostics.Write($"WebView2 initialization completed at {_startupElapsed.ElapsedMilliseconds} ms; control count={_webViewCreationCount}, controller count={_controllerInitializationCount}.");
            _recoveryRequested = false;
            if (!recovering) _recoveryAttempts = 0;
        }
        catch (Exception ex)
        {
            if (_closed || _disposed || !ReferenceEquals(_webView, webView)) return;
            SetState(BrowserInitializationState.Failed);
            var message = $"{ex.Message}\n\nCheck that Microsoft Edge WebView2 Runtime is installed, then retry.";
            if (_startupPresentation.TryMarkInitializationFailed()) ShowStartupFailure(message);
            else ShowError(message);
            StartupDiagnostics.WriteException("Browser initialization failed", ex);
        }
    }

    private void Core_NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (!IsCurrentBrowserSender(sender))
        {
            e.Cancel = true;
            return;
        }
        _navigationStartedCount++;
        if (e.IsRedirected) _navigationRedirectCount++;
        if (!_startupNavigationCompleted && _navigationStartedCount == 1)
            StartupDiagnostics.Write($"Browser navigation started at {_startupElapsed.ElapsedMilliseconds} ms; redirected={e.IsRedirected}.");
        var source = e.IsRedirected
            ? NavigationSource.Redirect
            : e.IsUserInitiated
                ? NavigationSource.UserInitiated
                : _pendingApplicationNavigationSource ?? NavigationSource.Initial;
        if (!e.IsRedirected && !e.IsUserInitiated) _pendingApplicationNavigationSource = null;
        var decision = NavigationPolicy.Evaluate(e.Uri, source, e.IsUserInitiated);
        StartupDiagnostics.WriteNavigation(decision);
        if (decision.Disposition == NavigationDisposition.RequireExternalConfirmation
            && Uri.TryCreate(e.Uri, UriKind.Absolute, out var externalUri))
        {
            e.Cancel = true;
            ConfirmAndOpenExternal(externalUri, decision.NormalizedOrigin);
            return;
        }

        if (decision.Disposition != NavigationDisposition.AllowEmbedded)
        {
            e.Cancel = true;
            ShowError("This destination is outside ChatOverlay’s approved browser origins. Use the link again to open an eligible website in your default browser.");
            return;
        }
    }

    private void ConfirmAndOpenExternal(Uri uri, string origin)
    {
        var answer = MessageBox.Show(
            this,
            $"Open this website in your default browser?\n\n{origin}",
            "Open external website",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is InvalidOperationException
            or ArgumentException
            or System.ComponentModel.Win32Exception
            or System.Security.SecurityException
            or UriFormatException)
        {
            StartupDiagnostics.Write($"External browser launch failed: {ex.GetType().Name}.");
            MessageBox.Show(this, "Windows could not open the link in your default browser.", "Unable to open website", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Core_PermissionRequested(object? sender, CoreWebView2PermissionRequestedEventArgs e)
    {
        if (!IsCurrentBrowserSender(sender))
        {
            e.State = CoreWebView2PermissionState.Deny;
            e.Handled = true;
            return;
        }

        if (!BrowserPermissionPolicy.ShouldUseBrowserConsentPrompt(e.Uri, e.IsUserInitiated))
        {
            e.State = CoreWebView2PermissionState.Deny;
            e.Handled = true;
            StartupDiagnostics.Write($"Non-user-initiated browser permission denied: {e.PermissionKind}.");
            return;
        }

        // Leave user-initiated requests to WebView2's built-in prompt and its profile-scoped remembered choice.
        e.Handled = false;
    }

    private void Core_DownloadStarting(object? sender, CoreWebView2DownloadStartingEventArgs e)
    {
        if (!IsCurrentBrowserSender(sender))
        {
            e.Cancel = true;
            return;
        }

        // Keep WebView2's native save dialog visible; never set a destination or execute a downloaded file.
        e.Handled = false;
    }

    private void Core_NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (!IsCurrentBrowserSender(sender)) return;
        _navigationCompletedCount++;
        if (!e.IsSuccess)
        {
            _navigationFailureCount++;
            if (_startupPresentation.TryMarkNavigationFailed())
            {
                ShowStartupFailure($"The initial ChatGPT page could not be loaded ({e.WebErrorStatus}). Check your connection, then retry.");
                StartupDiagnostics.Write($"Initial top-level navigation failed at {_startupElapsed.ElapsedMilliseconds} ms.");
                return;
            }
            ErrorText.Text = $"The page could not be loaded ({e.WebErrorStatus}). Retry to reload ChatGPT.";
            ErrorPanel.Visibility = Visibility.Visible;
            RetryButton.Visibility = Visibility.Visible;
        }
        else
        {
            if (_browserAwaitingFirstSuccessfulNavigation) QueueBrowserReveal();
            else ErrorPanel.Visibility = Visibility.Collapsed;
        }

        if (!_startupNavigationCompleted)
        {
            _startupNavigationCompleted = true;
            StartupDiagnostics.Write($"Browser navigation completed at {_startupElapsed.ElapsedMilliseconds} ms; success={e.IsSuccess}, starts={_navigationStartedCount}, redirects={_navigationRedirectCount}, completions={_navigationCompletedCount}, failures={_navigationFailureCount}, size changes={_preNavigationSizeChangeCount}, location changes={_preNavigationLocationChangeCount}, visibility changes={_preNavigationVisibilityChangeCount}.");
        }
    }

    private async void Core_ProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
    {
        if (!IsCurrentBrowserSender(sender) || _recoveryRequested) return;
        StartupDiagnostics.Write($"WebView2 process failure received: {e.ProcessFailedKind}.");
        if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited)
        {
            if (_recoveryAttempts >= MaximumAutomaticRecoveries)
            {
                ShowError("The page process stopped repeatedly. Automatic recovery was stopped; retry manually.");
                return;
            }

            _recoveryAttempts++;
            ErrorText.Text = "A page process stopped. Reloading the current page…";
            ErrorPanel.Visibility = Visibility.Visible;
            if (_webView?.CoreWebView2 is { } rendererCore)
            {
                _reloadRequestCount++;
                StartupDiagnostics.Write($"Renderer recovery reload requested; count={_reloadRequestCount}.");
                rendererCore.Reload();
            }
            return;
        }

        if (_recoveryAttempts >= MaximumAutomaticRecoveries)
        {
            ShowError("The browser process stopped repeatedly. Automatic recovery was stopped; retry manually.");
            return;
        }

        _recoveryRequested = true;
        _recoveryAttempts++;
        StartupDiagnostics.Write($"Qualifying browser recovery requested at {_startupElapsed.ElapsedMilliseconds} ms; attempt={_recoveryAttempts}.");
        var address = NavigationPolicy.GetSafeRecoveryDestination(_webView?.Source?.AbsoluteUri).AbsoluteUri;
        ErrorPanel.Visibility = Visibility.Visible;
        RetryButton.Visibility = Visibility.Collapsed;
        ErrorText.Text = $"Recovering the browser ({_recoveryAttempts}/{MaximumAutomaticRecoveries})…";
        await InitializeBrowserAsync(recovering: true, restoreAddress: address);
    }

    private async void Core_NewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        if (!IsCurrentBrowserSender(sender))
        {
            e.Handled = true;
            return;
        }
        var decision = NavigationPolicy.Evaluate(e.Uri, NavigationSource.Popup, e.IsUserInitiated);
        StartupDiagnostics.WriteNavigation(decision);
        if (decision.Disposition == NavigationDisposition.RequireExternalConfirmation
            && Uri.TryCreate(e.Uri, UriKind.Absolute, out var externalUri))
        {
            e.Handled = true;
            ConfirmAndOpenExternal(externalUri, decision.NormalizedOrigin);
            return;
        }

        if (decision.Disposition != NavigationDisposition.AllowEmbedded)
        {
            e.Handled = true;
            return;
        }
        if (!e.IsUserInitiated)
        {
            e.Handled = true;
            StartupDiagnostics.Write("Non-user-initiated trusted popup blocked.");
            return;
        }
        if (_browserEnvironment is null)
        {
            e.Handled = true;
            MessageBox.Show(this, "The browser is not ready to open this sign-in window. Retry from the ChatGPT page.", "Sign-in window unavailable", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var deferral = e.GetDeferral();
        BrowserPopupWindow? popup = null;
        try
        {
            var popupWindow = new BrowserPopupWindow(this);
            popup = popupWindow;
            await popupWindow.InitializeAsync(_browserEnvironment);
            var popupCore = popupWindow.Core;
            if (_closed || _disposed || !IsCurrentBrowserSender(sender) || popupCore is null)
            {
                e.Handled = true;
                popupWindow.Dispose();
                return;
            }

            _popupWindows.Add(popupWindow);
            popupWindow.Closed += (_, _) => _popupWindows.Remove(popupWindow);
            popupWindow.Show();
            e.NewWindow = popupCore;
        }
        catch (Exception ex) when (ex is InvalidOperationException
            or ArgumentException
            or System.ComponentModel.Win32Exception
            or System.Runtime.InteropServices.COMException
            or IOException
            or UnauthorizedAccessException)
        {
            e.Handled = true;
            if (popup is not null)
            {
                _popupWindows.Remove(popup);
                if (popup.IsVisible) popup.Close();
                else popup.Dispose();
            }
            StartupDiagnostics.WriteException("Trusted browser popup initialization failed", ex);
            if (!_closed && !_disposed)
                MessageBox.Show(this, "This sign-in window could not be opened. Retry the sign-in from the ChatGPT page.", "Sign-in window unavailable", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            deferral.Complete();
        }
    }

    private void BrowserEnvironment_NewBrowserVersionAvailable(object? sender, object e)
    {
        if (_closed || _disposed) return;
        _ = Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!_closed && !_disposed) _runtimeUpdateNotifier?.Invoke();
        }));
    }
    private async void RetryButton_Click(object sender, RoutedEventArgs e) => await RetryBrowserAsync();

    private bool IsCurrentBrowserSender(object? sender) =>
        !_closed && !_disposed && _webView?.CoreWebView2 is { } core && ReferenceEquals(core, sender);

    private void ShowError(string message)
    {
        if (_state != BrowserInitializationState.Failed) SetState(BrowserInitializationState.Failed);
        ErrorText.Text = message;
        ErrorPanel.Visibility = Visibility.Visible;
        RetryButton.Visibility = Visibility.Visible;
    }

    private void WriteStartupSummary(string reason) =>
        StartupDiagnostics.Write($"Startup summary ({reason}) at {_startupElapsed.ElapsedMilliseconds} ms; Loaded={_startupGate.LoadedNotifications}, controls={_webViewCreationCount}, controllers={_controllerInitializationCount}, app navigations={_initialNavigationRequestCount}, navigation starts={_navigationStartedCount}, redirects={_navigationRedirectCount}, completions={_navigationCompletedCount}, failures={_navigationFailureCount}, reloads={_reloadRequestCount}, recoveries={_recoveryAttempts}, size changes={_preNavigationSizeChangeCount}, location changes={_preNavigationLocationChangeCount}, visibility changes={_preNavigationVisibilityChangeCount}.");

    public void Dispose()
    {
        if (!Dispatcher.CheckAccess())
        {
            if (!Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
                Dispatcher.Invoke(Dispose);
            return;
        }

        if (_disposed) return;
        if (!_shutdownStarted) BeginShutdown();
        _disposed = true;
        _closed = true;
        _startupPresentation.BeginShutdown();
        _startupTimeout.Stop();
        _startupTimeout.Tick -= StartupTimeout_Tick;
        if (_browserEnvironment is not null)
            _browserEnvironment.NewBrowserVersionAvailable -= BrowserEnvironment_NewBrowserVersionAvailable;
        StopLoadingAnimation();
        if (_layoutWaitSubscribed) BrowserHost.LayoutUpdated -= BrowserHost_LayoutUpdated;
        WriteStartupSummary("window closed");
        SetState(BrowserInitializationState.Closing);
        DisposeBrowser();
        SetState(BrowserInitializationState.Closed);
        _presentation.CompleteShutdown();
        StartupDiagnostics.Write("Main window cleanup completed.");
        GC.SuppressFinalize(this);
    }

    private void DisposeBrowser()
    {
        var webView = _webView;
        _webView = null;
        BrowserHost.Content = null;
        if (webView is not null && webView.CoreWebView2 is { } core)
        {
            core.NavigationStarting -= Core_NavigationStarting;
            core.NavigationCompleted -= Core_NavigationCompleted;
            core.ProcessFailed -= Core_ProcessFailed;
            core.NewWindowRequested -= Core_NewWindowRequested;
            core.PermissionRequested -= Core_PermissionRequested;
            core.DownloadStarting -= Core_DownloadStarting;
            StartupDiagnostics.Write("Browser event subscriptions removed.");
        }
        webView?.Dispose();
        if (webView is not null) StartupDiagnostics.Write("WebView2 disposed.");
    }

    private void SetState(BrowserInitializationState next)
    {
        if (!BrowserLifecycleTransitions.IsValid(_state, next))
        {
            throw new InvalidOperationException($"Invalid browser lifecycle transition: {_state} -> {next}.");
        }

        _state = next;
    }

    private void ApplyNativeWindowAppearance()
    {
        const int windowCornerPreference = 33;
        const int systemBackdropType = 38;
        var roundedCorners = 2;
        var micaMainWindow = 2;
        var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        var cornersResult = DwmSetWindowAttribute(handle, windowCornerPreference, ref roundedCorners, sizeof(int));
        var backdropResult = DwmSetWindowAttribute(handle, systemBackdropType, ref micaMainWindow, sizeof(int));
        if (cornersResult != 0 || backdropResult != 0)
            StartupDiagnostics.Write($"Native appearance preference unavailable; corners HRESULT=0x{cornersResult:X8}, backdrop HRESULT=0x{backdropResult:X8}. Dark fallback remains active.");
    }

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int valueSize);

    private IntPtr WindowMessageHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == RestoreWindowMessage && !_closed && !_disposed && _presentation.CanProcessCallbacks)
        {
            ExpandFromLauncher();
            handled = true;
        }

        return IntPtr.Zero;
    }
}
