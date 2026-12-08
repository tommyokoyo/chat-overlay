using ChatOverlay.Core;

namespace ChatOverlay.Tests;

public sealed class NavigationPolicyTests
{
    [Theory]
    [InlineData("https://chatgpt.com/")]
    [InlineData("https://auth.openai.com/")]
    [InlineData("https://CHATGPT.COM:443/")]
    public void AllowsOnlyVerifiedEmbeddedOrigins(string value)
    {
        Assert.Equal(NavigationDisposition.AllowEmbedded, NavigationPolicy.Evaluate(value, NavigationSource.Initial).Disposition);
    }

    [Theory]
    [InlineData("http://chatgpt.com/")]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///C:/Windows/win.ini")]
    [InlineData("data:text/html,hello")]
    [InlineData("mailto:test@example.com")]
    [InlineData("https://chatgpt.com.evil.example/")]
    [InlineData("https://chatgpt.com:444/")]
    [InlineData("https://user@chatgpt.com/")]
    public void RejectsMalformedOrUntrustedNavigation(string value)
    {
        Assert.Equal(NavigationDisposition.Block, NavigationPolicy.Evaluate(value, NavigationSource.Initial).Disposition);
    }

    [Fact]
    public void HomeAddressIsThePublicChatGptWebsite()
    {
        Assert.Equal("https://chatgpt.com/", NavigationPolicy.HomeUri.AbsoluteUri);
    }

    [Theory]
    [InlineData("https://chatgpt.com/c/conversation-123", "https://chatgpt.com/c/conversation-123")]
    [InlineData("https://auth.openai.com/authorize?code=secret", "https://chatgpt.com/")]
    [InlineData("https://chatgpt.com/c/conversation-123?token=secret", "https://chatgpt.com/")]
    [InlineData("https://chatgpt.com/c/conversation-123#secret", "https://chatgpt.com/")]
    [InlineData("javascript:alert(1)", "https://chatgpt.com/")]
    public void RecoveryOnlyRestoresSafeConversationPaths(string value, string expected)
    {
        Assert.Equal(expected, NavigationPolicy.GetSafeRecoveryDestination(value).AbsoluteUri);
    }

    [Theory]
    [InlineData("https://example.org/page", true, NavigationDisposition.RequireExternalConfirmation)]
    [InlineData("https://example.org/page", false, NavigationDisposition.Block)]
    [InlineData("https://example.org/?code=secret", true, NavigationDisposition.Block)]
    [InlineData("https://example.org/oauth/callback", true, NavigationDisposition.Block)]
    [InlineData("https://example.org/access_token/secret-value", true, NavigationDisposition.Block)]
    [InlineData("https://auth.openai.com/login", false, NavigationDisposition.AllowEmbedded)]
    public void ClassifiesExternalAndSensitiveDestinations(string uri, bool userInitiated, NavigationDisposition expected)
    {
        Assert.Equal(expected, NavigationPolicy.Evaluate(uri, NavigationSource.UserInitiated, userInitiated).Disposition);
    }

    [Theory]
    [InlineData(NavigationSource.Initial)]
    [InlineData(NavigationSource.Redirect)]
    [InlineData(NavigationSource.Recovery)]
    public void NeverPromotesAutomaticExternalNavigationToConfirmation(NavigationSource source)
    {
        Assert.Equal(NavigationDisposition.Block, NavigationPolicy.Evaluate("https://example.org/page", source, true).Disposition);
    }

    [Fact]
    public void UserInitiatedPopupCanAskForExternalConfirmation()
    {
        Assert.Equal(NavigationDisposition.RequireExternalConfirmation,
            NavigationPolicy.Evaluate("https://example.org/page", NavigationSource.Popup, true).Disposition);
    }

    [Fact]
    public void NormalizesEquivalentTrailingDotHostname()
    {
        var decision = NavigationPolicy.Evaluate("https://chatgpt.com./", NavigationSource.Initial);
        Assert.Equal(NavigationDisposition.AllowEmbedded, decision.Disposition);
        Assert.Equal("https://chatgpt.com", decision.NormalizedOrigin);
    }
}

