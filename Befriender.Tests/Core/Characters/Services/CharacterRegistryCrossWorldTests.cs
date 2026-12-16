namespace Befriender.Tests.Core.Characters.Services;

using Befriender.Core.Characters.Contracts;
using Befriender.Core.Characters.Models;
using Befriender.Core.Characters.Services;
using Befriender.Core.GameData.Contracts;
using Befriender.Core.Migrations.Contracts;
using Dalamud.Plugin.Services;
using NSubstitute;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

public class CharacterRegistryCrossWorldTests {
    private CharacterRegistry CreateRegistry() {
        return new CharacterRegistry(
            Substitute.For<ICharacterStorage>(),
            new List<ICharacterSource>(),
            Substitute.For<IMigrationService>(),
            Substitute.For<ICharacterIdentityService>(),
            Substitute.For<IClientState>(),
            Substitute.For<IFramework>(),
            Substitute.For<IPluginLog>(),
            Substitute.For<ILocalPlayerContext>());
    }

    [Fact]
    public void ProcessSourceUpdate_PreservesOnlineStatusAndLocalZone_WhenFriendIsNearbyOnVisitedServer() {
        using var registry = this.CreateRegistry();

        var friendSource = Substitute.For<ICharacterSource>();
        friendSource.SourceId.Returns(Guid.NewGuid());
        friendSource.Priority.Returns(10);

        // Initial cross-region scan before opening native window reports friend offline with LocationId = 0
        friendSource.GetCurrentState().Returns(new List<Character> {
            new Character { ContentId = 888UL, Name = "NA Travel Companion", HomeWorldId = 80, IsOnline = false }
        });

        registry.RegisterSource(friendSource);
        friendSource.DataUpdated += Raise.Event<Action>();

        var trackedFriend = registry.GetAllCharacters().Single();
        trackedFriend.IsOnline = true;
        trackedFriend.CurrentWorldId = 73;
        trackedFriend.LocationId = 129;
        registry.SetCharacterProximityState(trackedFriend.Id, true);

        // Background source update reports LocationId = 0 or offline, but live proximity keeps them online at LocationId 129
        friendSource.GetCurrentState().Returns(new List<Character> {
            new Character { ContentId = 888UL, Name = "NA Travel Companion", HomeWorldId = 80, CurrentWorldId = 73, LocationId = 0, IsOnline = true }
        });
        friendSource.DataUpdated += Raise.Event<Action>();

        var updated = registry.GetAllCharacters().Single();
        Assert.True(updated.IsOnline);
        Assert.Equal(129u, updated.LocationId);
    }

    [Fact]
    public void ProcessSourceUpdate_ClearsStaleDutyLocation_WhenNonNearbyFriendTravelsToAnotherWorld() {
        using var registry = this.CreateRegistry();

        var friendSource = Substitute.For<ICharacterSource>();
        friendSource.SourceId.Returns(Guid.NewGuid());
        friendSource.Priority.Returns(10);

        friendSource.GetCurrentState().Returns(new List<Character> {
            new Character { ContentId = 777UL, Name = "Traveler", HomeWorldId = 80, CurrentWorldId = 80, LocationId = 1044, IsOnline = true }
        });

        registry.RegisterSource(friendSource);
        friendSource.DataUpdated += Raise.Event<Action>();

        friendSource.GetCurrentState().Returns(new List<Character> {
            new Character { ContentId = 777UL, Name = "Traveler", HomeWorldId = 80, CurrentWorldId = 403, LocationId = 0, IsOnline = true }
        });
        friendSource.DataUpdated += Raise.Event<Action>();

        var updated = registry.GetAllCharacters().Single();
        Assert.Equal(403u, updated.CurrentWorldId);
        Assert.Equal(0u, updated.LocationId);
    }

    [Fact]
    public void ProcessSourceUpdate_SelectsOnlineStateMaskFromHighestPriorityOnlineSource() {
        using var registry = this.CreateRegistry();

        var fcSource = Substitute.For<ICharacterSource>();
        fcSource.SourceId.Returns(Guid.NewGuid());
        fcSource.Priority.Returns(5);

        var friendSource = Substitute.For<ICharacterSource>();
        friendSource.SourceId.Returns(Guid.NewGuid());
        friendSource.Priority.Returns(10);

        friendSource.GetCurrentState().Returns(new List<Character> {
            new Character { ContentId = 999UL, Name = "Shared Member", HomeWorldId = 80, IsOnline = true, OnlineStateMask = 64UL }
        });
        fcSource.GetCurrentState().Returns(new List<Character> {
            new Character { ContentId = 999UL, Name = "Shared Member", HomeWorldId = 80, IsOnline = true, OnlineStateMask = 2UL }
        });

        registry.RegisterSource(friendSource);
        registry.RegisterSource(fcSource);

        friendSource.DataUpdated += Raise.Event<Action>();
        fcSource.DataUpdated += Raise.Event<Action>();

        var updated = registry.GetAllCharacters().Single();
        Assert.True(updated.IsOnline);
        Assert.Equal(64UL, updated.OnlineStateMask);
    }
}