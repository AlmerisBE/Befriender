namespace Befriender.Tests.Core.Characters.Services;

using Befriender.Core.GameData.Contracts;
using Dalamud.Plugin.Services;
using global::Befriender.Core.Characters.Contracts;
using global::Befriender.Core.Characters.Models;
using global::Befriender.Core.Characters.Services;
using global::Befriender.Core.Migrations.Contracts;
using NSubstitute;
using System;
using System.Collections.Generic;
using Xunit;

public class CharacterRegistryTests {
    private ICharacterStorage mockStorage;
    private IMigrationService mockMigration;
    private ICharacterIdentityService mockIdentity;
    private IClientState mockClientState;
    private IFramework mockFramework;
    private IPluginLog mockPluginLog;
    private ILocalPlayerContext mockLocalPlayerContext = Substitute.For<ILocalPlayerContext>();

    public CharacterRegistryTests() {
        this.mockStorage = Substitute.For<ICharacterStorage>();
        this.mockMigration = Substitute.For<IMigrationService>();
        this.mockIdentity = Substitute.For<ICharacterIdentityService>();
        this.mockClientState = Substitute.For<IClientState>();
        this.mockFramework = Substitute.For<IFramework>();
        this.mockPluginLog = Substitute.For<IPluginLog>();
        this.mockLocalPlayerContext = Substitute.For<ILocalPlayerContext>();
    }

    private CharacterRegistry CreateRegistry() {
        return new CharacterRegistry(
            this.mockStorage,
            Array.Empty<ICharacterSource>(),
            this.mockMigration,
            this.mockIdentity,
            this.mockClientState,
            this.mockFramework,
            this.mockPluginLog,
            this.mockLocalPlayerContext);
    }

    [Fact]
    public void ProcessSourceUpdate_AddsNewCharacterAndLinksSourceId() {
        var registry = this.CreateRegistry();
        var mockSource = Substitute.For<ICharacterSource>();
        var sourceId = Guid.NewGuid();
        mockSource.SourceId.Returns(sourceId);

        var incomingChar = new Character { ContentId = 1, Name = "Alice", HomeWorldId = 33 };
        mockSource.GetCurrentState().Returns(new List<Character> { incomingChar });

        registry.RegisterSource(mockSource);
        mockSource.DataUpdated += Raise.Event<Action>();

        var allChars = registry.GetAllCharacters();
        Assert.Single(allChars);
        Assert.Contains(sourceId, allChars[0].ActiveSourceIds);
        Assert.True(allChars[0].IsActivelyTracked);
    }

    [Fact]
    public void ProcessSourceUpdate_RemovesSourceIdFromMissingCharacters() {
        var registry = this.CreateRegistry();
        registry.LoadMasterList("TestAccount");

        var mockSource = Substitute.For<ICharacterSource>();
        var sourceId = Guid.NewGuid();
        mockSource.SourceId.Returns(sourceId);

        var incomingChar = new Character { ContentId = 1, Name = "Alice", HomeWorldId = 33 };
        mockSource.GetCurrentState().Returns(new List<Character> { incomingChar });

        registry.RegisterSource(mockSource);
        mockSource.DataUpdated += Raise.Event<Action>();

        mockSource.GetCurrentState().Returns(new List<Character>());
        mockSource.DataUpdated += Raise.Event<Action>();

        var allChars = registry.GetAllCharacters();
        Assert.Single(allChars);
        Assert.Empty(allChars[0].ActiveSourceIds);
        Assert.False(allChars[0].IsActivelyTracked);
    }

    [Fact]
    public void OnFrameworkUpdate_InitializesRegistryWhenPlayerIsAvailable() {
        var registry = this.CreateRegistry();

        this.mockClientState.IsLoggedIn.Returns(true);
        this.mockIdentity.GetCurrentCharacterId().Returns("TestAccount_33");

        this.mockFramework.Update += Raise.Event<IFramework.OnUpdateDelegate>(this.mockFramework);

        this.mockMigration.Received(1).RunMigrations("TestAccount_33");
        this.mockStorage.Received(1).Load("MasterCharacterList", "TestAccount_33");
    }

    [Fact]
    public void RequestManualRefresh_InvokesRefreshOnAllRegisteredSources() {
        var registry = this.CreateRegistry();
        var mockSource = Substitute.For<ICharacterSource>();
        mockSource.SourceId.Returns(Guid.NewGuid());

        registry.RegisterSource(mockSource);
        registry.RequestRefresh(true);

        mockSource.Received(1).RequestRefresh(true);
    }