public sealed class BrowserPermissionPolicyTests
{
    [Fact]
    public void OnlyUserInitiatedRequestsFromVerifiedOriginsReachWebViewConsentPrompt()
    {
        Assert.True(BrowserPermissionPolicy.ShouldUseBrowserConsentPrompt("https://chatgpt.com/", isUserInitiated: true));
        Assert.True(BrowserPermissionPolicy.ShouldUseBrowserConsentPrompt("https://auth.openai.com/", isUserInitiated: true));
        Assert.False(BrowserPermissionPolicy.ShouldUseBrowserConsentPrompt("https://chatgpt.com/", isUserInitiated: false));
        Assert.False(BrowserPermissionPolicy.ShouldUseBrowserConsentPrompt("https://untrusted.example/", isUserInitiated: true));
        Assert.False(BrowserPermissionPolicy.ShouldUseBrowserConsentPrompt("not a URI", isUserInitiated: true));
    }
}

public sealed class HideConversationPolicyTests
{
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void TogglesSessionHideConversationState(bool current, bool expected) =>
        Assert.Equal(expected, HideConversationPolicy.Toggle(current));
}

public sealed class LoadingAnimationLifecycleTests
{
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public void AnimatesOnlyWhileVisibleAndNotHidden(bool windowVisible, bool hideConversationEnabled, bool expected)
    {
        var lifecycle = new StartupPresentationLifecycle();

        Assert.Equal(expected, lifecycle.ShouldAnimateLoading(windowVisible, hideConversationEnabled));
    }

    [Fact]
    public void DoesNotAnimateAfterBrowserIsReady()
    {
        var lifecycle = new StartupPresentationLifecycle();
        Assert.True(lifecycle.TryMarkReady());

        Assert.False(lifecycle.ShouldAnimateLoading(windowVisible: true, hideConversationEnabled: false));
    }
}

public sealed class SingleInstanceActivationPolicyTests
{
    [Fact]
    public void RequiresMatchingExecutableAndLogonSession()
    {
        Assert.True(SingleInstanceActivationPolicy.IsSameApplicationInstance("C:\\ChatOverlay.exe", "c:\\chatoverlay.exe", 1, 1));
        Assert.False(SingleInstanceActivationPolicy.IsSameApplicationInstance("C:\\ChatOverlay.exe", "C:\\Other.exe", 1, 1));
        Assert.False(SingleInstanceActivationPolicy.IsSameApplicationInstance("C:\\ChatOverlay.exe", "C:\\ChatOverlay.exe", 1, 2));
        Assert.False(SingleInstanceActivationPolicy.IsSameApplicationInstance("C:\\ChatOverlay.exe", null, 1, 1));
    }
}

public sealed class StartupDiagnosticsPathTests
{
    [Fact]
    public void DoesNotFallBackToCurrentDirectoryWhenLocalAppDataIsMissing()
    {
        Assert.Null(StartupDiagnostics.ResolveLogPath(null));
        Assert.Null(StartupDiagnostics.ResolveLogPath(string.Empty));
        Assert.Null(StartupDiagnostics.ResolveLogPath("relative\\local"));
    }

    [Fact]
    public void KeepsDiagnosticsUnderLocalAppData()
    {
        var path = StartupDiagnostics.ResolveLogPath(Path.Combine("C:", "Users", "test", "AppData", "Local"));
        Assert.Equal(Path.Combine("C:", "Users", "test", "AppData", "Local", "ChatOverlay", "Logs", "startup.log"), path);
    }
}

public sealed class BrowserProfileTests
{
    [Fact]
    public void UsesApplicationOwnedDirectoryUnderLocalAppData()
    {
        var path = BrowserProfile.GetUserDataDirectory(Path.Combine("C:", "Users", "test", "AppData", "Local"));

        Assert.Equal(Path.Combine("C:", "Users", "test", "AppData", "Local", "ChatOverlay", "WebView2"), path);
    }

