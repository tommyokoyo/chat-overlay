namespace ChatOverlay.Core;

public enum BrowserInitializationState
{
    NotStarted,
    Initializing,
    Ready,
    Failed,
    Recovering,
    Closing,
    Closed
}

internal sealed class BrowserStartupGate
{
    private bool _initializationRequested;
    private bool _initialNavigationRequested;

    public int LoadedNotifications { get; private set; }

    public bool TryBeginInitialization()
    {
        LoadedNotifications++;
        if (_initializationRequested) return false;
        _initializationRequested = true;
        return true;
    }

    public bool TryRequestInitialNavigation()
    {
        if (!_initializationRequested || _initialNavigationRequested) return false;
        _initialNavigationRequested = true;
        return true;
    }
}

internal enum StartupPresentationState
{
    Loading,
    Ready,
    Failed,
    Closing
}

internal sealed class StartupPresentationLifecycle
{
    public StartupPresentationState State { get; private set; } = StartupPresentationState.Loading;

    public bool ShouldAnimateLoading(bool windowVisible, bool hideConversationEnabled) =>
        State == StartupPresentationState.Loading && windowVisible && !hideConversationEnabled;

    public bool TryMarkReady() => TryTransition(StartupPresentationState.Loading, StartupPresentationState.Ready);

    public bool TryMarkInitializationFailed() => TryTransition(StartupPresentationState.Loading, StartupPresentationState.Failed);

    public bool TryMarkNavigationFailed() => TryTransition(StartupPresentationState.Loading, StartupPresentationState.Failed);

    public bool TryBeginRetry() => TryTransition(StartupPresentationState.Failed, StartupPresentationState.Loading);

    public bool BeginShutdown()
    {
        if (State == StartupPresentationState.Closing) return false;
        State = StartupPresentationState.Closing;
        return true;
    }

    private bool TryTransition(StartupPresentationState expected, StartupPresentationState next)
    {
        if (State != expected) return false;
        State = next;
        return true;
    }
}

public static class BrowserLifecycleTransitions
{
    public static bool IsValid(BrowserInitializationState current, BrowserInitializationState next) =>
        (current, next) switch
        {
            (BrowserInitializationState.NotStarted, BrowserInitializationState.Initializing) => true,
            (BrowserInitializationState.NotStarted, BrowserInitializationState.Closing) => true,
            (BrowserInitializationState.Initializing, BrowserInitializationState.Ready or BrowserInitializationState.Failed or BrowserInitializationState.Closing) => true,
            (BrowserInitializationState.Ready, BrowserInitializationState.Recovering or BrowserInitializationState.Failed or BrowserInitializationState.Closing) => true,
            (BrowserInitializationState.Failed, BrowserInitializationState.Initializing or BrowserInitializationState.Closing) => true,
            (BrowserInitializationState.Recovering, BrowserInitializationState.Ready or BrowserInitializationState.Failed or BrowserInitializationState.Closing) => true,
            (BrowserInitializationState.Closing, BrowserInitializationState.Closed) => true,
            _ => false
        };
}