    [Fact]
    public void ProcessSourceUpdate_DoesNotOverwriteValidLocationWithZero() {
        var registry = this.CreateRegistry();
        var mockSource = Substitute.For<ICharacterSource>();
        mockSource.SourceId.Returns(Guid.NewGuid());

        var initialChar = new Character { ContentId = 1, Name = "Alice", HomeWorldId = 33, LocationId = 129 };
        mockSource.GetCurrentState().Returns(new List<Character> { initialChar });
        registry.RegisterSource(mockSource);
        mockSource.DataUpdated += Raise.Event<Action>();

        var incomingChar = new Character { ContentId = 1, Name = "Alice", HomeWorldId = 33, LocationId = 0 };
        mockSource.GetCurrentState().Returns(new List<Character> { incomingChar });
        mockSource.DataUpdated += Raise.Event<Action>();

        var allChars = registry.GetAllCharacters();
        Assert.Single(allChars);
        Assert.Equal(129u, allChars[0].LocationId);
    }

    [Fact]
    public void ProcessSourceUpdate_RetainsSourceId_WhenIncomingCharacterLacksContentId() {
        // Arrange
        var registry = this.CreateRegistry();

        var mockPrimarySource = Substitute.For<ICharacterSource>();
        mockPrimarySource.SourceId.Returns(Guid.NewGuid());

        var mockProximitySource = Substitute.For<ICharacterSource>();
        var proximityGuid = Guid.Parse("51000000-0000-0000-0000-000000000003");
        mockProximitySource.SourceId.Returns(proximityGuid);

        var primaryChar = new Character { ContentId = 12345, Name = "Alice", HomeWorldId = 33 };
        mockPrimarySource.GetCurrentState().Returns(new List<Character> { primaryChar });
        registry.RegisterSource(mockPrimarySource);
        mockPrimarySource.DataUpdated += Raise.Event<Action>();

        registry.RegisterSource(mockProximitySource);

        // Act
        var proxChar = new Character { ContentId = 0, Name = "Alice", HomeWorldId = 33 };
        mockProximitySource.GetCurrentState().Returns(new List<Character> { proxChar });
        mockProximitySource.DataUpdated += Raise.Event<Action>();

        // Assert
        var allChars = registry.GetAllCharacters();
        Assert.Single(allChars);

        var resolvedChar = allChars[0];
        Assert.Equal(12345ul, resolvedChar.ContentId);

        Assert.Contains(proximityGuid, resolvedChar.ActiveSourceIds);
    }

    [Fact]
    public void TryAddManualCharacter_CreatesUntrackedCharacterAndSaves() {
        var registry = this.CreateRegistry();
        registry.LoadMasterList("TestAccount_33");

        // Simple and elegant mocking of the local player state
        this.mockLocalPlayerContext.GetLocalContentId().Returns(999ul);

        bool result = registry.TryAddManualCharacter(123456, "Manual Friend", 33, 129);

        Assert.True(result);
        var chars = registry.GetAllCharacters();

        var manualChar = chars.FirstOrDefault(c => c.Name == "Manual Friend");

        Assert.NotNull(manualChar);
        Assert.Equal(123456ul, manualChar.ContentId);
        Assert.Equal(129u, manualChar.AddedLocationId);
        Assert.Contains(999ul, manualChar.AssociatedLocalPlayerIds);
        Assert.False(manualChar.IsActivelyTracked);

        this.mockStorage.Received().Save("MasterCharacterList", "TestAccount_33", Arg.Any<IEnumerable<Character>>());
    }

    [Fact]
    public void RemoveCharacter_UnlinksCurrentPlayer_AndDeletes_IfNoAssociationsLeft() {
        var registry = this.CreateRegistry();

        // Initialize the registry's currentAccountIdentity so SaveMasterList() doesn't silently abort
        registry.LoadMasterList("TestAccount_33");
        this.mockLocalPlayerContext.GetLocalContentId().Returns(12345ul);
        registry.TryAddManualCharacter(999, "To Delete", 33, 0);

        var chars = registry.GetAllCharacters();
        var targetId = chars[0].Id;

        // Clear the mock history to ignore the Save() call triggered by TryAddManualCharacter
        this.mockStorage.ClearReceivedCalls();

        registry.RemoveCharacter(targetId);

        Assert.Empty(registry.GetAllCharacters());
        this.mockStorage.Received(1).Save("MasterCharacterList", "TestAccount_33", Arg.Any<IEnumerable<Character>>());
    }