    [Fact]
    public void RejectsMissingLocalAppDataRoot()
    {
        Assert.Throws<InvalidOperationException>(() => BrowserProfile.GetUserDataDirectory(string.Empty));
        Assert.Throws<InvalidOperationException>(() => BrowserProfile.GetUserDataDirectory("relative\\local"));
    }
}

public sealed class SingleInstanceLeaseTests
{
    [Fact]
    public void RejectsSecondaryAcquisitionWithoutBlockingAndAllowsReacquisitionAfterRelease()
    {
        var name = $"Local\\ChatOverlay.Tests-{Guid.NewGuid():N}";
        using var primary = SingleInstanceLease.TryAcquire(name);

        Assert.NotNull(primary);
        var timer = System.Diagnostics.Stopwatch.StartNew();
        Assert.Null(SingleInstanceLease.TryAcquire(name));
        timer.Stop();
        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(1));

        primary.Dispose();
        using var replacement = SingleInstanceLease.TryAcquire(name);
        Assert.NotNull(replacement);
    }
}

public sealed class BrowserLifecycleTransitionTests
{
    [Theory]
    [InlineData(BrowserInitializationState.NotStarted, BrowserInitializationState.Initializing)]
    [InlineData(BrowserInitializationState.Initializing, BrowserInitializationState.Ready)]
    [InlineData(BrowserInitializationState.Initializing, BrowserInitializationState.Failed)]
    [InlineData(BrowserInitializationState.Ready, BrowserInitializationState.Recovering)]
    [InlineData(BrowserInitializationState.Recovering, BrowserInitializationState.Ready)]
    [InlineData(BrowserInitializationState.Failed, BrowserInitializationState.Initializing)]
    [InlineData(BrowserInitializationState.Ready, BrowserInitializationState.Closing)]
    [InlineData(BrowserInitializationState.Initializing, BrowserInitializationState.Closing)]
    [InlineData(BrowserInitializationState.Recovering, BrowserInitializationState.Closing)]
    [InlineData(BrowserInitializationState.Failed, BrowserInitializationState.Closing)]
    [InlineData(BrowserInitializationState.Closing, BrowserInitializationState.Closed)]
    public void AcceptsSupportedLifecycleTransitions(BrowserInitializationState current, BrowserInitializationState next)
    {
        Assert.True(BrowserLifecycleTransitions.IsValid(current, next));
    }

    [Theory]
    [InlineData(BrowserInitializationState.Closed, BrowserInitializationState.Initializing)]
    [InlineData(BrowserInitializationState.Closed, BrowserInitializationState.Ready)]
    [InlineData(BrowserInitializationState.Initializing, BrowserInitializationState.Recovering)]
    [InlineData(BrowserInitializationState.Closing, BrowserInitializationState.Ready)]
    [InlineData(BrowserInitializationState.Ready, BrowserInitializationState.Initializing)]
    public void RejectsUnsupportedLifecycleTransitions(BrowserInitializationState current, BrowserInitializationState next)
    {
        Assert.False(BrowserLifecycleTransitions.IsValid(current, next));
    }
}

public sealed class BrowserStartupGateTests
{
    [Fact]
    public void RepeatedLoadedNotificationsRequestInitializationOnlyOnce()
    {
        var gate = new BrowserStartupGate();

        Assert.True(gate.TryBeginInitialization());
        Assert.False(gate.TryBeginInitialization());
        Assert.False(gate.TryBeginInitialization());
        Assert.Equal(3, gate.LoadedNotifications);
    }

    [Fact]
    public void InitialNavigationCanBeRequestedOnlyOnceAfterInitializationBegins()
    {
        var gate = new BrowserStartupGate();

        Assert.False(gate.TryRequestInitialNavigation());
        Assert.True(gate.TryBeginInitialization());
        Assert.True(gate.TryRequestInitialNavigation());
        Assert.False(gate.TryRequestInitialNavigation());
    }
}

