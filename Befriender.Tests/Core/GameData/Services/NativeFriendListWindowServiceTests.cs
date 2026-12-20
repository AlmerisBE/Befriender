namespace Befriender.Tests.Core.GameData.Services;

using Befriender.Core.GameData.Services;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using NSubstitute;
using System.Collections.Generic;
using System.Reflection;
using Xunit;

public class NativeFriendListWindowServiceTests {
    private sealed class TestableNativeFriendListWindowService : NativeFriendListWindowService {
        public bool FriendListVisible { get; set; }
        public ushort FriendListParentId { get; set; }
        public HashSet<ushort> VisibleAddonIds { get; } = new();
        public HashSet<string> VisibleAddonNames { get; } = new();

        public int MainCommandExecutions { get; private set; }
        public List<ushort> ClosedAddonIds { get; } = new();
        public List<string> ClosedAddonNames { get; } = new();

        public bool SimulateUnfocusedFirstMainCommand { get; set; }

        public TestableNativeFriendListWindowService(
            IGameGui gameGui,
            IClientState clientState,
            ICondition condition,
            IFramework framework)
            : base(gameGui, clientState, condition, framework) {
        }

        protected override bool IsAddonVisibleByName(string addonName, out ushort parentId) {
            parentId = 0;
            if (addonName == "FriendList" && this.FriendListVisible) {
                parentId = this.FriendListParentId;
                return true;
            }

            return this.VisibleAddonNames.Contains(addonName);
        }

        protected override bool TryCloseAddonById(ushort addonId) {
            if (!this.VisibleAddonIds.Remove(addonId)) return false;

            this.ClosedAddonIds.Add(addonId);
            this.FriendListVisible = false;
            return true;
        }

        protected override bool TryCloseAddonByName(string addonName) {
            if (!this.VisibleAddonNames.Remove(addonName)) return false;

            this.ClosedAddonNames.Add(addonName);
            this.FriendListVisible = false;
            return true;
        }

        protected override bool ExecuteNativeMainCommand(uint commandId) {
            this.MainCommandExecutions++;

            if (!this.FriendListVisible) {
                this.FriendListVisible = true;
                return true;
            }

            if (this.SimulateUnfocusedFirstMainCommand) {
                // First execution only brings the native window to focus without closing it
                this.SimulateUnfocusedFirstMainCommand = false;
                return true;
            }

            this.FriendListVisible = false;
            return true;
        }
    }

    private IGameGui mockGameGui;
    private IClientState mockClientState;
    private ICondition mockCondition;
    private IFramework mockFramework;

    public NativeFriendListWindowServiceTests() {
        this.mockGameGui = Substitute.For<IGameGui>();
        this.mockClientState = Substitute.For<IClientState>();
        this.mockCondition = Substitute.For<ICondition>();
        this.mockFramework = Substitute.For<IFramework>();

        this.mockClientState.IsLoggedIn.Returns(true);
    }

    private TestableNativeFriendListWindowService CreateService() {
        return new TestableNativeFriendListWindowService(
            this.mockGameGui,
            this.mockClientState,
            this.mockCondition,
            this.mockFramework);
    }

    [Fact]
    public void ToggleFriendList_WhenClosed_ExecutesMainCommandToOpen() {
        using var service = this.CreateService();
        bool eventFired = false;
        service.ManualToggleTriggered += () => eventFired = true;

        service.ToggleFriendList();

        Assert.True(eventFired);
        Assert.Equal(1, service.MainCommandExecutions);
        Assert.True(service.IsFriendListOpen);
    }

    [Fact]
    public void ToggleFriendList_WhenAlreadyOpenWithParentContainer_ClosesParentContainerDirectly() {
        using var service = this.CreateService();
        service.FriendListVisible = true;
        service.FriendListParentId = 42;
        service.VisibleAddonIds.Add(42);

        service.ToggleFriendList();

        Assert.Single(service.ClosedAddonIds, (ushort)42);
        Assert.Equal(0, service.MainCommandExecutions);
        Assert.False(service.IsFriendListOpen);
    }

    [Fact]
    public void CloseFriendList_WhenFallbackMainCommandOnlyFocusesWindow_RetriesAndClosesAfter15Frames() {
        using var service = this.CreateService();
        service.FriendListVisible = true;
        service.FriendListParentId = 0;
        service.SimulateUnfocusedFirstMainCommand = true;

        service.ToggleFriendList();

        // First command only focused the window; it is still open
        Assert.Equal(1, service.MainCommandExecutions);
        Assert.True(service.IsFriendListOpen);

        var tickMethod = typeof(NativeFriendListWindowService).GetMethod("OnFrameworkUpdate", BindingFlags.NonPublic | BindingFlags.Instance);
        for (int i = 0; i < 15; i++) tickMethod?.Invoke(service, new object[] { this.mockFramework });

        // Watchdog fires second command and closes the window cleanly
        Assert.Equal(2, service.MainCommandExecutions);
        Assert.False(service.IsFriendListOpen);
    }

    [Fact]
    public void OpenFriendList_WhenAlreadyOpen_IsIdempotentAndDoesNotToggleClosed() {
        using var service = this.CreateService();
        service.FriendListVisible = true;

        bool result = service.OpenFriendList();

        Assert.True(result);
        Assert.Equal(0, service.MainCommandExecutions);
        Assert.True(service.IsFriendListOpen);
    }

    [Theory]
    [InlineData(ConditionFlag.BetweenAreas)]
    [InlineData(ConditionFlag.BoundByDuty)]
    [InlineData(ConditionFlag.OccupiedInCutSceneEvent)]
    public void OpenFriendList_WhenBlockedByCondition_ReturnsFalseWithoutExecutingCommand(ConditionFlag flag) {
        this.mockCondition[flag].Returns(true);
        using var service = this.CreateService();

        bool result = service.OpenFriendList();

        Assert.False(result);
        Assert.Equal(0, service.MainCommandExecutions);
    }

    [Theory]
    [InlineData("Social", true)]
    [InlineData("SocialBase", true)]
    [InlineData("PartyFinder", false)]
    [InlineData("RetainerList", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsContainerAddonName_OnlyMatchesSocialContainers(string? addonName, bool expected) {
        Assert.Equal(expected, NativeFriendListWindowService.IsContainerAddonName(addonName));
    }

    [Fact]
    public void CloseFriendList_ClearsTrackedParentAddonId_WhenCloseAttemptFails() {
        using var service = this.CreateService();
        service.FriendListVisible = true;
        service.FriendListParentId = 42;
        service.VisibleAddonNames.Add("Social");

        // Trigger tracking of parentId 42 via IsFriendListOpen
        Assert.True(service.IsFriendListOpen);

        // First CloseFriendList tries stale/unavailable ID 42, clears it, and falls back to Social by name
        service.CloseFriendList();
        Assert.Empty(service.ClosedAddonIds);
        Assert.Single(service.ClosedAddonNames, "Social");

        // Second CloseFriendList must not reuse stale ID 42 even if that ID is later recycled
        service.VisibleAddonIds.Add(42);
        service.FriendListVisible = true;
        service.FriendListParentId = 0;
        service.VisibleAddonNames.Add("Social");

        service.CloseFriendList();
        Assert.Empty(service.ClosedAddonIds);
        Assert.Equal(2, service.ClosedAddonNames.Count);
    }
}