    [Fact]
    public void RemoveCharacter_UnlinksCurrentPlayer_ButKeepsCharacter_IfOtherAssociationsExist() {
        var registry = this.CreateRegistry();

        // Initialize the registry's currentAccountIdentity
        registry.LoadMasterList("TestAccount_33");
        this.mockLocalPlayerContext.GetLocalContentId().Returns(12345ul);
        registry.TryAddManualCharacter(999, "Shared Contact", 33, 0);

        var chars = registry.GetAllCharacters();
        var targetChar = chars[0];
        targetChar.AssociatedLocalPlayerIds.Add(67890ul); // Simulate another character linked to it

        // Clear the mock history to ignore the Save() call triggered by TryAddManualCharacter
        this.mockStorage.ClearReceivedCalls();

        registry.RemoveCharacter(targetChar.Id);

        var remainingChars = registry.GetAllCharacters();
        Assert.Single(remainingChars);
        Assert.DoesNotContain(12345ul, remainingChars[0].AssociatedLocalPlayerIds);
        Assert.Contains(67890ul, remainingChars[0].AssociatedLocalPlayerIds);

        this.mockStorage.Received(1).Save("MasterCharacterList", "TestAccount_33", Arg.Any<IEnumerable<Character>>());
    }

    [Fact]
    public void ProcessSourceUpdate_FiresCharacterLoggedOn_OnlyOnTrueOfflineToOnlineTransition() {
        // Arrange
        var mockStorage = Substitute.For<ICharacterStorage>();
        var mockIdentityService = Substitute.For<ICharacterIdentityService>();
        var mockClientState = Substitute.For<IClientState>();
        var mockLocalPlayerContext = Substitute.For<ILocalPlayerContext>();

        var sourceId = Guid.NewGuid();
        var mockSource = Substitute.For<ICharacterSource>();
        mockSource.SourceId.Returns(sourceId);

        var registry = new CharacterRegistry(
            mockStorage,
            new List<ICharacterSource> { mockSource },
            Substitute.For<IMigrationService>(),
            mockIdentityService,
            mockClientState,
            Substitute.For<IFramework>(),
            Substitute.For<IPluginLog>(),
            mockLocalPlayerContext
        );

        var existingCharacter = new Character {
            Id = Guid.NewGuid(),
            Name = "Flapping Contact",
            HomeWorldId = 33,
            IsOnline = true // Already online before the update
        };

        mockStorage.Load("MasterCharacterList", "TestAccount").Returns(new List<Character> { existingCharacter });
        registry.LoadMasterList("TestAccount");

        int notificationCount = 0;
        registry.CharacterLoggedOn += (c) => notificationCount++;

        // Act - The source updates and reports the character is STILL online
        var incomingState = new List<Character> {
            new Character { Name = "Flapping Contact", HomeWorldId = 33, IsOnline = true }
        };
        mockSource.GetCurrentState().Returns(incomingState);

        // Manually trigger the private ProcessSourceUpdate by invoking the event
        // Note: In a real test suite, you might expose a testable hook or rely on the Action trigger
        mockSource.DataUpdated += Raise.Event<Action>();

        // Assert - The notification should NOT fire because they were already online
        Assert.Equal(0, notificationCount);
    }