public sealed class StartupPresentationLifecycleTests
{
    [Fact]
    public void StartsInLoadingState()
    {
        var lifecycle = new StartupPresentationLifecycle();

        Assert.Equal(StartupPresentationState.Loading, lifecycle.State);
    }

    [Fact]
    public void SuccessfulTopLevelNavigationTransitionsToReadyOnlyOnce()
    {
        var lifecycle = new StartupPresentationLifecycle();

        Assert.True(lifecycle.TryMarkReady());
        Assert.False(lifecycle.TryMarkReady());
        Assert.Equal(StartupPresentationState.Ready, lifecycle.State);
    }

    [Fact]
    public void InitializationFailureCanBeRetried()
    {
        var lifecycle = new StartupPresentationLifecycle();

        Assert.True(lifecycle.TryMarkInitializationFailed());
        Assert.Equal(StartupPresentationState.Failed, lifecycle.State);
        Assert.True(lifecycle.TryBeginRetry());
        Assert.Equal(StartupPresentationState.Loading, lifecycle.State);
    }

    [Fact]
    public void NavigationFailureCanBeRetried()
    {
        var lifecycle = new StartupPresentationLifecycle();

        Assert.True(lifecycle.TryMarkNavigationFailed());
        Assert.Equal(StartupPresentationState.Failed, lifecycle.State);
        Assert.True(lifecycle.TryBeginRetry());
        Assert.True(lifecycle.TryMarkReady());
    }

    [Fact]
    public void DuplicateReadinessNotificationsDoNotRepeatTransition()
    {
        var lifecycle = new StartupPresentationLifecycle();

        Assert.True(lifecycle.TryMarkReady());
        Assert.False(lifecycle.TryMarkReady());
        Assert.False(lifecycle.TryMarkNavigationFailed());
    }

    [Fact]
    public void ShutdownDuringLoadingRejectsLateReadinessAndRetry()
    {
        var lifecycle = new StartupPresentationLifecycle();

        Assert.True(lifecycle.BeginShutdown());
        Assert.False(lifecycle.TryMarkReady());
        Assert.False(lifecycle.TryBeginRetry());
        Assert.Equal(StartupPresentationState.Closing, lifecycle.State);
    }

    [Fact]
    public void CollapseAndRestoreDuringLoadingDoNotChangeStartupPresentation()
    {
        var lifecycle = new StartupPresentationLifecycle();
        var presentation = new PresentationLifecycle();

        Assert.True(presentation.TryBeginCollapse());
        Assert.True(presentation.CompleteCollapse());
        Assert.True(presentation.TryBeginRestore());
        Assert.True(presentation.CompleteRestore());

        Assert.Equal(StartupPresentationState.Loading, lifecycle.State);
    }

    [Fact]
    public void SuccessfulStartupPreventsLoadingPresentationFromReturning()
    {
        var lifecycle = new StartupPresentationLifecycle();

        Assert.True(lifecycle.TryMarkReady());
        Assert.False(lifecycle.TryBeginRetry());
        Assert.Equal(StartupPresentationState.Ready, lifecycle.State);
    }
}

public sealed class PresentationSettingsTests
{
    [Fact]
    public void StartupGeometryUsesApprovedDefaults()
    {
        var defaultSize = PresentationSettings.GetStartupSize(1920, 1080);

        Assert.Equal((480d, 720d), defaultSize);
    }

    [Fact]
    public void StartupGeometryIsConstrainedToSmallWorkAreas()
    {
        Assert.Equal((320d, 500d), PresentationSettings.GetStartupSize(320, 500));
    }

    [Fact]
    public void AppliesDefaultsWhenSettingsFileIsMissing()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var store = new PresentationSettingsStore(root);

