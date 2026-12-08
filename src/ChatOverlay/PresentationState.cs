namespace ChatOverlay;

public enum PresentationState
{
    Expanded,
    Collapsing,
    Collapsed,
    Restoring,
    Closing,
    Closed
}

internal enum PresentationToggleAction
{
    None,
    Collapse,
    Restore
}

internal readonly record struct TrayMenuState(bool OpenEnabled, bool CollapseEnabled, bool AlwaysOnTopChecked);

internal static class TrayMenuPolicy
{
    public static TrayMenuState GetState(PresentationState presentation, bool alwaysOnTop) =>
        new(presentation == PresentationState.Collapsed, presentation == PresentationState.Expanded, alwaysOnTop);
}

internal sealed class PresentationLifecycle
{
    public PresentationState State { get; private set; } = PresentationState.Expanded;

    public bool IsShuttingDown => State is PresentationState.Closing or PresentationState.Closed;

    public bool CanProcessCallbacks => !IsShuttingDown;

    public PresentationToggleAction GetToggleAction() => State switch
    {
        PresentationState.Expanded => PresentationToggleAction.Collapse,
        PresentationState.Collapsed => PresentationToggleAction.Restore,
        _ => PresentationToggleAction.None
    };

    public bool TryBeginCollapse() => Transition(PresentationState.Expanded, PresentationState.Collapsing);

    public bool CompleteCollapse() => Transition(PresentationState.Collapsing, PresentationState.Collapsed);

    public bool CancelCollapse() => Transition(PresentationState.Collapsing, PresentationState.Expanded);

    public bool TryBeginRestore() => Transition(PresentationState.Collapsed, PresentationState.Restoring);

    public bool CompleteRestore() => Transition(PresentationState.Restoring, PresentationState.Expanded);

    public bool CancelRestore() => Transition(PresentationState.Restoring, PresentationState.Collapsed);

    public bool BeginShutdown()
    {
        if (IsShuttingDown) return false;
        State = PresentationState.Closing;
        return true;
    }

    public bool CompleteShutdown() => Transition(PresentationState.Closing, PresentationState.Closed);

    private bool Transition(PresentationState expected, PresentationState next)
    {
        if (State != expected || (IsShuttingDown && next != PresentationState.Closed)) return false;
        State = next;
        return true;
    }
}
