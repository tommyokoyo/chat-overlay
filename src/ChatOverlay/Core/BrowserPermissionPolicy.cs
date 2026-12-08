namespace ChatOverlay.Core;

public static class BrowserPermissionPolicy
{
    /// <summary>Only user-initiated requests from a verified embedded origin reach WebView2's consent prompt.</summary>
    public static bool ShouldUseBrowserConsentPrompt(string? requestOrigin, bool isUserInitiated) =>
        isUserInitiated
        && NavigationPolicy.Evaluate(requestOrigin, NavigationSource.Initial).Disposition == NavigationDisposition.AllowEmbedded;
}

public static class HideConversationPolicy
{
    public static bool Toggle(bool current) => !current;
}
