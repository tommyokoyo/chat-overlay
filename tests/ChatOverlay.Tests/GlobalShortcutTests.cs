using ChatOverlay.Core;

namespace ChatOverlay.Tests;

public sealed class GlobalShortcutPolicyTests
{
    [Fact]
    public void DefaultShortcutIsCtrlAltSpace()
    {
        Assert.Equal(
            new GlobalShortcutCombination(GlobalShortcutModifiers.Control | GlobalShortcutModifiers.Alt, 0x20),
            GlobalShortcutPolicy.Default);
        Assert.True(GlobalShortcutPolicy.IsValid(GlobalShortcutPolicy.Default));
    }

    [Theory]
    [InlineData(0, 0x20)]
    [InlineData(2, 0x11)]
    [InlineData(8, 0x41)]
    [InlineData(2, 0x7B)]
    [InlineData(3, 0x2E)]
    [InlineData(6, 0x1B)]
    [InlineData(1, 0x09)]
    [InlineData(1, 0x73)]
    [InlineData(2, 0xFF)]
    public void RejectsIncompleteUnsupportedAndReservedShortcuts(int modifiers, int key)
    {
        Assert.False(GlobalShortcutPolicy.IsValid(
            new GlobalShortcutCombination((GlobalShortcutModifiers)modifiers, key)));
    }

    [Fact]
    public void AcceptsCustomModifierAndKeyCombination()
    {
        Assert.True(GlobalShortcutPolicy.IsValid(
            new GlobalShortcutCombination(GlobalShortcutModifiers.Control | GlobalShortcutModifiers.Shift, 0x4B)));
    }
}

public sealed class ShortcutRegistrationCoordinatorTests
{
    [Fact]
    public void RegistersValidShortcut()
    {
        var registrar = new FakeRegistrar();
        var coordinator = new ShortcutRegistrationCoordinator(registrar);

        var result = coordinator.Enable(GlobalShortcutPolicy.Default);

        Assert.True(result.Succeeded);
        Assert.True(result.IsRegistered);
        Assert.Equal(GlobalShortcutPolicy.Default, result.ActiveCombination);
        Assert.Single(registrar.Registered);
    }

    [Fact]
    public void ReportsRegistrationConflictWithoutClaimingShortcutIsActive()
    {
        var registrar = new FakeRegistrar();
        registrar.RegisterResults.Enqueue((false, 1409));
        var coordinator = new ShortcutRegistrationCoordinator(registrar);

        var result = coordinator.Enable(GlobalShortcutPolicy.Default);

        Assert.False(result.Succeeded);
        Assert.False(result.IsRegistered);
        Assert.Null(result.ActiveCombination);
        Assert.Equal(1409, result.ErrorCode);
    }

    [Fact]
    public void KeepsPreviousShortcutWhenReplacementConflictsAndRollbackSucceeds()
    {
        var registrar = new FakeRegistrar();
        var coordinator = new ShortcutRegistrationCoordinator(registrar);
        var previous = GlobalShortcutPolicy.Default;
        var replacement = new GlobalShortcutCombination(GlobalShortcutModifiers.Control | GlobalShortcutModifiers.Shift, 0x4B);
        Assert.True(coordinator.Enable(previous).Succeeded);
        registrar.UnregisterResults.Enqueue((true, 0));
        registrar.RegisterResults.Enqueue((false, 1409));
        registrar.RegisterResults.Enqueue((true, 0));

        var result = coordinator.Replace(replacement);

        Assert.False(result.Succeeded);
        Assert.True(result.IsRegistered);
        Assert.Equal(previous, result.ActiveCombination);
        Assert.Equal(new[] { previous, replacement, previous }, registrar.Registered);
    }

