namespace Befriender.Tests.Core.GameData.Services;

using Befriender.Core.GameData.Services;
using Befriender.Core.Localization.Contracts;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using NSubstitute;
using Xunit;

public class GameDataServiceCrossWorldTests {
    private IDataManager mockDataManager;
    private IObjectTable mockObjectTable;
    private ILocalizationService mockLoc;

    public GameDataServiceCrossWorldTests() {
        this.mockDataManager = Substitute.For<IDataManager>();
        this.mockObjectTable = Substitute.For<IObjectTable>();
        this.mockLoc = Substitute.For<ILocalizationService>();
    }

    private GameDataService CreateService() {
        return new GameDataService(this.mockDataManager, this.mockObjectTable, this.mockLoc);
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(42u)]
    public void GetMapSizeFactor_ReturnsDefault100_WhenMapIdIsZeroOrSheetUnavailable(uint mapId) {
        var service = this.CreateService();

        ushort factor = service.GetMapSizeFactor(mapId);

        Assert.Equal((ushort)100, factor);
    }

    [Fact]
    public void IsCrossWorld_ReturnsFalse_WhenLocalPlayerAndFriendShareSameVisitedWorld() {
        var localPlayer = Substitute.For<IPlayerCharacter>();
        localPlayer.CurrentWorld.Returns(new RowRef<World>(null!, 73));
        this.mockObjectTable.LocalPlayer.Returns(localPlayer);

        var service = this.CreateService();
        ulong stateMask = (ulong)InfoProxyCommonList.CharacterData.OnlineStatus.AnotherWorld;

        bool isCrossWorld = service.IsCrossWorld(currentWorldId: 73, homeWorldId: 80, stateMask: stateMask, locationId: 129);

        Assert.False(isCrossWorld);
    }

    [Fact]
    public void IsCrossWorld_ReturnsTrue_WhenFriendIsOnDifferentVisitedWorldThanLocalPlayer() {
        var localPlayer = Substitute.For<IPlayerCharacter>();
        localPlayer.CurrentWorld.Returns(new RowRef<World>(null!, 73));
        this.mockObjectTable.LocalPlayer.Returns(localPlayer);

        var service = this.CreateService();
        ulong stateMask = (ulong)InfoProxyCommonList.CharacterData.OnlineStatus.AnotherWorld;

        bool isCrossWorld = service.IsCrossWorld(currentWorldId: 79, homeWorldId: 80, stateMask: stateMask, locationId: 0);

        Assert.True(isCrossWorld);
    }

    [Fact]
    public void IsCrossWorld_ReturnsTrue_WhenCurrentWorldIsZeroAndAnotherWorldFlagIsPresent() {
        var localPlayer = Substitute.For<IPlayerCharacter>();
        localPlayer.CurrentWorld.Returns(new RowRef<World>(null!, 80));
        this.mockObjectTable.LocalPlayer.Returns(localPlayer);

        var service = this.CreateService();
        ulong stateMask = (ulong)InfoProxyCommonList.CharacterData.OnlineStatus.AnotherWorld;

        bool isCrossWorld = service.IsCrossWorld(currentWorldId: 0, homeWorldId: 80, stateMask: stateMask, locationId: 0);

        Assert.True(isCrossWorld);
    }
}