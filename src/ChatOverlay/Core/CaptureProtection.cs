namespace ChatOverlay.Core;

internal enum CaptureProtectionOutcome
{
    Disabled,
    Applied,
    Unsupported,
    WindowUnavailable,
    ApplyFailed,
    DisableFailed
}

internal readonly record struct CaptureProtectionStatus(
    bool IsRequested,
    bool IsApplied,
    CaptureProtectionOutcome Outcome,
    int? NativeErrorCode = null)
{
    public bool HasError => Outcome is CaptureProtectionOutcome.Unsupported
        or CaptureProtectionOutcome.WindowUnavailable
        or CaptureProtectionOutcome.ApplyFailed
        or CaptureProtectionOutcome.DisableFailed;

    public string Description => Outcome switch
    {
        CaptureProtectionOutcome.Disabled => "Capture Protection: Off",
        CaptureProtectionOutcome.Applied => "Capture Protection: On — Windows accepted the request for this window. Capture methods may still expose its content.",
        CaptureProtectionOutcome.Unsupported => "Capture Protection: Requested, but unsupported. Windows 10 version 2004 (build 19041) or later is required.",
        CaptureProtectionOutcome.WindowUnavailable => IsRequested
            ? "Capture Protection: Requested, but the ChatOverlay window handle is unavailable."
            : "Capture Protection: Off requested, but the ChatOverlay window handle is unavailable to confirm removal.",
        CaptureProtectionOutcome.ApplyFailed => NativeErrorCode is { } applyError
            ? $"Capture Protection: Requested, but Windows did not apply it (Win32 error {applyError})."
            : "Capture Protection: Requested, but Windows did not apply it.",
        CaptureProtectionOutcome.DisableFailed => NativeErrorCode is { } disableError
            ? $"Capture Protection: Off requested, but Windows did not confirm removal (Win32 error {disableError}). It may remain active until ChatOverlay closes."
            : "Capture Protection: Off requested, but Windows did not confirm removal. It may remain active until ChatOverlay closes.",
        _ => "Capture Protection status is unavailable."
    };
}

internal interface IWindowCaptureProtectionApi
{
    bool SupportsExcludeFromCapture { get; }

    bool TrySetWindowAffinity(nint windowHandle, bool excludeFromCapture, out int errorCode);
}

internal sealed class CaptureProtectionController(IWindowCaptureProtectionApi nativeApi)
{
    private bool _isApplied;

    public CaptureProtectionStatus Status { get; private set; } = new(
        IsRequested: false,
        IsApplied: false,
        Outcome: CaptureProtectionOutcome.Disabled);

    public CaptureProtectionStatus SetRequested(bool requested, nint windowHandle)
    {
        if (!requested && !_isApplied)
        {
            Status = new CaptureProtectionStatus(false, false, CaptureProtectionOutcome.Disabled);
            return Status;
        }

        if (requested && !nativeApi.SupportsExcludeFromCapture)
        {
            Status = new CaptureProtectionStatus(true, _isApplied, CaptureProtectionOutcome.Unsupported);
            return Status;
        }

        if (windowHandle == 0)
        {
            Status = new CaptureProtectionStatus(
                requested,
                _isApplied,
                CaptureProtectionOutcome.WindowUnavailable);
            return Status;
        }

        if (!nativeApi.TrySetWindowAffinity(windowHandle, requested, out var errorCode))
        {
            Status = new CaptureProtectionStatus(
                requested,
                _isApplied,
                requested ? CaptureProtectionOutcome.ApplyFailed : CaptureProtectionOutcome.DisableFailed,
                errorCode == 0 ? null : errorCode);
            return Status;
        }

        _isApplied = requested;
        Status = new CaptureProtectionStatus(
            requested,
            _isApplied,
            requested ? CaptureProtectionOutcome.Applied : CaptureProtectionOutcome.Disabled);
        return Status;
    }
}

internal static class CaptureProtectionPlatformPolicy
{
    private static readonly Version MinimumSupportedVersion = new(10, 0, 19041);

    public static bool SupportsExcludeFromCapture(Version? operatingSystemVersion) =>
        operatingSystemVersion is not null && operatingSystemVersion >= MinimumSupportedVersion;
}
