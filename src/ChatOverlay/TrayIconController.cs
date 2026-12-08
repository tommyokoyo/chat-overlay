using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace ChatOverlay;

internal sealed class TrayIconController : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Forms.ContextMenuStrip _menu;
    private readonly Forms.ToolStripMenuItem _openItem;
    private readonly Forms.ToolStripMenuItem _collapseItem;
    private readonly Forms.ToolStripMenuItem _alwaysOnTopItem;
    private readonly Forms.ToolStripMenuItem _hideConversationItem;
    private readonly Action _open;
    private readonly Action _collapse;
    private readonly Action<bool> _setAlwaysOnTop;
    private readonly Action _openSettings;
    private readonly Action _exit;
    private readonly Func<PresentationState> _getPresentationState;
    private readonly Func<bool> _isAlwaysOnTop;
    private readonly Func<bool> _isHideConversationEnabled;
    private readonly Action<bool> _setHideConversation;
    private bool _runtimeUpdateNoticeShown;
    private readonly Drawing.Icon _icon;
    private bool _synchronizingMenu;
    private bool _disposed;

    public TrayIconController(
        Func<PresentationState> getPresentationState,
        Func<bool> isAlwaysOnTop,
        Func<bool> isHideConversationEnabled,
        Action<bool> setHideConversation,
        Action open,
        Action collapse,
        Action<bool> setAlwaysOnTop,
        Action openSettings,
        Action exit)
    {
        _getPresentationState = getPresentationState;
        _isAlwaysOnTop = isAlwaysOnTop;
        _isHideConversationEnabled = isHideConversationEnabled;
        _setHideConversation = setHideConversation;
        _open = open;
        _collapse = collapse;
        _setAlwaysOnTop = setAlwaysOnTop;
        _openSettings = openSettings;
        _exit = exit;
        _icon = CreateApplicationIcon();
        _menu = new Forms.ContextMenuStrip();
        _openItem = new Forms.ToolStripMenuItem("Open ChatOverlay", null, OpenItem_Click);
        _collapseItem = new Forms.ToolStripMenuItem("Collapse", null, CollapseItem_Click);
        _alwaysOnTopItem = new Forms.ToolStripMenuItem("Always on top") { CheckOnClick = true };
        _alwaysOnTopItem.CheckedChanged += AlwaysOnTopItem_CheckedChanged;
        _hideConversationItem = new Forms.ToolStripMenuItem("Hide Conversation") { CheckOnClick = true };
        _hideConversationItem.CheckedChanged += HideConversationItem_CheckedChanged;
        _menu.Items.Add(_openItem);
        _menu.Items.Add(_collapseItem);
        _menu.Items.Add(_alwaysOnTopItem);
        _menu.Items.Add(_hideConversationItem);
        _menu.Items.Add(new Forms.ToolStripSeparator());
        _menu.Items.Add(new Forms.ToolStripMenuItem("Settings", null, SettingsItem_Click));
        _menu.Items.Add(new Forms.ToolStripMenuItem("Exit ChatOverlay", null, ExitItem_Click));
        _menu.Opening += Menu_Opening;
        _notifyIcon = new Forms.NotifyIcon
        {
            Text = "ChatOverlay",
            Icon = _icon,
            ContextMenuStrip = _menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += NotifyIcon_DoubleClick;
    }

    public void ShowShortcutUnavailable(string message)
    {
        if (_disposed) return;
        _notifyIcon.ShowBalloonTip(5000, "ChatOverlay shortcut unavailable", message, Forms.ToolTipIcon.Warning);
    }

    public void ShowRuntimeUpdateAvailable()
    {
        if (_disposed || _runtimeUpdateNoticeShown) return;
        _runtimeUpdateNoticeShown = true;
        _notifyIcon.ShowBalloonTip(7000, "ChatOverlay browser update available", "Close ChatOverlay when convenient to use the updated WebView2 Runtime. The current session will not be interrupted.", Forms.ToolTipIcon.Info);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _notifyIcon.DoubleClick -= NotifyIcon_DoubleClick;
        _menu.Opening -= Menu_Opening;
        _alwaysOnTopItem.CheckedChanged -= AlwaysOnTopItem_CheckedChanged;
        _hideConversationItem.CheckedChanged -= HideConversationItem_CheckedChanged;
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip = null;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _icon.Dispose();
        GC.SuppressFinalize(this);
    }

    private void Menu_Opening(object? sender, CancelEventArgs e)
    {
        _synchronizingMenu = true;
        try
        {
            var state = TrayMenuPolicy.GetState(_getPresentationState(), _isAlwaysOnTop());
            _openItem.Enabled = state.OpenEnabled;
            _collapseItem.Enabled = state.CollapseEnabled;
            _alwaysOnTopItem.Checked = state.AlwaysOnTopChecked;
            _hideConversationItem.Checked = _isHideConversationEnabled();
        }
        finally
        {
            _synchronizingMenu = false;
        }
    }

    private void HideConversationItem_CheckedChanged(object? sender, EventArgs e)
    {
        if (!_synchronizingMenu && !_disposed)
            _setHideConversation(_hideConversationItem.Checked);
    }

    private void AlwaysOnTopItem_CheckedChanged(object? sender, EventArgs e)
    {
        if (!_synchronizingMenu && !_disposed)
            _setAlwaysOnTop(_alwaysOnTopItem.Checked);
    }

    private void OpenItem_Click(object? sender, EventArgs e) => _open();

    private void CollapseItem_Click(object? sender, EventArgs e) => _collapse();

    private void SettingsItem_Click(object? sender, EventArgs e) => _openSettings();

    private void ExitItem_Click(object? sender, EventArgs e) => _exit();

    private void NotifyIcon_DoubleClick(object? sender, EventArgs e) => _open();

    private static Drawing.Icon CreateApplicationIcon()
    {
        using var bitmap = new Drawing.Bitmap(32, 32);
        using (var graphics = Drawing.Graphics.FromImage(bitmap))
        using (var background = new Drawing.SolidBrush(Drawing.Color.FromArgb(65, 78, 232)))
        using (var foreground = new Drawing.Pen(Drawing.Color.White, 2.2f))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.FillEllipse(background, 1, 1, 30, 30);
            graphics.DrawLines(foreground,
            [
                new Drawing.Point(8, 9), new Drawing.Point(24, 9), new Drawing.Point(24, 21),
                new Drawing.Point(14, 21), new Drawing.Point(9, 26), new Drawing.Point(9, 21),
                new Drawing.Point(8, 21), new Drawing.Point(8, 9)
            ]);
            graphics.DrawLine(foreground, 11, 13, 21, 13);
            graphics.DrawLine(foreground, 11, 17, 18, 17);
        }

        var iconHandle = bitmap.GetHicon();
        try
        {
            using var borrowedIcon = Drawing.Icon.FromHandle(iconHandle);
            return (Drawing.Icon)borrowedIcon.Clone();
        }
        finally
        {
            _ = DestroyIcon(iconHandle);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr iconHandle);
}
