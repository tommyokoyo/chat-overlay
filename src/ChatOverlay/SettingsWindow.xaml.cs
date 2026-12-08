using System.Windows;
using System.Windows.Input;
using ChatOverlay.Core;

namespace ChatOverlay;

internal sealed record ShortcutSettingsUpdateResult(
    bool Succeeded,
    bool EnabledPreference,
    bool IsRegistered,
    GlobalShortcutCombination Combination,
    string Message);

public partial class SettingsWindow : Window
{
    private readonly Action<bool> _setAlwaysOnTop;
    private readonly Action<bool> _setHideConversation;
    private readonly Func<bool, CaptureProtectionStatus> _setCaptureProtection;
    private readonly Func<bool, ShortcutSettingsUpdateResult> _setShortcutEnabled;
    private readonly Func<GlobalShortcutCombination, ShortcutSettingsUpdateResult> _setShortcut;
    private bool _initializing;
    private bool _recording;

    internal SettingsWindow(
        PresentationSettings settings,
        bool shortcutRegistered,
        string shortcutStatus,
        Action<bool> setAlwaysOnTop,
        bool hideConversationEnabled,
        Action<bool> setHideConversation,
        bool captureProtectionEnabled,
        CaptureProtectionStatus captureProtectionStatus,
        Func<bool, CaptureProtectionStatus> setCaptureProtection,
        Func<bool, ShortcutSettingsUpdateResult> setShortcutEnabled,
        Func<GlobalShortcutCombination, ShortcutSettingsUpdateResult> setShortcut)
    {
        _setAlwaysOnTop = setAlwaysOnTop;
        _setHideConversation = setHideConversation;
        _setCaptureProtection = setCaptureProtection;
        _setShortcutEnabled = setShortcutEnabled;
        _setShortcut = setShortcut;
        _lastCombination = settings.ShortcutCombination;
        InitializeComponent();
        _initializing = true;
        AlwaysOnTopCheckBox.IsChecked = settings.AlwaysOnTop;
        HideConversationCheckBox.IsChecked = hideConversationEnabled;
        CaptureProtectionCheckBox.IsChecked = captureProtectionEnabled;
        ShortcutEnabledCheckBox.IsChecked = settings.GlobalShortcutEnabled;
        _initializing = false;
        ShortcutTextBox.Text = FormatCombination(settings.ShortcutCombination);
        ShortcutStatusText.Text = shortcutStatus;
        UpdateCaptureProtectionStatus(captureProtectionStatus);
        if (settings.GlobalShortcutEnabled && !shortcutRegistered)
            ShortcutStatusText.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(244, 161, 161));
    }

    private void AlwaysOnTopCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_initializing) _setAlwaysOnTop(AlwaysOnTopCheckBox.IsChecked == true);
    }

    private void HideConversationCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_initializing) _setHideConversation(HideConversationCheckBox.IsChecked == true);
    }

    private void CaptureProtectionCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        var status = _setCaptureProtection(CaptureProtectionCheckBox.IsChecked == true);
        UpdateCaptureProtectionStatus(status);
    }

    internal void UpdateCaptureProtection(bool enabled, CaptureProtectionStatus status)
    {
        _initializing = true;
        CaptureProtectionCheckBox.IsChecked = enabled;
        _initializing = false;
        UpdateCaptureProtectionStatus(status);
    }

    private void UpdateCaptureProtectionStatus(CaptureProtectionStatus status)
    {
        CaptureProtectionStatusText.Text = status.Description;
        var color = status.HasError
            ? System.Windows.Media.Color.FromRgb(244, 161, 161)
            : status.IsApplied
                ? System.Windows.Media.Color.FromRgb(124, 207, 167)
                : System.Windows.Media.Color.FromRgb(174, 184, 203);
        CaptureProtectionStatusText.Foreground = new System.Windows.Media.SolidColorBrush(color);
    }

    internal void UpdateHideConversation(bool enabled)
    {
        _initializing = true;
        HideConversationCheckBox.IsChecked = enabled;
        _initializing = false;
    }

    private void ShortcutEnabledCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (_initializing) return;
        ApplyUpdate(_setShortcutEnabled(ShortcutEnabledCheckBox.IsChecked == true));
    }

    private void RecordShortcutButton_Click(object sender, RoutedEventArgs e)
    {
        _recording = true;
        ShortcutTextBox.Text = "Press modifier(s) and a key…";
        ShortcutStatusText.Text = "Recording. Press Escape to cancel.";
        ShortcutStatusText.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(174, 184, 203));
        ShortcutTextBox.Focus();
        ShortcutTextBox.SelectAll();
    }

    private void ShortcutTextBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (!_recording) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape)
        {
            _recording = false;
            ShortcutTextBox.Text = FormatCombination(CurrentCombination);
            ShortcutStatusText.Text = "Shortcut recording canceled.";
            e.Handled = true;
            return;
        }

        if (key is Key.LeftAlt or Key.RightAlt or Key.LeftCtrl or Key.RightCtrl
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            ShortcutStatusText.Text = "Keep the modifier pressed, then press a non-modifier key.";
            e.Handled = true;
            return;
        }

        var combination = new GlobalShortcutCombination(
            ConvertModifiers(e.KeyboardDevice.Modifiers),
            KeyInterop.VirtualKeyFromKey(key));
        var error = GlobalShortcutPolicy.GetValidationError(combination);
        if (error is not null)
        {
            ShortcutStatusText.Text = error;
            ShortcutStatusText.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(244, 161, 161));
            e.Handled = true;
            return;
        }

        _recording = false;
        ApplyUpdate(_setShortcut(combination));
        e.Handled = true;
    }

    private void ShortcutTextBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (!_recording) return;
        _recording = false;
        ShortcutTextBox.Text = FormatCombination(CurrentCombination);
        ShortcutStatusText.Text = "Shortcut recording canceled because the input lost focus.";
    }

    private void RestoreDefaultButton_Click(object sender, RoutedEventArgs e) =>
        ApplyUpdate(_setShortcut(GlobalShortcutPolicy.Default));

    private void DoneButton_Click(object sender, RoutedEventArgs e) => Close();

    internal void UpdateAlwaysOnTop(bool enabled)
    {
        _initializing = true;
        AlwaysOnTopCheckBox.IsChecked = enabled;
        _initializing = false;
    }

    private GlobalShortcutCombination CurrentCombination => _lastCombination;

    private GlobalShortcutCombination _lastCombination;

    private void ApplyUpdate(ShortcutSettingsUpdateResult result)
    {
        _lastCombination = result.Combination;
        ShortcutEnabledCheckBox.IsChecked = result.EnabledPreference;
        ShortcutTextBox.Text = FormatCombination(result.Combination);
        ShortcutStatusText.Text = result.Message;
        ShortcutStatusText.Foreground = new System.Windows.Media.SolidColorBrush(result.Succeeded
            ? System.Windows.Media.Color.FromRgb(124, 207, 167)
            : System.Windows.Media.Color.FromRgb(244, 161, 161));
    }

    private static GlobalShortcutModifiers ConvertModifiers(ModifierKeys modifiers)
    {
        var result = GlobalShortcutModifiers.None;
        if ((modifiers & ModifierKeys.Alt) != 0) result |= GlobalShortcutModifiers.Alt;
        if ((modifiers & ModifierKeys.Control) != 0) result |= GlobalShortcutModifiers.Control;
        if ((modifiers & ModifierKeys.Shift) != 0) result |= GlobalShortcutModifiers.Shift;
        if ((modifiers & ModifierKeys.Windows) != 0) result |= GlobalShortcutModifiers.Windows;
        return result;
    }

    private static string FormatCombination(GlobalShortcutCombination combination)
    {
        var parts = new List<string>();
        if ((combination.Modifiers & GlobalShortcutModifiers.Control) != 0) parts.Add("Ctrl");
        if ((combination.Modifiers & GlobalShortcutModifiers.Alt) != 0) parts.Add("Alt");
        if ((combination.Modifiers & GlobalShortcutModifiers.Shift) != 0) parts.Add("Shift");
        var key = KeyInterop.KeyFromVirtualKey(combination.VirtualKey);
        parts.Add(key == Key.Space ? "Space" : key.ToString());
        return string.Join("+", parts);
    }
}
