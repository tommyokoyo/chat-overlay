using ChatOverlay.Core;

namespace ChatOverlay.Tests;

public sealed class DesktopSettingsCompatibilityTests
{
    [Fact]
    public void RejectsRelativeLocalApplicationDataRoot()
    {
        Assert.Throws<InvalidOperationException>(() => new PresentationSettingsStore("relative\\local"));
    }

    [Fact]
    public void DefaultsEnableCtrlAltSpace()
    {
        var settings = PresentationSettings.Defaults;

        Assert.True(settings.GlobalShortcutEnabled);
        Assert.Equal(GlobalShortcutPolicy.Default, settings.ShortcutCombination);
    }

    [Fact]
    public void MigratesVersionOneSettingsAndRetainsLegacyAlwaysOnTopPreference()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var store = new PresentationSettingsStore(root);
        Directory.CreateDirectory(Path.GetDirectoryName(store.FilePath)!);
        File.WriteAllText(store.FilePath, "{\"Version\":1,\"AlwaysOnTop\":false}");

        var settings = store.Load();

        Assert.Equal(3, settings.Version);
        Assert.False(settings.AlwaysOnTop);
        Assert.True(settings.GlobalShortcutEnabled);
        Assert.Equal(GlobalShortcutPolicy.Default, settings.ShortcutCombination);
        store.Save(settings);
        var persisted = File.ReadAllText(store.FilePath);
        Assert.Contains("\"GlobalShortcutEnabled\"", persisted, StringComparison.Ordinal);
        Assert.DoesNotContain("ShortcutCombination", persisted, StringComparison.Ordinal);
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public void InvalidShortcutFallsBackWithoutDiscardingOtherSupportedSettings()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var store = new PresentationSettingsStore(root);
        Directory.CreateDirectory(Path.GetDirectoryName(store.FilePath)!);
        File.WriteAllText(store.FilePath,
            "{\"Version\":3,\"AlwaysOnTop\":false,\"CaptureProtectionEnabled\":true,\"GlobalShortcutEnabled\":true,\"GlobalShortcutModifiers\":128,\"GlobalShortcutVirtualKey\":65535}");

        var settings = store.Load();

        Assert.False(settings.AlwaysOnTop);
        Assert.True(settings.CaptureProtectionEnabled);
        Assert.Equal(GlobalShortcutPolicy.Default, settings.ShortcutCombination);
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public void VersionTwoSettingsMigrateWithCaptureProtectionDisabled()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var store = new PresentationSettingsStore(root);
            Directory.CreateDirectory(Path.GetDirectoryName(store.FilePath)!);
            File.WriteAllText(store.FilePath,
                "{\"Version\":2,\"AlwaysOnTop\":false,\"CaptureProtectionEnabled\":true}");

            var settings = store.Load();

            Assert.Equal(3, settings.Version);
            Assert.False(settings.CaptureProtectionEnabled);
            Assert.False(settings.AlwaysOnTop);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void CaptureProtectionPreferencePersistsInVersionThreeSettings()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var store = new PresentationSettingsStore(root);
            var enabled = PresentationSettings.Defaults with { CaptureProtectionEnabled = true };

            store.Save(enabled);

            var restored = store.Load();
            Assert.Equal(3, restored.Version);
            Assert.True(restored.CaptureProtectionEnabled);
            Assert.True(restored.AlwaysOnTop);
            Assert.True(restored.GlobalShortcutEnabled);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void InvalidCaptureProtectionValueFallsBackToSafeDefaults()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var store = new PresentationSettingsStore(root);
            Directory.CreateDirectory(Path.GetDirectoryName(store.FilePath)!);
            File.WriteAllText(store.FilePath,
                "{\"Version\":3,\"CaptureProtectionEnabled\":\"enabled\"}");

            Assert.Equal(PresentationSettings.Defaults, store.Load());
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void UnsupportedSettingsVersionFallsBackToDefaults()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var store = new PresentationSettingsStore(root);
        Directory.CreateDirectory(Path.GetDirectoryName(store.FilePath)!);
        File.WriteAllText(store.FilePath, "{\"Version\":99,\"AlwaysOnTop\":false}");

        Assert.Equal(PresentationSettings.Defaults, store.Load());
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public void SaveUsesUniqueTemporaryFileAndLeavesNoTemporaryArtifact()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var store = new PresentationSettingsStore(root);
            store.Save(PresentationSettings.Defaults);

            Assert.True(File.Exists(store.FilePath));
            Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(store.FilePath)!, "*.tmp"));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }
}

public sealed class PresentationToggleDecisionTests
{
    [Fact]
    public void ToggleDecisionFollowsExpandedAndCollapsedLifecycleStates()
    {
        var lifecycle = new PresentationLifecycle();

        Assert.Equal(PresentationToggleAction.Collapse, lifecycle.GetToggleAction());
        Assert.True(lifecycle.TryBeginCollapse());
        Assert.Equal(PresentationToggleAction.None, lifecycle.GetToggleAction());
        Assert.True(lifecycle.CompleteCollapse());
        Assert.Equal(PresentationToggleAction.Restore, lifecycle.GetToggleAction());
        Assert.True(lifecycle.TryBeginRestore());
        Assert.Equal(PresentationToggleAction.None, lifecycle.GetToggleAction());
        Assert.True(lifecycle.CompleteRestore());
        Assert.Equal(PresentationToggleAction.Collapse, lifecycle.GetToggleAction());
    }

    [Fact]
    public void ToggleDecisionIsRejectedDuringShutdown()
    {
        var lifecycle = new PresentationLifecycle();
        Assert.True(lifecycle.BeginShutdown());

        Assert.Equal(PresentationToggleAction.None, lifecycle.GetToggleAction());
    }
}

public sealed class TrayMenuPolicyTests
{
    [Theory]
    [InlineData(PresentationState.Expanded, false, false, true)]
    [InlineData(PresentationState.Collapsed, true, true, false)]
    [InlineData(PresentationState.Closing, false, false, false)]
    public void MenuAvailabilityAndPinStateReflectPresentation(
        PresentationState presentation,
        bool alwaysOnTop,
        bool expectedOpenEnabled,
        bool expectedCollapseEnabled)
    {
        var menu = TrayMenuPolicy.GetState(presentation, alwaysOnTop);

        Assert.Equal(expectedOpenEnabled, menu.OpenEnabled);
        Assert.Equal(expectedCollapseEnabled, menu.CollapseEnabled);
        Assert.Equal(alwaysOnTop, menu.AlwaysOnTopChecked);
    }
}