    [Fact]
    public void ReportsActualDisabledStateWhenReplacementAndRollbackFail()
    {
        var registrar = new FakeRegistrar();
        var coordinator = new ShortcutRegistrationCoordinator(registrar);
        var previous = GlobalShortcutPolicy.Default;
        var replacement = new GlobalShortcutCombination(GlobalShortcutModifiers.Control | GlobalShortcutModifiers.Shift, 0x4B);
        Assert.True(coordinator.Enable(previous).Succeeded);
        registrar.UnregisterResults.Enqueue((true, 0));
        registrar.RegisterResults.Enqueue((false, 1409));
        registrar.RegisterResults.Enqueue((false, 1409));

        var result = coordinator.Replace(replacement);

        Assert.False(result.Succeeded);
        Assert.False(result.IsRegistered);
        Assert.Null(result.ActiveCombination);
        Assert.Equal(1409, result.ErrorCode);
        Assert.Equal(1409, result.RollbackErrorCode);
        Assert.Equal(new[] { previous, replacement, previous }, registrar.Registered);
    }

    [Fact]
    public void DisableIsIdempotentAndDoesNotUnregisterTwice()
    {
        var registrar = new FakeRegistrar();
        var coordinator = new ShortcutRegistrationCoordinator(registrar);
        Assert.True(coordinator.Enable(GlobalShortcutPolicy.Default).Succeeded);

        Assert.True(coordinator.Disable().Succeeded);
        Assert.True(coordinator.Disable().Succeeded);

        Assert.False(coordinator.IsRegistered);
        Assert.Single(registrar.Unregistered);
    }

    [Fact]
    public void DisabledShortcutDoesNotAttemptRegistration()
    {
        var registrar = new FakeRegistrar();
        var coordinator = new ShortcutRegistrationCoordinator(registrar);

        var result = coordinator.Disable();

        Assert.True(result.Succeeded);
        Assert.False(result.IsRegistered);
        Assert.Empty(registrar.Registered);
        Assert.Empty(registrar.Unregistered);
    }

    [Fact]
    public void FailedUnregistrationPreservesThePreviousActiveShortcut()
    {
        var registrar = new FakeRegistrar();
        var coordinator = new ShortcutRegistrationCoordinator(registrar);
        Assert.True(coordinator.Enable(GlobalShortcutPolicy.Default).Succeeded);
        registrar.UnregisterResults.Enqueue((false, 5));

        var result = coordinator.Disable();

        Assert.False(result.Succeeded);
        Assert.True(result.IsRegistered);
        Assert.Equal(GlobalShortcutPolicy.Default, result.ActiveCombination);
    }

    [Fact]
    public void CleanupIsIdempotent()
    {
        var registrar = new FakeRegistrar();
        var coordinator = new ShortcutRegistrationCoordinator(registrar);
        Assert.True(coordinator.Enable(GlobalShortcutPolicy.Default).Succeeded);

        Assert.True(coordinator.Release().Succeeded);
        Assert.True(coordinator.Release().Succeeded);

        Assert.Single(registrar.Unregistered);
        Assert.False(coordinator.Enable(GlobalShortcutPolicy.Default).Succeeded);
    }

    private sealed class FakeRegistrar : IGlobalShortcutRegistrar
    {
        public Queue<(bool Succeeded, int ErrorCode)> RegisterResults { get; } = new();
        public Queue<(bool Succeeded, int ErrorCode)> UnregisterResults { get; } = new();
        public List<GlobalShortcutCombination> Registered { get; } = [];
        public List<bool> Unregistered { get; } = [];

        public bool TryRegister(GlobalShortcutCombination combination, out int errorCode)
        {
            Registered.Add(combination);
            var result = RegisterResults.Count == 0
                ? (Succeeded: true, ErrorCode: 0)
                : RegisterResults.Dequeue();
            errorCode = result.ErrorCode;
            return result.Succeeded;
        }

        public bool TryUnregister(out int errorCode)
        {
            Unregistered.Add(true);
            var result = UnregisterResults.Count == 0
                ? (Succeeded: true, ErrorCode: 0)
                : UnregisterResults.Dequeue();
            errorCode = result.ErrorCode;
            return result.Succeeded;
        }
    }
}