        Assert.Equal(PresentationSettings.Defaults, store.Load());
    }

    [Fact]
    public void RecoversFromMalformedSettings()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var store = new PresentationSettingsStore(root);
        Directory.CreateDirectory(Path.GetDirectoryName(store.FilePath)!);
        File.WriteAllText(store.FilePath, "{ invalid");

        Assert.Equal(PresentationSettings.Defaults, store.Load());
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public void ReadsLegacySettingsButRetainsOnlyAlwaysOnTop()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var store = new PresentationSettingsStore(root);
        Directory.CreateDirectory(Path.GetDirectoryName(store.FilePath)!);
        File.WriteAllText(store.FilePath,
            "{\"Version\":1,\"AlwaysOnTop\":false,\"Width\":900,\"Height\":700,\"Left\":-1800,\"Top\":80,\"LauncherLeft\":42,\"LauncherTop\":55,\"Opacity\":0.2}");
        var restored = store.Load();

        Assert.False(restored.AlwaysOnTop);
        Assert.Equal(1.0, PresentationSettings.ExpandedOpacity);
        store.Save(restored);
        var savedJson = File.ReadAllText(store.FilePath);
        Assert.False(savedJson.Contains("LauncherLeft", StringComparison.Ordinal));
        Assert.False(savedJson.Contains("Opacity", StringComparison.Ordinal));
        Assert.False(savedJson.Contains("\"Width\"", StringComparison.Ordinal));
        Directory.Delete(root, recursive: true);
    }
}

public sealed class LauncherPlacementTests
{
    [Fact]
    public void PlacesLauncherAtBottomRightWithSixteenDipMargins()
    {
        var position = LauncherPlacement.BottomRight(new WorkArea(0, 0, 1920, 1080), 52, 52);
        Assert.Equal((1852d, 1012d), position);
    }

    [Fact]
    public void CalculatesPositionUsingProvidedLauncherDimensionsAndMargin()
    {
        var position = LauncherPlacement.BottomRight(new WorkArea(-1280, 0, 0, 720), 64, 48, 20);
        Assert.Equal((-84d, 652d), position);
    }

    [Fact]
    public void UsesEntireAvailableSpaceForSmallWorkAreas()
    {
        var position = LauncherPlacement.BottomRight(new WorkArea(0, 0, 40, 40), 52, 52);
        Assert.Equal((0d, 0d), position);
    }

    [Fact]
    public void PreservesNegativeMonitorCoordinatesWhenClamping()
    {
        var position = LauncherPlacement.Clamp(new WorkArea(-1920, -200, 0, 880), -3000, 900, 52, 52);
        Assert.Equal((-1920d, 828d), position);
    }

    [Fact]
    public void ReusesCurrentSessionPositionAndIgnoresPersistedPosition()
    {
        var defaultPosition = (Left: 1000d, Top: 700d);
        var draggedPosition = (Left: -1800d, Top: 500d);
        Assert.Equal(defaultPosition, LauncherPlacement.ResolveSessionPosition(null, defaultPosition));
        Assert.Equal(draggedPosition, LauncherPlacement.ResolveSessionPosition(draggedPosition, defaultPosition));
    }

    [Fact]
    public void PreservesApprovedStartupPositionCalculation()
    {
        var position = WindowPlacement.TopRight(new WorkArea(0, 0, 1920, 1080), 480);
        Assert.Equal((1416d, 24d), position);
    }
}

public sealed class PresentationLifecycleTests
{
    [Fact]
    public void ShutsDownDirectlyFromExpandedPresentation()
    {
        var lifecycle = new PresentationLifecycle();

        Assert.True(lifecycle.BeginShutdown());
        Assert.Equal(PresentationState.Closing, lifecycle.State);
        Assert.True(lifecycle.CompleteShutdown());
        Assert.Equal(PresentationState.Closed, lifecycle.State);
    }

