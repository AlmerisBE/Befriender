namespace Befriender.Tests.Core.Sources.FreeCompany.Scanners;

using Befriender.Core.GameData.Contracts;
using Befriender.Core.Sources.FreeCompany.Scanners;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using NSubstitute;
using System.Collections.Generic;
using System.Text;
using Xunit;

public unsafe class MemoryFreeCompanyScannerTests {
    private IObjectTable mockObjectTable;
    private ICondition mockCondition;
    private ILocalPlayerContext mockLocalPlayerContext;

    public MemoryFreeCompanyScannerTests() {
        this.mockObjectTable = Substitute.For<IObjectTable>();
        this.mockCondition = Substitute.For<ICondition>();
        this.mockLocalPlayerContext = Substitute.For<ILocalPlayerContext>();
    }

    private MemoryFreeCompanyScanner CreateScanner() {
        return new MemoryFreeCompanyScanner(
            this.mockObjectTable,
            this.mockCondition,
            this.mockLocalPlayerContext);
    }

    private IPlayerCharacter CreateLocalPlayerWithFc(string fcTag = "SCION") {
        var player = Substitute.For<IPlayerCharacter>();
        var payloads = string.IsNullOrEmpty(fcTag)
            ? new List<Payload>()
            : new List<Payload> { new TextPayload(fcTag) };

        player.CompanyTag.Returns(new SeString(payloads));
        return player;
    }

    [Fact]
    public void ParseEntry_WithNullPointer_ReturnsNull() {
        var scanner = this.CreateScanner();

        var result = scanner.ParseEntry(null);

        Assert.Null(result);
    }

    [Fact]
    public void ParseEntry_WithValidCharacterData_MapsAllFieldsCorrectly() {
        var scanner = this.CreateScanner();
        InfoProxyCommonList.CharacterData* entry = stackalloc InfoProxyCommonList.CharacterData[1];
        *entry = default;

        entry->ContentId = 987654321UL;
        entry->HomeWorld = 80;
        entry->CurrentWorld = 33;
        entry->Job = 24;
        entry->Location = 129;
        entry->State = InfoProxyCommonList.CharacterData.OnlineStatus.Online;
        entry->GrandCompany = GrandCompany.Maelstrom;

        Encoding.UTF8.GetBytes("Y'shtola Rhul", entry->Name);
        Encoding.UTF8.GetBytes("SCION", entry->FCTag);

        var character = scanner.ParseEntry(entry);

        Assert.NotNull(character);
        Assert.Equal(987654321UL, character.ContentId);
        Assert.Equal("Y'shtola Rhul", character.Name);
        Assert.Equal(80u, character.HomeWorldId);
        Assert.Equal(33u, character.CurrentWorldId);
        Assert.Equal((byte)24, character.JobId);
        Assert.Equal(129u, character.LocationId);
        Assert.True(character.IsOnline);
        Assert.Equal((ulong)InfoProxyCommonList.CharacterData.OnlineStatus.Online, character.OnlineStateMask);
        Assert.Equal((byte)GrandCompany.Maelstrom, character.GrandCompany);
        Assert.Equal("SCION", character.FcTag);
    }

    [Fact]
    public void CanToggleNativeList_WhenOnHomeWorldWithFreeCompanyAndNoBlockingConditions_ReturnsTrue() {
        var localPlayer = this.CreateLocalPlayerWithFc("SCION");
        this.mockObjectTable.LocalPlayer.Returns(localPlayer);
        this.mockLocalPlayerContext.IsVisitingAnotherWorld().Returns(false);

        var scanner = this.CreateScanner();

        Assert.True(scanner.CanToggleNativeList());
    }

    [Fact]
    public void CanToggleNativeList_WhenVisitingAnotherWorld_ReturnsFalse() {
        var localPlayer = this.CreateLocalPlayerWithFc("SCION");
        this.mockObjectTable.LocalPlayer.Returns(localPlayer);
        this.mockLocalPlayerContext.IsVisitingAnotherWorld().Returns(true);

        var scanner = this.CreateScanner();

        Assert.False(scanner.CanToggleNativeList());
    }

    [Theory]
    [InlineData(ConditionFlag.BetweenAreas)]
    [InlineData(ConditionFlag.BetweenAreas51)]
    [InlineData(ConditionFlag.BoundByDuty)]
    [InlineData(ConditionFlag.BoundByDuty56)]
    [InlineData(ConditionFlag.OccupiedInCutSceneEvent)]
    [InlineData(ConditionFlag.WatchingCutscene)]
    public void CanToggleNativeList_WhenBlockingConditionIsActive_ReturnsFalse(ConditionFlag activeFlag) {
        var localPlayer = this.CreateLocalPlayerWithFc("SCION");
        this.mockObjectTable.LocalPlayer.Returns(localPlayer);
        this.mockLocalPlayerContext.IsVisitingAnotherWorld().Returns(false);
        this.mockCondition[activeFlag].Returns(true);

        var scanner = this.CreateScanner();

        Assert.False(scanner.CanToggleNativeList());
    }

    [Fact]
    public void CanToggleNativeList_WhenPlayerHasNoFreeCompany_ReturnsFalse() {
        var playerWithoutFc = this.CreateLocalPlayerWithFc(string.Empty);
        this.mockObjectTable.LocalPlayer.Returns(playerWithoutFc);
        this.mockLocalPlayerContext.IsVisitingAnotherWorld().Returns(false);

        var scanner = this.CreateScanner();

        Assert.False(scanner.CanToggleNativeList());
    }
}