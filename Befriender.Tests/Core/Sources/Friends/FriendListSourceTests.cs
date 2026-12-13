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
    private IFramework mockFramework;
    private IClientState mockClientState;

    public FriendListSourceTests() {
        this.mockScanner = Substitute.For<IFriendListScanner>();
        this.mockFramework = Substitute.For<IFramework>();
        this.mockClientState = Substitute.For<IClientState>();
    }

    private FriendListSource CreateSource() {
        return new FriendListSource(this.mockScanner, this.mockFramework, this.mockClientState);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RequestRefresh_ExecutesSilentServerUpdate_RegardlessOfUserInitiation(bool isUserInitiated) {
        using var source = this.CreateSource();

        source.RequestRefresh(isUserInitiated);

        this.mockScanner.Received(1).RequestServerUpdate();
        Assert.True(source.IsSyncing);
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