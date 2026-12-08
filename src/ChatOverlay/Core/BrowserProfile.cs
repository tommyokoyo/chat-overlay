using System.IO;

namespace ChatOverlay.Core;

public static class BrowserProfile
{
    public static string GetUserDataDirectory(string? localApplicationData = null)
    {
        var root = localApplicationData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root))
        {
            throw new InvalidOperationException("A fully qualified local application data directory is required.");
        }

        return Path.GetFullPath(Path.Combine(root, "ChatOverlay", "WebView2"));
    }
}
