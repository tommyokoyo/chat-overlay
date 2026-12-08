namespace ChatOverlay.Core;

public readonly record struct WorkArea(double Left, double Top, double Right, double Bottom);

public static class LauncherPlacement
{
    public static (double Left, double Top) BottomRight(WorkArea area, double launcherWidth, double launcherHeight, double margin = 16)
    {
        var left = Math.Max(area.Left, area.Right - launcherWidth - margin);
        var top = Math.Max(area.Top, area.Bottom - launcherHeight - margin);
        return (left, top);
    }

    public static (double Left, double Top) Clamp(WorkArea area, double left, double top, double width, double height)
    {
        var maxLeft = Math.Max(area.Left, area.Right - width);
        var maxTop = Math.Max(area.Top, area.Bottom - height);
        return (Math.Clamp(left, area.Left, maxLeft), Math.Clamp(top, area.Top, maxTop));
    }

    public static (double Left, double Top) ResolveSessionPosition(
        (double Left, double Top)? sessionPosition,
        (double Left, double Top) defaultPosition) => sessionPosition ?? defaultPosition;
}

public static class WindowPlacement
{
    public static (double Left, double Top) TopRight(WorkArea area, double windowWidth, double margin = 24) =>
        (area.Right - windowWidth - margin, area.Top + margin);
}
