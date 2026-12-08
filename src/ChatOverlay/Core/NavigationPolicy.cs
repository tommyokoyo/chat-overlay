namespace ChatOverlay.Core;

public enum NavigationSource
{
    Initial,
    UserInitiated,
    Redirect,
    Popup,
    Recovery
}

public enum NavigationDisposition
{
    AllowEmbedded,
    RequireExternalConfirmation,
    Block
}

public readonly record struct NavigationDecision(
    NavigationDisposition Disposition,
    string NormalizedOrigin,
    string Reason);

public static class NavigationPolicy
{
    public static Uri HomeUri { get; } = new("https://chatgpt.com/");

    private static readonly HashSet<(string Host, int Port)> EmbeddedOrigins =
    [
        ("chatgpt.com", 443),
        ("auth.openai.com", 443)
    ];

    private static readonly string[] SensitivePathSegments =
    ["assertion", "auth", "bearer", "callback", "code", "credential", "jwt", "key", "login", "oauth", "password", "saml", "secret", "session", "signature", "sso", "state", "token"];

    public static NavigationDecision Evaluate(string? value, NavigationSource source, bool isUserInitiated = false)
    {
        if (string.IsNullOrWhiteSpace(value)
            || value.Length != value.Trim().Length
            || value.Any(char.IsControl)
            || !Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || !uri.IsAbsoluteUri
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || string.IsNullOrWhiteSpace(uri.IdnHost))
        {
            return new(NavigationDisposition.Block, string.Empty, "malformed-or-non-https");
        }

        var host = uri.IdnHost.TrimEnd('.').ToLowerInvariant();
        var port = uri.IsDefaultPort ? 443 : uri.Port;
        var origin = $"https://{host}{(port == 443 ? string.Empty : $":{port}")}";

        if (EmbeddedOrigins.Contains((host, port)))
            return new(NavigationDisposition.AllowEmbedded, origin, "trusted-origin");

        if (source is NavigationSource.Redirect or NavigationSource.Initial or NavigationSource.Recovery
            || !isUserInitiated
            || uri.Query.Length > 0
            || uri.Fragment.Length > 0
            || ContainsSensitivePathSegment(uri.AbsolutePath))
        {
            return new(NavigationDisposition.Block, origin, "untrusted-navigation");
        }

        return new(NavigationDisposition.RequireExternalConfirmation, origin, "untrusted-user-navigation");
    }

    public static bool IsAllowed(Uri? uri) => uri is not null
        && Evaluate(uri.AbsoluteUri, NavigationSource.Initial).Disposition == NavigationDisposition.AllowEmbedded;

    public static Uri GetSafeRecoveryDestination(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || Evaluate(value, NavigationSource.Recovery).Disposition != NavigationDisposition.AllowEmbedded
            || !string.Equals(uri.Host.TrimEnd('.'), "chatgpt.com", StringComparison.OrdinalIgnoreCase)
            || uri.Query.Length != 0
            || uri.Fragment.Length != 0
            || !uri.AbsolutePath.StartsWith("/c/", StringComparison.Ordinal))
        {
            return HomeUri;
        }

        return uri;
    }

    public static Uri? ParseAllowed(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && IsAllowed(uri) ? uri : null;

    private static bool ContainsSensitivePathSegment(string path) => path
        .Split('/', StringSplitOptions.RemoveEmptyEntries)
        .Any(segment => SensitivePathSegments.Any(sensitive =>
            Uri.UnescapeDataString(segment).Contains(sensitive, StringComparison.OrdinalIgnoreCase)));
}
