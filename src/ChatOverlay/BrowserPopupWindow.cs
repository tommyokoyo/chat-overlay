using System.Diagnostics;
using System.Windows;
using ChatOverlay.Core;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using MessageBox = System.Windows.MessageBox;

namespace ChatOverlay;

/// <summary>A short-lived user-requested popup using the opener's environment and profile.</summary>
internal sealed class BrowserPopupWindow : Window, IDisposable
{
    private readonly WebView2 _webView = new() { DefaultBackgroundColor = System.Drawing.Color.FromArgb(255, 23, 27, 39) };
    private bool _disposed;

    public BrowserPopupWindow(Window owner)
    {
        Owner = owner;
        Title = "ChatOverlay sign-in";
        Width = 520;
        Height = 680;
        MinWidth = 360;
        MinHeight = 420;
        Content = _webView;
        Closed += (_, _) => Dispose();
    }

    public CoreWebView2? Core => _webView.CoreWebView2;

    public async Task InitializeAsync(CoreWebView2Environment environment)
    {
        await _webView.EnsureCoreWebView2Async(environment);
        if (_disposed) return;
        var core = _webView.CoreWebView2;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsWebMessageEnabled = false;
        core.NavigationStarting += NavigationStarting;
        core.NewWindowRequested += NewWindowRequested;
        core.PermissionRequested += PermissionRequested;
        core.DownloadStarting += DownloadStarting;
    }

    private void NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        var decision = NavigationPolicy.Evaluate(e.Uri, e.IsRedirected ? NavigationSource.Redirect : e.IsUserInitiated ? NavigationSource.UserInitiated : NavigationSource.Initial, e.IsUserInitiated);
        StartupDiagnostics.WriteNavigation(decision);
        if (decision.Disposition == NavigationDisposition.AllowEmbedded) return;
        e.Cancel = true;
        if (decision.Disposition != NavigationDisposition.RequireExternalConfirmation
            || !Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri)) return;
        var answer = MessageBox.Show(this, $"Open this website in your default browser?\n\n{decision.NormalizedOrigin}", "Open external website", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;
        try { Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is InvalidOperationException
            or ArgumentException
            or System.ComponentModel.Win32Exception
            or System.Security.SecurityException
            or UriFormatException)
        {
            StartupDiagnostics.Write($"Popup external browser launch failed: {ex.GetType().Name}.");
        }
    }

    private static void NewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e) => e.Handled = true;

    private static void PermissionRequested(object? sender, CoreWebView2PermissionRequestedEventArgs e)
    {
        if (BrowserPermissionPolicy.ShouldUseBrowserConsentPrompt(e.Uri, e.IsUserInitiated)) return;
        e.State = CoreWebView2PermissionState.Deny;
        e.Handled = true;
    }

    private static void DownloadStarting(object? sender, CoreWebView2DownloadStartingEventArgs e) => e.Handled = false;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_webView.CoreWebView2 is { } core)
        {
            core.NavigationStarting -= NavigationStarting;
            core.NewWindowRequested -= NewWindowRequested;
            core.PermissionRequested -= PermissionRequested;
            core.DownloadStarting -= DownloadStarting;
        }
        Content = null;
        _webView.Dispose();
        GC.SuppressFinalize(this);
    }
}
