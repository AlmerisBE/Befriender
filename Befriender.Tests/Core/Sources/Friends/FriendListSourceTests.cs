namespace Befriender.Tests.Core.Sources.Friends;

using Befriender.Core.Characters.Models;
using Befriender.Core.Sources.Friends;
using Befriender.Core.Sources.Friends.Contracts;
using Dalamud.Plugin.Services;
using NSubstitute;
using System.Linq;
using System.Reflection;
using Xunit;

public class FriendListSourceTests {
    private IFriendListScanner mockScanner;
    private INativeFriendListRefresher mockNativeRefresher;
    private IFramework mockFramework;
    private IClientState mockClientState;

    public FriendListSourceTests() {
        this.mockScanner = Substitute.For<IFriendListScanner>();
        this.mockNativeRefresher = Substitute.For<INativeFriendListRefresher>();
        this.mockFramework = Substitute.For<IFramework>();
        this.mockClientState = Substitute.For<IClientState>();
    }

    private FriendListSource CreateSource() {
        return new FriendListSource(
            this.mockScanner,
            this.mockNativeRefresher,
            this.mockFramework,
            this.mockClientState);
    }

    [Fact]
    public void RequestRefresh_WhenSilentNativeRefreshSucceeds_SkipsFallbackProxyRequest() {
        this.mockNativeRefresher.TryTriggerSilentRefresh(true).Returns(true);
        using var source = this.CreateSource();

        source.RequestRefresh(true);

        this.mockNativeRefresher.Received(1).TryTriggerSilentRefresh(true);
        this.mockScanner.DidNotReceive().RequestServerUpdate();
        Assert.True(source.IsSyncing);
    }

    [Fact]
    public void RequestRefresh_WhenSilentNativeRefreshDeclined_FallsBackToSilentProxyServerUpdate() {
        this.mockNativeRefresher.TryTriggerSilentRefresh(false).Returns(false);
        using var source = this.CreateSource();

        source.RequestRefresh(false);

        this.mockNativeRefresher.Received(1).TryTriggerSilentRefresh(false);
        this.mockScanner.Received(1).RequestServerUpdate();
    }

    [Fact]
    public void RefreshState_NotifiesNativeRefresherAndRemovesDepartedFriends() {
        using var source = this.CreateSource();
        var refreshMethod = typeof(FriendListSource).BaseType?.GetMethod("RefreshState", BindingFlags.NonPublic | BindingFlags.Instance);

        this.mockScanner.GetEntryCount().Returns(2);
        this.mockScanner.ScanEntries().Returns(new[] {
            new Character { ContentId = 10UL, Name = "Friend A" },
            new Character { ContentId = 20UL, Name = "Friend B" }
        });
        refreshMethod?.Invoke(source, null);

        this.mockNativeRefresher.Received(1).NotifyDataSynchronized();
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