namespace Befriender.Tests.UI.MainWindow.Services;

using Befriender.Core.Sources.Friends.Contracts;
using Befriender.UI.MainWindow.Contracts;
using Befriender.UI.MainWindow.Services;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using NSubstitute;
using System;
using System.Reflection;
using Xunit;

public class CloakedNativeFriendListRefresherTests {
    private INativeFriendListDriver mockDriver;
    private IAddonLifecycle mockAddonLifecycle;
    private IClientState mockClientState;
    private ICondition mockCondition;
    private IFramework mockFramework;

    public CloakedNativeFriendListRefresherTests() {
        this.mockDriver = Substitute.For<INativeFriendListDriver>();
        this.mockAddonLifecycle = Substitute.For<IAddonLifecycle>();
        this.mockClientState = Substitute.For<IClientState>();
        this.mockCondition = Substitute.For<ICondition>();
        this.mockFramework = Substitute.For<IFramework>();

        this.mockClientState.IsLoggedIn.Returns(true);
        this.mockClientState.IsClientIdle().Returns(true);
        this.mockDriver.IsAnySocialWindowVisible().Returns(false);
        this.mockDriver.OpenNativeWindow().Returns(true);
    }

    private CloakedNativeFriendListRefresher CreateRefresher() {
        return new CloakedNativeFriendListRefresher(
            this.mockDriver,
            this.mockAddonLifecycle,
            this.mockClientState,
            this.mockCondition,
            this.mockFramework);
    }

    [Fact]
    public void Constructor_RegistersLifecycleListeners_ForSocialContainerAndChildTabs() {
        using var refresher = this.CreateRefresher();

        foreach (var addonName in new[] { "Social", "FriendList", "SocialList" }) {
            this.mockAddonLifecycle.Received(1).RegisterListener(AddonEvent.PostSetup, addonName, Arg.Any<IAddonLifecycle.AddonEventDelegate>());
            this.mockAddonLifecycle.Received(1).RegisterListener(AddonEvent.PreUpdate, addonName, Arg.Any<IAddonLifecycle.AddonEventDelegate>());
            this.mockAddonLifecycle.Received(1).RegisterListener(AddonEvent.PreDraw, addonName, Arg.Any<IAddonLifecycle.AddonEventDelegate>());
            this.mockAddonLifecycle.Received(1).RegisterListener(AddonEvent.PreFinalize, addonName, Arg.Any<IAddonLifecycle.AddonEventDelegate>());
        }
    }

    [Fact]
    public void TryTriggerSilentRefresh_HoldsSessionUntilMinDurationBeforeAllowingSynchronizedClose() {
        using var refresher = this.CreateRefresher();
        refresher.MinSessionDuration = TimeSpan.FromSeconds(3);

        var result = refresher.TryTriggerSilentRefresh(true);

        Assert.Equal(SilentRefreshAttemptResult.Started, result);
        Assert.True(refresher.IsRefreshing);
        Assert.False(refresher.CanCompleteRefresh);
        this.mockDriver.Received(1).OpenNativeWindow();

        refresher.NotifyDataSynchronized();
        Assert.True(refresher.IsRefreshing);
        this.mockDriver.DidNotReceive().CloseNativeWindow();

        typeof(CloakedNativeFriendListRefresher)
            .GetField("minCompletionUtc", BindingFlags.NonPublic | BindingFlags.Instance)?
            .SetValue(refresher, DateTime.UtcNow.AddMilliseconds(-1));

        Assert.True(refresher.CanCompleteRefresh);
        refresher.NotifyDataSynchronized();

        Assert.False(refresher.IsRefreshing);
        this.mockDriver.Received(1).CloseNativeWindow();
    }

    [Fact]
    public void OnFrameworkUpdate_RetriesClosingContainer_WhenCloakedSocialAddonRemainsActiveAfterSessionEnds() {
        using var refresher = this.CreateRefresher();
        refresher.MinSessionDuration = TimeSpan.Zero;
        refresher.CloseRetryInterval = TimeSpan.Zero;

        Assert.Equal(SilentRefreshAttemptResult.Started, refresher.TryTriggerSilentRefresh(true));
        refresher.NotifyDataSynchronized();
        this.mockDriver.Received(1).CloseNativeWindow();

        // Simulate "Social" parent container still lingering in closing state
        this.mockDriver.HasActiveCloakedAddons.Returns(true);

        var tickMethod = typeof(CloakedNativeFriendListRefresher).GetMethod("OnFrameworkUpdate", BindingFlags.NonPublic | BindingFlags.Instance);
        tickMethod?.Invoke(refresher, new object[] { this.mockFramework });

        this.mockDriver.Received(2).CloseNativeWindow();
    }

    [Fact]
    public void OpenOrRevealNativeWindow_WhenSilentRefreshIsActive_RevealsCloakedWindowWithoutTogglingClosed() {
        using var refresher = this.CreateRefresher();

        Assert.Equal(SilentRefreshAttemptResult.Started, refresher.TryTriggerSilentRefresh(true));
        this.mockDriver.ClearReceivedCalls();

        refresher.OpenOrRevealNativeWindow();

        Assert.False(refresher.IsRefreshing);
        this.mockDriver.Received(1).RevealCloakedWindow();
        this.mockDriver.DidNotReceive().OpenNativeWindow();
        this.mockDriver.DidNotReceive().CloseNativeWindow();
    }

    [Fact]
    public void TryTriggerSilentRefresh_WhenAnySocialWindowOpen_ReturnsSkippedNativeWindowOpen() {
        this.mockDriver.IsAnySocialWindowVisible().Returns(true);
        using var refresher = this.CreateRefresher();

        var result = refresher.TryTriggerSilentRefresh(true);

        Assert.Equal(SilentRefreshAttemptResult.SkippedNativeWindowOpen, result);
        this.mockDriver.DidNotReceive().OpenNativeWindow();
    }

    [Fact]
    public void TryTriggerSilentRefresh_WhenInDuty_ReturnsDeferredClientBusy() {
        this.mockCondition[ConditionFlag.BoundByDuty].Returns(true);
        using var refresher = this.CreateRefresher();

        var result = refresher.TryTriggerSilentRefresh(false);

        Assert.Equal(SilentRefreshAttemptResult.DeferredClientBusy, result);
        this.mockDriver.DidNotReceive().OpenNativeWindow();
    }
}