namespace Befriender.Tests.UI.MainWindow.Services;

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
        this.mockDriver.IsNativeWindowVisible().Returns(false);
        this.mockDriver.ShowAgent().Returns(true);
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
    public void TryTriggerSilentRefresh_WhenIdleAndWindowClosed_OpensAgentAndClosesOnDataSynchronized() {
        using var refresher = this.CreateRefresher();

        bool started = refresher.TryTriggerSilentRefresh(true);

        Assert.True(started);
        Assert.True(refresher.IsRefreshing);
        this.mockDriver.Received(1).ShowAgent();

        refresher.NotifyDataSynchronized();

        Assert.False(refresher.IsRefreshing);
        this.mockDriver.Received(1).HideAgent();
    }

    [Fact]
    public void TryTriggerSilentRefresh_WhenNativeWindowAlreadyOpenByPlayer_ReturnsFalseWithoutTouchingAgent() {
        this.mockDriver.IsNativeWindowVisible().Returns(true);
        using var refresher = this.CreateRefresher();

        bool started = refresher.TryTriggerSilentRefresh(true);

        Assert.False(started);
        Assert.False(refresher.IsRefreshing);
        this.mockDriver.DidNotReceive().ShowAgent();
        this.mockDriver.DidNotReceive().HideAgent();
    }

    [Fact]
    public void TryTriggerSilentRefresh_WhenClientNotIdleOrInDuty_ReturnsFalse() {
        this.mockCondition[ConditionFlag.BoundByDuty].Returns(true);
        using var refresher = this.CreateRefresher();

        bool started = refresher.TryTriggerSilentRefresh(true);

        Assert.False(started);
        this.mockDriver.DidNotReceive().ShowAgent();
    }

    [Fact]
    public void TryTriggerSilentRefresh_EnforcesAutomatedCooldown_WhileAllowingManualOverrideAfterManualCooldown() {
        using var refresher = this.CreateRefresher();
        refresher.ManualCooldown = TimeSpan.Zero;
        refresher.AutomatedCooldown = TimeSpan.FromMinutes(1);

        Assert.True(refresher.TryTriggerSilentRefresh(false));
        refresher.NotifyDataSynchronized();

        // Automated call within 1-minute cooldown is rejected
        Assert.False(refresher.TryTriggerSilentRefresh(false));

        // Explicit user refresh bypasses the 1-minute automated cooldown
        Assert.True(refresher.TryTriggerSilentRefresh(true));
    }

    [Fact]
    public void OnFrameworkUpdate_ClosesAgentAutomatically_WhenMaxDurationExpires() {
        using var refresher = this.CreateRefresher();
        refresher.MaxSessionDuration = TimeSpan.Zero;

        Assert.True(refresher.TryTriggerSilentRefresh(true));

        var tickMethod = typeof(CloakedNativeFriendListRefresher).GetMethod("OnFrameworkUpdate", BindingFlags.NonPublic | BindingFlags.Instance);
        tickMethod?.Invoke(refresher, new object[] { this.mockFramework });

        Assert.False(refresher.IsRefreshing);
        this.mockDriver.Received(1).HideAgent();
    }
}