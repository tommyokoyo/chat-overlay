using System.IO;

namespace ChatOverlay.Core;

internal static class StartupDiagnostics
{
    private const long MaximumLogBytes = 256 * 1024;
    private const int MaximumStackTraceCharacters = 8 * 1024;
    private static readonly bool NavigationDiagnosticsEnabled =
        string.Equals(Environment.GetEnvironmentVariable("CHATOVERLAY_NAV_DIAGNOSTICS"), "1", StringComparison.Ordinal);

    public static bool IsNavigationDiagnosticsEnabled => NavigationDiagnosticsEnabled;

    public static string? LogPath => ResolveLogPath(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    internal static string? ResolveLogPath(string? localApplicationData) => string.IsNullOrWhiteSpace(localApplicationData)
        || !Path.IsPathFullyQualified(localApplicationData)
            ? null
            : Path.GetFullPath(Path.Combine(localApplicationData, "ChatOverlay", "Logs", "startup.log"));

    public static void Write(string milestone)
    {
        try
        {
            var path = LogPath;
            if (path is null) return;
            var directory = Path.GetDirectoryName(path);
            if (string.IsNullOrWhiteSpace(directory)) return;
            Directory.CreateDirectory(directory);
            var info = new FileInfo(path);
            if (info.Exists && info.Length > MaximumLogBytes)
            {
                File.Delete(path);
            }

            File.AppendAllText(path, $"{DateTimeOffset.UtcNow:O} {milestone}{Environment.NewLine}");
        }
        catch
        {
            // Diagnostics must never prevent application startup or shutdown.
        }
    }

    public static void WriteException(string context, Exception exception)
    {
        var stackTrace = exception.StackTrace;
        var sanitizedStackTrace = string.IsNullOrWhiteSpace(stackTrace) ? "<no stack trace>" : stackTrace;
        if (sanitizedStackTrace.Length > MaximumStackTraceCharacters)
            sanitizedStackTrace = sanitizedStackTrace[..MaximumStackTraceCharacters] + " [truncated]";
        Write($"{context}: {exception.GetType().FullName}; HRESULT=0x{exception.HResult:X8}.{Environment.NewLine}{sanitizedStackTrace}");
    }

    public static void WriteNavigation(NavigationDecision decision)
    {
        if (NavigationDiagnosticsEnabled)
            Write($"Navigation policy: {decision.Disposition}; origin={decision.NormalizedOrigin}; reason={decision.Reason}.");
    }
}
