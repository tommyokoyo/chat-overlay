using ChatOverlay.Core;

namespace ChatOverlay.Tests;

public sealed class CaptureProtectionPlatformPolicyTests
{
    [Theory]
    [InlineData(10, 0, 18363, false)]
    [InlineData(10, 0, 19041, true)]
    [InlineData(10, 0, 22000, true)]
    [InlineData(11, 0, 1, true)]
    [InlineData(6, 3, 9600, false)]
    public void RequiresWindows10Version2004OrLater(int major, int minor, int build, bool expected)
    {
        Assert.Equal(expected, CaptureProtectionPlatformPolicy.SupportsExcludeFromCapture(new Version(major, minor, build)));
    }

    [Fact]
    public void MissingOperatingSystemVersionIsUnsupported() =>
        Assert.False(CaptureProtectionPlatformPolicy.SupportsExcludeFromCapture(null));
}

public sealed class CaptureProtectionControllerTests
{
    [Fact]
    public void DefaultSettingsLeaveCaptureProtectionDisabled()
    {
        Assert.False(PresentationSettings.Defaults.CaptureProtectionEnabled);
        Assert.Equal(3, PresentationSettings.Defaults.Version);
        var api = new FakeCaptureProtectionApi();
        var controller = new CaptureProtectionController(api);
        Assert.Equal(CaptureProtectionOutcome.Disabled, controller.Status.Outcome);
        Assert.Equal(CaptureProtectionOutcome.Disabled, controller.SetRequested(false, IntPtr.Zero).Outcome);
        Assert.Equal(0, api.CallCount);
    }

    [Fact]
    public void ExplicitActivationAndDeactivationAreAppliedToOnlyTheProvidedWindow()
    {
        var api = new FakeCaptureProtectionApi { Supports = true };
        var controller = new CaptureProtectionController(api);
        var handle = new IntPtr(0x1234);

        var enabled = controller.SetRequested(true, handle);

        Assert.Equal(new CaptureProtectionStatus(true, true, CaptureProtectionOutcome.Applied), enabled);
        Assert.Equal(handle, api.LastWindowHandle);
        Assert.True(api.LastRequested);

        var disabled = controller.SetRequested(false, handle);

        Assert.Equal(new CaptureProtectionStatus(false, false, CaptureProtectionOutcome.Disabled), disabled);
        Assert.False(api.LastRequested);
        Assert.Equal(2, api.CallCount);
    }

    [Fact]
    public void UnsupportedOperatingSystemKeepsRequestedStateButDoesNotClaimAppliedProtection()
    {
        var api = new FakeCaptureProtectionApi { Supports = false };
        var controller = new CaptureProtectionController(api);

        var status = controller.SetRequested(true, new IntPtr(0x1234));

        Assert.True(status.IsRequested);
        Assert.False(status.IsApplied);
        Assert.Equal(CaptureProtectionOutcome.Unsupported, status.Outcome);
        Assert.True(status.HasError);
        Assert.Equal(0, api.CallCount);
    }

    [Fact]
    public void NativeApplyFailureIncludesErrorAndDoesNotClaimSuccess()
    {
        var api = new FakeCaptureProtectionApi { Supports = true, Succeeds = false, ErrorCode = 5 };
        var controller = new CaptureProtectionController(api);

        var status = controller.SetRequested(true, new IntPtr(0x1234));

        Assert.True(status.IsRequested);
        Assert.False(status.IsApplied);
        Assert.Equal(CaptureProtectionOutcome.ApplyFailed, status.Outcome);
        Assert.Equal(5, status.NativeErrorCode);
        Assert.Contains("Win32 error 5", status.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void FailedDeactivationReportsThatProtectionMayRemainApplied()
    {
        var api = new FakeCaptureProtectionApi { Supports = true };
        var controller = new CaptureProtectionController(api);
        var handle = new nint(0x1234);
        Assert.True(controller.SetRequested(true, handle).IsApplied);
        api.Succeeds = false;
        api.ErrorCode = 87;

        var status = controller.SetRequested(false, handle);

        Assert.False(status.IsRequested);
        Assert.True(status.IsApplied);
        Assert.Equal(CaptureProtectionOutcome.DisableFailed, status.Outcome);
        Assert.Contains("may remain active until ChatOverlay closes", status.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingWindowHandleReportsFailureWithoutCallingNativeApi()
    {
        var api = new FakeCaptureProtectionApi { Supports = true };
        var controller = new CaptureProtectionController(api);

        var status = controller.SetRequested(true, IntPtr.Zero);

        Assert.True(status.IsRequested);
        Assert.False(status.IsApplied);
        Assert.Equal(CaptureProtectionOutcome.WindowUnavailable, status.Outcome);
        Assert.Equal(0, api.CallCount);
    }

    [Fact]
    public void CaptureProtectionDoesNotChangeHideConversationState()
    {
        var api = new FakeCaptureProtectionApi { Supports = true };
        var controller = new CaptureProtectionController(api);
        var hideConversationEnabled = false;

        Assert.True(controller.SetRequested(true, new IntPtr(0x1234)).IsApplied);
        Assert.False(hideConversationEnabled);
        Assert.True(HideConversationPolicy.Toggle(hideConversationEnabled));
        Assert.True(controller.Status.IsApplied);
    }

    private sealed class FakeCaptureProtectionApi : IWindowCaptureProtectionApi
    {
        public bool Supports { get; set; }

        public bool Succeeds { get; set; } = true;

        public int ErrorCode { get; set; }

        public int CallCount { get; private set; }

        public nint LastWindowHandle { get; private set; }

        public bool LastRequested { get; private set; }

        public bool SupportsExcludeFromCapture => Supports;

        public bool TrySetWindowAffinity(nint windowHandle, bool excludeFromCapture, out int errorCode)
        {
            CallCount++;
            LastWindowHandle = windowHandle;
            LastRequested = excludeFromCapture;
            errorCode = Succeeds ? 0 : ErrorCode;
            return Succeeds;
        }
    }
}