    [Fact]
    public void ShutsDownAfterCollapseAndRestore()
    {
        var lifecycle = new PresentationLifecycle();

        Assert.True(lifecycle.TryBeginCollapse());
        Assert.True(lifecycle.CompleteCollapse());
        Assert.True(lifecycle.TryBeginRestore());
        Assert.True(lifecycle.CompleteRestore());
        Assert.True(lifecycle.BeginShutdown());
        Assert.True(lifecycle.CompleteShutdown());
    }

    [Fact]
    public void ShutsDownAfterTenCollapseAndRestoreCycles()
    {
        var lifecycle = new PresentationLifecycle();

        for (var cycle = 0; cycle < 10; cycle++)
        {
            Assert.True(lifecycle.TryBeginCollapse());
            Assert.True(lifecycle.CompleteCollapse());
            Assert.True(lifecycle.TryBeginRestore());
            Assert.True(lifecycle.CompleteRestore());
        }

        Assert.True(lifecycle.BeginShutdown());
        Assert.True(lifecycle.CompleteShutdown());
    }

    [Fact]
    public void ShutsDownWhileCollapsed()
    {
        var lifecycle = new PresentationLifecycle();
        Assert.True(lifecycle.TryBeginCollapse());
        Assert.True(lifecycle.CompleteCollapse());

        Assert.True(lifecycle.BeginShutdown());
        Assert.True(lifecycle.CompleteShutdown());
    }

    [Fact]
    public void RepeatedShutdownRequestsAreIdempotent()
    {
        var lifecycle = new PresentationLifecycle();
        Assert.True(lifecycle.BeginShutdown());
        Assert.False(lifecycle.BeginShutdown());
        Assert.True(lifecycle.CompleteShutdown());
        Assert.False(lifecycle.CompleteShutdown());
    }

    [Fact]
    public void RejectsPresentationAndCallbacksAfterShutdownBegins()
    {
        var lifecycle = new PresentationLifecycle();
        Assert.True(lifecycle.BeginShutdown());

        Assert.False(lifecycle.CanProcessCallbacks);
        Assert.False(lifecycle.TryBeginCollapse());
        Assert.False(lifecycle.TryBeginRestore());
        Assert.False(lifecycle.CancelCollapse());
        Assert.False(lifecycle.CancelRestore());
        Assert.Equal(PresentationState.Closing, lifecycle.State);
    }

    [Fact]
    public void KeepsCallbacksDisabledUntilCleanupCompletes()
    {
        var lifecycle = new PresentationLifecycle();
        Assert.True(lifecycle.BeginShutdown());

        Assert.False(lifecycle.CanProcessCallbacks);
        Assert.True(lifecycle.CompleteShutdown());
        Assert.False(lifecycle.CanProcessCallbacks);
        Assert.Equal(PresentationState.Closed, lifecycle.State);
    }

    [Fact]
    public void RejectsDuplicateCollapseAndRestoreTransitions()
    {
        var lifecycle = new PresentationLifecycle();

        Assert.True(lifecycle.TryBeginCollapse());
        Assert.False(lifecycle.TryBeginCollapse());
        Assert.True(lifecycle.CompleteCollapse());
        Assert.True(lifecycle.TryBeginRestore());
        Assert.False(lifecycle.TryBeginRestore());
        Assert.True(lifecycle.CompleteRestore());
    }

    [Fact]
    public void ShutdownDuringTransitionsRejectsLateCompletionCallbacks()
    {
        var collapsing = new PresentationLifecycle();
        Assert.True(collapsing.TryBeginCollapse());
        Assert.True(collapsing.BeginShutdown());
        Assert.False(collapsing.CompleteCollapse());
        Assert.False(collapsing.CancelCollapse());

        var restoring = new PresentationLifecycle();
        Assert.True(restoring.TryBeginCollapse());
        Assert.True(restoring.CompleteCollapse());
        Assert.True(restoring.TryBeginRestore());
        Assert.True(restoring.BeginShutdown());
        Assert.False(restoring.CompleteRestore());
        Assert.False(restoring.CancelRestore());
    }
}
