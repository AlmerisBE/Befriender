namespace Befriender.Tests.Core.Sources.Friends;

using Befriender.Core.Characters.Models;
using Befriender.Core.Sources.Friends;
using Befriender.Core.Sources.Friends.Contracts;
using Dalamud.Plugin.Services;
using NSubstitute;
using System;
using System.Linq;
using System.Reflection;
using Xunit;

public class FriendListSourceTests {
    private IFriendListScanner mockScanner;
    private IFriendListWindowController mockWindowController;
    private IFramework mockFramework;
    private IClientState mockClientState;

    public FriendListSourceTests() {
        this.mockScanner = Substitute.For<IFriendListScanner>();
        this.mockWindowController = Substitute.For<IFriendListWindowController>();
        this.mockFramework = Substitute.For<IFramework>();
        this.mockClientState = Substitute.For<IClientState>();
    }

    private FriendListSource CreateSource() {
        return new FriendListSource(
            this.mockScanner,
            this.mockWindowController,
            this.mockFramework,
            this.mockClientState);
    }

    [Fact]
    public void RequestRefresh_WithUserInitiatedTrue_OpensNativeListNormally_ScansAndClosesAfterDelay() {
        this.mockWindowController.OpenFriendList().Returns(true);
        using var source = this.CreateSource();
        source.ManualOpenDuration = TimeSpan.Zero;

        this.mockScanner.GetEntryCount().Returns(1);
        this.mockScanner.ScanEntries().Returns(new[] {
            new Character { ContentId = 10UL, Name = "CrossWorld Friend", IsOnline = true }
        });

        source.RequestRefresh(true);

        this.mockWindowController.Received(1).OpenFriendList();
        this.mockWindowController.DidNotReceive().CloseFriendList();
        Assert.True(source.IsSyncing);

        var updateMethod = typeof(FriendListSource).BaseType?.GetMethod("OnFrameworkUpdate", BindingFlags.NonPublic | BindingFlags.Instance);
        updateMethod?.Invoke(source, new object[] { this.mockFramework });

        this.mockWindowController.Received(1).CloseFriendList();
        Assert.Single(source.GetCurrentState());
    }

    [Fact]
    public void RequestRefresh_WithUserInitiatedFalse_NeverOpensNativeWindow_AndPreservesLoadedCrossWorldState() {
        using var source = this.CreateSource();
        var refreshMethod = typeof(FriendListSource).BaseType?.GetMethod("RefreshState", BindingFlags.NonPublic | BindingFlags.Instance);

        this.mockScanner.GetEntryCount().Returns(1);
        this.mockScanner.ScanEntries().Returns(new[] {
            new Character { ContentId = 10UL, Name = "CrossWorld Friend", IsOnline = true }
        });
        refreshMethod?.Invoke(source, null);
        this.mockScanner.ClearReceivedCalls();

        // Automated background sync must not open UI nor call destructive RequestServerUpdate when data is already loaded
        source.RequestRefresh(false);

        this.mockWindowController.DidNotReceive().OpenFriendList();
        this.mockScanner.DidNotReceive().RequestServerUpdate();
    }

    [Fact]
    public void ManualToggleTriggered_CancelsPendingAutoCloseTimer() {
        this.mockWindowController.OpenFriendList().Returns(true);
        using var source = this.CreateSource();
        source.ManualOpenDuration = TimeSpan.Zero;

        source.RequestRefresh(true);

        // User clicks the status bar native list button manually before auto-close fires
        this.mockWindowController.ManualToggleTriggered += Raise.Event<Action>();

        var updateMethod = typeof(FriendListSource).BaseType?.GetMethod("OnFrameworkUpdate", BindingFlags.NonPublic | BindingFlags.Instance);
        updateMethod?.Invoke(source, new object[] { this.mockFramework });

        this.mockWindowController.DidNotReceive().CloseFriendList();
    }

    [Fact]
    public void RefreshState_RemovesDepartedFriends_WhenCompleteScanContainsFewerEntries() {
        using var source = this.CreateSource();
        var refreshMethod = typeof(FriendListSource).BaseType?.GetMethod("RefreshState", BindingFlags.NonPublic | BindingFlags.Instance);

        this.mockScanner.GetEntryCount().Returns(2);
        this.mockScanner.ScanEntries().Returns(new[] {
            new Character { ContentId = 10UL, Name = "Friend A" },
            new Character { ContentId = 20UL, Name = "Friend B" }
        });
        refreshMethod?.Invoke(source, null);
        Assert.Equal(2, source.GetCurrentState().Count());

        this.mockScanner.GetEntryCount().Returns(1);
        this.mockScanner.ScanEntries().Returns(new[] {
            new Character { ContentId = 10UL, Name = "Friend A" }
        });
        refreshMethod?.Invoke(source, null);

        var remaining = source.GetCurrentState().ToList();
        Assert.Single(remaining);
        Assert.Equal(10UL, remaining[0].ContentId);
    }
}