    [Fact]
    public void ProcessSourceUpdate_IgnoresOfflineStatus_FromLowerPrioritySource() {
        // Arrange
        var mockStorage = Substitute.For<ICharacterStorage>();
        var mockMigrationService = Substitute.For<IMigrationService>();
        var mockIdentityService = Substitute.For<ICharacterIdentityService>();
        var mockClientState = Substitute.For<IClientState>();
        var mockFramework = Substitute.For<IFramework>();
        var mockPluginLog = Substitute.For<IPluginLog>();
        var mockLocalPlayerContext = Substitute.For<ILocalPlayerContext>();

        using var registry = new CharacterRegistry(
            mockStorage,
            new List<ICharacterSource>(),
            mockMigrationService,
            mockIdentityService,
            mockClientState,
            mockFramework,
            mockPluginLog,
            mockLocalPlayerContext
        );

        var mockAuthoritativeSource = Substitute.For<ICharacterSource>();
        mockAuthoritativeSource.SourceId.Returns(Guid.NewGuid());
        mockAuthoritativeSource.Priority.Returns(10);

        var mockLowerPrioritySource = Substitute.For<ICharacterSource>();
        mockLowerPrioritySource.SourceId.Returns(Guid.NewGuid());
        mockLowerPrioritySource.Priority.Returns(5);

        var sharedContentId = 123456ul;

        // Act 1: Authoritative source sets character to ONLINE
        mockAuthoritativeSource.GetCurrentState().Returns(new List<Character> {
            new Character { ContentId = sharedContentId, Name = "Shared Char", HomeWorldId = 1, IsOnline = true }
        });

        registry.RegisterSource(mockAuthoritativeSource);
        mockAuthoritativeSource.DataUpdated += Raise.Event<Action>();

        // Assert 1: Character is online
        var character = registry.GetAllCharacters().First(c => c.ContentId == sharedContentId);
        Assert.True(character.IsOnline);

        // Act 2: Lower priority source reports the character as OFFLINE
        mockLowerPrioritySource.GetCurrentState().Returns(new List<Character> {
            new Character { ContentId = sharedContentId, Name = "Shared Char", HomeWorldId = 1, IsOnline = false }
        });

        registry.RegisterSource(mockLowerPrioritySource);
        mockLowerPrioritySource.DataUpdated += Raise.Event<Action>();

        // Assert 2: Character must REMAIN online because the offline claim came from a lower priority source
        character = registry.GetAllCharacters().First(c => c.ContentId == sharedContentId);
        Assert.True(character.IsOnline);
    }

    [Fact]
    public void ProcessSourceUpdate_MaintainsOnlineState_WhenAnySourceReportsOnline() {
        // Arrange
        var mockStorage = Substitute.For<ICharacterStorage>();
        var mockMigrationService = Substitute.For<IMigrationService>();
        var mockIdentityService = Substitute.For<ICharacterIdentityService>();
        var mockClientState = Substitute.For<IClientState>();
        var mockFramework = Substitute.For<IFramework>();
        var mockPluginLog = Substitute.For<IPluginLog>();
        var mockLocalPlayerContext = Substitute.For<ILocalPlayerContext>();

        using var registry = new CharacterRegistry(
            mockStorage,
            new List<ICharacterSource>(),
            mockMigrationService,
            mockIdentityService,
            mockClientState,
            mockFramework,
            mockPluginLog,
            mockLocalPlayerContext
        );

        var mockSourceA = Substitute.For<ICharacterSource>();
        mockSourceA.SourceId.Returns(Guid.NewGuid());
        mockSourceA.Priority.Returns(10);

        var mockSourceB = Substitute.For<ICharacterSource>();
        mockSourceB.SourceId.Returns(Guid.NewGuid());
        mockSourceB.Priority.Returns(5);

        var sharedContentId = 123456ul;

        // Act 1: Source A (FriendList) reports Online
        mockSourceA.GetCurrentState().Returns(new List<Character> {
            new Character { ContentId = sharedContentId, Name = "Shared Char", HomeWorldId = 1, IsOnline = true }
        });

        registry.RegisterSource(mockSourceA);
        mockSourceA.DataUpdated += Raise.Event<Action>();

        // Act 2: Source B (FreeCompany background sync) reports Offline
        mockSourceB.GetCurrentState().Returns(new List<Character> {
            new Character { ContentId = sharedContentId, Name = "Shared Char", HomeWorldId = 1, IsOnline = false }
        });

        registry.RegisterSource(mockSourceB);
        mockSourceB.DataUpdated += Raise.Event<Action>();

        // Assert: Character must remain online globally because Source A still tracks them as online
        var character = registry.GetAllCharacters().First(c => c.ContentId == sharedContentId);
        Assert.True(character.IsOnline);
    }

