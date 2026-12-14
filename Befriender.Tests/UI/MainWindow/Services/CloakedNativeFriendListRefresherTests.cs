namespace Befriender.Tests.UI.MainWindow.Services;

using Befriender.Core.Sources.Friends.Contracts;
using Befriender.UI.MainWindow.Contracts;
using Befriender.UI.MainWindow.Services;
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
    public void TryTriggerSilentRefresh_HoldsSessionUntilMinDurationBeforeAllowingSynchronizedClose() {
        using var refresher = this.CreateRefresher();
        refresher.MinSessionDuration = TimeSpan.FromSeconds(3);

        var result = refresher.TryTriggerSilentRefresh(true);

        Assert.Equal(SilentRefreshAttemptResult.Started, result);
        Assert.True(refresher.IsRefreshing);
        Assert.False(refresher.CanCompleteRefresh);
        this.mockDriver.Received(1).OpenNativeWindow();

        // Premature Stage 1 completion notification must NOT close the window yet
        refresher.NotifyDataSynchronized();
        Assert.True(refresher.IsRefreshing);
        this.mockDriver.DidNotReceive().CloseNativeWindow();

        // Once minimum dwell duration has elapsed, completion closes the window
        refresher.MinSessionDuration = TimeSpan.Zero;
        typeof(CloakedNativeFriendListRefresher)
            .GetField("minCompletionUtc", BindingFlags.NonPublic | BindingFlags.Instance)?
            .SetValue(refresher, DateTime.UtcNow.AddMilliseconds(-1));

        Assert.True(refresher.CanCompleteRefresh);
        refresher.NotifyDataSynchronized();

        Assert.False(refresher.IsRefreshing);
        this.mockDriver.Received(1).CloseNativeWindow();
    }

    [Fact]
    public void TryTriggerSilentRefresh_WhenAnySocialWindowOpen_ReturnsSkippedNativeWindowOpen() {
        this.mockDriver.IsAnySocialWindowVisible().Returns(true);
        using var refresher = this.CreateRefresher();

        var result = refresher.TryTriggerSilentRefresh(true);

        Assert.Equal(SilentRefreshAttemptResult.SkippedNativeWindowOpen, result);
        this.mockDriver.DidNotReceive().OpenNativeWindow();
        this.mockDriver.DidNotReceive().CloseNativeWindow();
    }

    [Fact]
    public void TryTriggerSilentRefresh_WhenInDuty_ReturnsDeferredClientBusy() {
        this.mockCondition[ConditionFlag.BoundByDuty].Returns(true);
        using var refresher = this.CreateRefresher();

        var result = refresher.TryTriggerSilentRefresh(false);

        Assert.Equal(SilentRefreshAttemptResult.DeferredClientBusy, result);
        this.mockDriver.DidNotReceive().OpenNativeWindow();
    }

    [Fact]
    public void TryTriggerSilentRefresh_WithinAutomatedCooldown_ReturnsSkippedCooldown() {
        using var refresher = this.CreateRefresher();
        refresher.MinSessionDuration = TimeSpan.Zero;
        refresher.ManualCooldown = TimeSpan.Zero;
        refresher.AutomatedCooldown = TimeSpan.FromMinutes(1);

        Assert.Equal(SilentRefreshAttemptResult.Started, refresher.TryTriggerSilentRefresh(false));
        refresher.NotifyDataSynchronized();

        Assert.Equal(SilentRefreshAttemptResult.SkippedCooldown, refresher.TryTriggerSilentRefresh(false));
        Assert.Equal(SilentRefreshAttemptResult.Started, refresher.TryTriggerSilentRefresh(true));
    }
}