namespace Befriender.Tests.Core.Proximity.Services;

using Befriender.Core.Characters.Contracts;
using Befriender.Core.Characters.Models;
using Befriender.Core.Configuration.Contracts;
using Befriender.Core.Configuration.Models;
using Befriender.Core.GameData.Contracts;
using Befriender.Core.Localization.Contracts;
using Befriender.Core.Proximity.Services;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Plugin.Services;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using NSubstitute;
using System;
using System.Collections.Generic;
using System.Reflection;
using Xunit;

public class ProximityServiceTests {
    private ICharacterRegistry mockRegistry;
    private IObjectTable mockObjectTable;
    private IClientState mockClientState;
    private IConfigurationService mockConfigService;
    private INotificationManager mockNotificationManager;
    private ILocalizationService mockLoc;
    private IFramework mockFramework;
    private IGameDataService mockGameDataService;

    public ProximityServiceTests() {
        this.mockRegistry = Substitute.For<ICharacterRegistry>();
        this.mockObjectTable = Substitute.For<IObjectTable>();
        this.mockClientState = Substitute.For<IClientState>();
        this.mockConfigService = Substitute.For<IConfigurationService>();
        this.mockNotificationManager = Substitute.For<INotificationManager>();
        this.mockLoc = Substitute.For<ILocalizationService>();
        this.mockFramework = Substitute.For<IFramework>();
        this.mockGameDataService = Substitute.For<IGameDataService>();

        this.mockConfigService.GetConfig().Returns(new PluginConfiguration { EnableProximityDetection = true });
        this.mockGameDataService.IsStandardTerritory(Arg.Any<uint>()).Returns(true);
    }

    private ProximityService CreateService() {
        return new ProximityService(
            this.mockRegistry,
            this.mockObjectTable,
            this.mockClientState,
            this.mockConfigService,
            this.mockNotificationManager,
            this.mockLoc,
            this.mockFramework,
            this.mockGameDataService);
    }

    [Fact]
    public void OnFrameworkUpdate_DetectsNearbyContactByGuid_AndMarksUntrackedOfflineOnDeparture() {
        var manualContact = new Character {
            Id = Guid.NewGuid(),
            Name = "Manual Contact",
            HomeWorldId = 80,
            IsOnline = false
        };

        this.mockRegistry.GetAllCharacters().Returns(new List<Character> { manualContact });
        this.mockRegistry.GetCharacterById(manualContact.Id).Returns(manualContact);

        var localPlayer = Substitute.For<IPlayerCharacter>();
        localPlayer.Address.Returns(1);
        this.mockObjectTable.LocalPlayer.Returns(localPlayer);

        var nearbyPlayer = Substitute.For<IPlayerCharacter>();
        nearbyPlayer.Address.Returns(2);
        nearbyPlayer.Name.Returns(new SeString().Append("Manual Contact"));
        nearbyPlayer.HomeWorld.Returns(new RowRef<World>(null!, 80));

        this.mockObjectTable.Length.Returns(2);
        this.mockObjectTable[0].Returns(localPlayer);
        this.mockObjectTable[1].Returns(nearbyPlayer);

        using var service = this.CreateService();
        var updateMethod = typeof(ProximityService).GetMethod("OnFrameworkUpdate", BindingFlags.NonPublic | BindingFlags.Instance);
        var lastScanField = typeof(ProximityService).GetField("lastScanTime", BindingFlags.NonPublic | BindingFlags.Instance);

        // Act 1: Contact enters proximity
        updateMethod?.Invoke(service, new object[] { this.mockFramework });

        Assert.True(service.IsCharacterNearby(manualContact.Id));
        Assert.Contains(manualContact.Id, service.GetNearbyCharacterIds());
        Assert.True(manualContact.IsOnline);

        // Act 2: Contact leaves proximity
        this.mockObjectTable[1].Returns((IPlayerCharacter?)null);
        lastScanField?.SetValue(service, DateTime.MinValue);
        updateMethod?.Invoke(service, new object[] { this.mockFramework });

        Assert.False(service.IsCharacterNearby(manualContact.Id));
        Assert.False(manualContact.IsOnline);
    }
}