    [Fact]
    public void ProcessSourceUpdate_IgnoresEmptyName_FromIncomingSourceData() {
        // Arrange
        var mockStorage = Substitute.For<ICharacterStorage>();
        var mockMigrationService = Substitute.For<IMigrationService>();
        var mockIdentityService = Substitute.For<ICharacterIdentityService>();
        var mockClientState = Substitute.For<IClientState>();
        var mockFramework = Substitute.For<IFramework>();
        var mockPluginLog = Substitute.For<IPluginLog>();
        var mockLocalPlayerContext = Substitute.For<ILocalPlayerContext>();

        using var registry = new CharacterRegistry(
            mockStorage,
            new List<ICharacterSource>(),
            mockMigrationService,
            mockIdentityService,
            mockClientState,
            mockFramework,
            mockPluginLog,
            mockLocalPlayerContext
        );

        var mockSource = Substitute.For<ICharacterSource>();
        mockSource.SourceId.Returns(Guid.NewGuid());
        mockSource.Priority.Returns(10);

        var sharedContentId = 123456ul;
        var validName = "Valid Name";

        // Act 1: Initial valid data populates the registry
        mockSource.GetCurrentState().Returns(new List<Character> {
            new Character { ContentId = sharedContentId, Name = validName, HomeWorldId = 1, IsOnline = true }
        });

        registry.RegisterSource(mockSource);
        mockSource.DataUpdated += Raise.Event<Action>();

        // Assert 1
        var character = registry.GetAllCharacters().First(c => c.ContentId == sharedContentId);
        Assert.Equal(validName, character.Name);

        // Act 2: Transient empty name arrives from the memory scanner
        mockSource.GetCurrentState().Returns(new List<Character> {
            new Character { ContentId = sharedContentId, Name = "", HomeWorldId = 1, IsOnline = true }
        });

        mockSource.DataUpdated += Raise.Event<Action>();

        // Assert 2: The registry must reject the empty string and preserve the valid name
        character = registry.GetAllCharacters().First(c => c.ContentId == sharedContentId);
        Assert.Equal(validName, character.Name);
    }

    [Fact]
    public void ProcessSourceUpdate_ClearsStaleDutyLocation_WhenAuthoritativeSourceReportsCrossWorldZeroLocation() {
        using var registry = new CharacterRegistry(
            Substitute.For<ICharacterStorage>(),
            new List<ICharacterSource>(),
            Substitute.For<IMigrationService>(),
            Substitute.For<ICharacterIdentityService>(),
            Substitute.For<IClientState>(),
            Substitute.For<IFramework>(),
            Substitute.For<IPluginLog>(),
            Substitute.For<ILocalPlayerContext>());

        var friendSource = Substitute.For<ICharacterSource>();
        friendSource.SourceId.Returns(Guid.NewGuid());
        friendSource.Priority.Returns(10);

        // Friend initially in a local duty (LocationId 1044 on World 80)
        friendSource.GetCurrentState().Returns(new List<Character> {
            new Character { ContentId = 777UL, Name = "Traveler", HomeWorldId = 80, CurrentWorldId = 80, LocationId = 1044, IsOnline = true }
        });

        registry.RegisterSource(friendSource);
        friendSource.DataUpdated += Raise.Event<Action>();

        // Friend leaves duty and travels to World 403 (cross-world proxy reports LocationId = 0)
        friendSource.GetCurrentState().Returns(new List<Character> {
            new Character { ContentId = 777UL, Name = "Traveler", HomeWorldId = 80, CurrentWorldId = 403, LocationId = 0, IsOnline = true }
        });
        friendSource.DataUpdated += Raise.Event<Action>();

        var updated = registry.GetAllCharacters().Single();
        Assert.Equal(403u, updated.CurrentWorldId);
        Assert.Equal(0u, updated.LocationId);
    }

    [Fact]
    public void ProcessSourceUpdate_PreservesOnlineStatus_WhenTrackedFriendIsPhysicallyNearbyOnVisitedDataCenter() {
        using var registry = new CharacterRegistry(
            Substitute.For<ICharacterStorage>(),
            new List<ICharacterSource>(),
            Substitute.For<IMigrationService>(),
            Substitute.For<ICharacterIdentityService>(),
            Substitute.For<IClientState>(),
            Substitute.For<IFramework>(),
            Substitute.For<IPluginLog>(),
            Substitute.For<ILocalPlayerContext>());

        var friendSource = Substitute.For<ICharacterSource>();
        friendSource.SourceId.Returns(Guid.NewGuid());
        friendSource.Priority.Returns(10);

        friendSource.GetCurrentState().Returns(new List<Character> {
            new Character { ContentId = 888UL, Name = "NA Travel Companion", HomeWorldId = 71, IsOnline = false }
        });

        registry.RegisterSource(friendSource);
        friendSource.DataUpdated += Raise.Event<Action>();

        var trackedFriend = registry.GetAllCharacters().Single();
        registry.SetCharacterProximityState(trackedFriend.Id, true);

        // Background source update reports offline, but live proximity keeps them online
        friendSource.DataUpdated += Raise.Event<Action>();

        Assert.True(registry.GetAllCharacters().Single().IsOnline);
    }
}