namespace ChatOverlay.Core;

[Flags]
public enum GlobalShortcutModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Windows = 8
}

public readonly record struct GlobalShortcutCombination(GlobalShortcutModifiers Modifiers, int VirtualKey);

public static class GlobalShortcutPolicy
{
    public static GlobalShortcutCombination Default { get; } = new(
        GlobalShortcutModifiers.Control | GlobalShortcutModifiers.Alt,
        0x20);

    public static bool IsValid(GlobalShortcutCombination combination) =>
        GetValidationError(combination) is null;

    public static string? GetValidationError(GlobalShortcutCombination combination)
    {
        const GlobalShortcutModifiers supported = GlobalShortcutModifiers.Alt
            | GlobalShortcutModifiers.Control
            | GlobalShortcutModifiers.Shift;

        if (combination.Modifiers == GlobalShortcutModifiers.None
            || (combination.Modifiers & ~supported) != 0)
            return "Use Ctrl, Alt, or Shift with a key. Windows-key shortcuts are not supported.";

        if ((combination.Modifiers & (GlobalShortcutModifiers.Control | GlobalShortcutModifiers.Alt)) == 0)
            return "A shortcut must include Ctrl or Alt.";

        if (combination.VirtualKey is < 0x08 or > 0xFE
            || combination.VirtualKey is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C or 0x5D)
            return "Choose a supported non-modifier key.";

        if (combination.VirtualKey == 0x7B)
            return "F12 is reserved by Windows and cannot be used.";

        var modifiers = combination.Modifiers;
        if ((modifiers & (GlobalShortcutModifiers.Control | GlobalShortcutModifiers.Alt))
                == (GlobalShortcutModifiers.Control | GlobalShortcutModifiers.Alt)
            && combination.VirtualKey == 0x2E)
            return "Ctrl+Alt+Delete is reserved by Windows.";

        if ((modifiers & (GlobalShortcutModifiers.Control | GlobalShortcutModifiers.Shift))
                == (GlobalShortcutModifiers.Control | GlobalShortcutModifiers.Shift)
            && combination.VirtualKey == 0x1B)
            return "Ctrl+Shift+Escape is reserved by Windows.";

        if (combination.VirtualKey == 0x1B
            && (modifiers & (GlobalShortcutModifiers.Control | GlobalShortcutModifiers.Alt)) != 0)
            return "Escape shortcuts with Ctrl or Alt are reserved by Windows.";

        if (combination.VirtualKey == 0x09 && (modifiers & GlobalShortcutModifiers.Alt) != 0)
            return "Alt+Tab is reserved by Windows.";

        if (combination.VirtualKey == 0x73 && (modifiers & GlobalShortcutModifiers.Alt) != 0)
            return "Alt+F4 is reserved for closing the active window.";

        return null;
    }
}

internal interface IGlobalShortcutRegistrar
{
    bool TryRegister(GlobalShortcutCombination combination, out int errorCode);
    bool TryUnregister(out int errorCode);
}

internal sealed record ShortcutRegistrationResult(
    bool Succeeded,
    bool IsRegistered,
    GlobalShortcutCombination? ActiveCombination,
    int ErrorCode = 0,
    int RollbackErrorCode = 0);

internal sealed class ShortcutRegistrationCoordinator(IGlobalShortcutRegistrar registrar)
{
    private bool _disposed;

    public GlobalShortcutCombination? ActiveCombination { get; private set; }

    public bool IsRegistered => ActiveCombination.HasValue;

    public ShortcutRegistrationResult Enable(GlobalShortcutCombination combination)
    {
        if (_disposed || !GlobalShortcutPolicy.IsValid(combination))
            return Failure(0);
        if (ActiveCombination == combination)
            return Success();
        if (ActiveCombination.HasValue)
            return Replace(combination);

        if (!registrar.TryRegister(combination, out var errorCode))
            return Failure(errorCode);

        ActiveCombination = combination;
        return Success();
    }

    public ShortcutRegistrationResult Disable()
    {
        if (_disposed || !ActiveCombination.HasValue)
            return Success();
        if (!registrar.TryUnregister(out var errorCode))
            return Failure(errorCode);

        ActiveCombination = null;
        return Success();
    }

    public ShortcutRegistrationResult Replace(GlobalShortcutCombination replacement)
    {
        if (_disposed || !GlobalShortcutPolicy.IsValid(replacement))
            return Failure(0);
        if (ActiveCombination == replacement)
            return Success();
        if (ActiveCombination is not { } previous)
            return Enable(replacement);
        if (!registrar.TryUnregister(out var unregisterError))
            return Failure(unregisterError);

        ActiveCombination = null;
        if (registrar.TryRegister(replacement, out var registerError))
        {
            ActiveCombination = replacement;
            return Success();
        }

        if (registrar.TryRegister(previous, out var rollbackError))
        {
            ActiveCombination = previous;
            return Failure(registerError);
        }

        return Failure(registerError, rollbackError);
    }

    public ShortcutRegistrationResult Release()
    {
        if (_disposed) return Success();
        var result = Disable();
        _disposed = true;
        ActiveCombination = null;
        return result;
    }

    private ShortcutRegistrationResult Success() =>
        new(true, IsRegistered, ActiveCombination);

    private ShortcutRegistrationResult Failure(int errorCode, int rollbackErrorCode = 0) =>
        new(false, IsRegistered, ActiveCombination, errorCode, rollbackErrorCode);
}
