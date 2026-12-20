namespace Befriender.Tests.Core.Characters.Actions;

using Befriender.Core.Characters.Actions;
using Befriender.Core.Characters.Contracts;
using Befriender.Core.Characters.Models;
using Befriender.Core.Characters.Services;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using NSubstitute;
using System;
using Xunit;

public class CharacterActionsTests {
    [Fact]
    public void CharacterActionService_ReturnsOnlyExecutableActions() {
        var allowedAction = Substitute.For<ICharacterAction>();
        allowedAction.CanExecute(Arg.Any<Character>()).Returns(true);

        var deniedAction = Substitute.For<ICharacterAction>();
        deniedAction.CanExecute(Arg.Any<Character>()).Returns(false);

        var service = new CharacterActionService(new[] { allowedAction, deniedAction });
        var available = service.GetAvailableActions(new Character { Name = "Tester", ContentId = 100UL });

        Assert.Single(available, allowedAction);
    }

    [Fact]
    public void DeleteCharacterDataAction_CanExecute_OnlyWhenUntracked_AndRequestsDeletion() {
        var mockRequestService = Substitute.For<IDeleteCharacterDataRequestService>();
        var action = new DeleteCharacterDataAction(mockRequestService);

        var untracked = new Character { Name = "Manual Contact" };
        var tracked = new Character { Name = "Tracked Friend", ContentId = 101UL };
        tracked.ActiveSourceIds.Add(Guid.NewGuid());

        Assert.True(action.CanExecute(untracked));
        Assert.False(action.CanExecute(tracked));

        action.Execute(untracked);
        mockRequestService.Received(1).RequestDeletion(untracked);
    }

    [Fact]
    public void RequestRemoveCharacterAction_CanExecute_WhenTrackedAndNotMarked_AndRequestsRemoval() {
        var mockRequestService = Substitute.For<IRemoveCharacterRequestService>();
        var action = new RequestRemoveCharacterAction(mockRequestService);
        var sourceId = Guid.NewGuid();

        var activeFriend = new Character { Name = "Active Friend", ContentId = 102UL };
        activeFriend.ActiveSourceIds.Add(sourceId);

        var alreadyMarked = new Character { Name = "Marked Friend", ContentId = 103UL, IsMarkedForRemoval = true };
        alreadyMarked.ActiveSourceIds.Add(sourceId);

        var untracked = new Character { Name = "Untracked" };

        Assert.True(action.CanExecute(activeFriend));
        Assert.False(action.CanExecute(alreadyMarked));
        Assert.False(action.CanExecute(untracked));

        action.Execute(activeFriend);
        mockRequestService.Received(1).RequestRemoval(activeFriend);
    }

    [Fact]
    public void UnmarkForRemovalAction_ResetsFlagAndSavesMasterList() {
        var mockRegistry = Substitute.For<ICharacterRegistry>();
        var action = new UnmarkForRemovalAction(mockRegistry);

        var marked = new Character { Name = "Marked", IsMarkedForRemoval = true };
        var unmarked = new Character { Name = "Unmarked", IsMarkedForRemoval = false };

        Assert.True(action.CanExecute(marked));
        Assert.False(action.CanExecute(unmarked));

        action.Execute(marked);

        Assert.False(marked.IsMarkedForRemoval);
        mockRegistry.Received(1).SaveMasterList();
        mockRegistry.Received(1).NotifyDataChanged();
    }

    [Fact]
    public void TrackAndUntrackCharacterActions_ToggleNotificationFlagAndSaveMasterList() {
        var mockRegistry = Substitute.For<ICharacterRegistry>();
        var trackAction = new TrackCharacterAction(mockRegistry);
        var untrackAction = new UntrackCharacterAction(mockRegistry);

        var friend = new Character { Name = "Tracked Friend", ContentId = 104UL, IsTrackedForNotifications = false };
        friend.ActiveSourceIds.Add(Guid.NewGuid());

        Assert.True(trackAction.CanExecute(friend));
        Assert.False(untrackAction.CanExecute(friend));

        trackAction.Execute(friend);
        Assert.True(friend.IsTrackedForNotifications);
        mockRegistry.Received(1).SaveMasterList();

        Assert.False(trackAction.CanExecute(friend));
        Assert.True(untrackAction.CanExecute(friend));

        untrackAction.Execute(friend);
        Assert.False(friend.IsTrackedForNotifications);
        mockRegistry.Received(2).SaveMasterList();
    }

    [Fact]
    public void JoinCharacterAction_CanExecute_RejectsOfflineCrossWorldOrMissingLocalPlayer() {
        var mockObjectTable = Substitute.For<IObjectTable>();
        var mockDataManager = Substitute.For<IDataManager>();
        var mockLog = Substitute.For<IPluginLog>();
        var action = new JoinCharacterAction(mockObjectTable, mockDataManager, mockLog);

        var offlineFriend = new Character { Name = "Offline", IsOnline = false, LocationId = 129, CurrentWorldId = 80 };
        Assert.False(action.CanExecute(offlineFriend));

        var onlineFriend = new Character { Name = "Online", IsOnline = true, LocationId = 129, HomeWorldId = 80, CurrentWorldId = 80 };
        mockObjectTable.LocalPlayer.Returns((IPlayerCharacter?)null);
        Assert.False(action.CanExecute(onlineFriend));

        var localPlayer = Substitute.For<IPlayerCharacter>();
        localPlayer.CurrentWorld.Returns(new RowRef<World>(null!, 33));
        mockObjectTable.LocalPlayer.Returns(localPlayer);

        // Friend is on world 80 while local player is on world 33
        Assert.False(action.CanExecute(onlineFriend));
    }

    [Fact]
    public void ViewPartyFinderListingAction_CanExecute_RequiresOnlineValidContentIdAndRecruitingFlag() {
        var action = new ViewPartyFinderListingAction();
        ulong recruitingMask = (ulong)InfoProxyCommonList.CharacterData.OnlineStatus.RecruitingPartyMembers;

        var recruiting = new Character {
            Name = "PF Leader",
            ContentId = 105UL,
            IsOnline = true,
            OnlineStateMask = recruitingMask
        };

        var missingContentId = new Character {
            Name = "Unhydrated PF",
            ContentId = 0,
            IsOnline = true,
            OnlineStateMask = recruitingMask
        };

        var nonRecruiting = new Character {
            Name = "Normal Online",
            ContentId = 106UL,
            IsOnline = true,
            OnlineStateMask = (ulong)InfoProxyCommonList.CharacterData.OnlineStatus.Online
        };

        Assert.True(action.CanExecute(recruiting));
        Assert.False(action.CanExecute(missingContentId));
        Assert.False(action.CanExecute(nonRecruiting));
    }

    [Fact]
    public void EstateTeleportationAction_CanExecute_RequiresFriendListMembershipValidNameAndContentId() {
        var friendSourceId = Guid.NewGuid();
        var fcSourceId = Guid.NewGuid();

        var friendSource = Substitute.For<ICharacterSource>();
        friendSource.Name.Returns("FriendList");
        friendSource.SourceId.Returns(friendSourceId);

        var fcSource = Substitute.For<ICharacterSource>();
        fcSource.Name.Returns("FreeCompany");
        fcSource.SourceId.Returns(fcSourceId);

        var actionWithSources = new EstateTeleportationAction(new[] { friendSource, fcSource });
        var fallbackAction = new EstateTeleportationAction();

        var validFriend = new Character { Name = "Valid Friend", ContentId = 12345UL };
        validFriend.ActiveSourceIds.Add(friendSourceId);

        var fcOnlyMember = new Character { Name = "FC Member", ContentId = 67890UL };
        fcOnlyMember.ActiveSourceIds.Add(fcSourceId);

        var unhydratedFriend = new Character { Name = "No ContentId", ContentId = 0 };
        unhydratedFriend.ActiveSourceIds.Add(friendSourceId);

        var deletedFriend = new Character { Name = string.Empty, ContentId = 12345UL };
        deletedFriend.ActiveSourceIds.Add(friendSourceId);

        var untrackedContact = new Character { Name = "Manual Contact", ContentId = 12345UL };

        Assert.True(actionWithSources.CanExecute(validFriend));
        Assert.True(fallbackAction.CanExecute(validFriend));

        Assert.False(actionWithSources.CanExecute(fcOnlyMember));
        Assert.False(actionWithSources.CanExecute(unhydratedFriend));
        Assert.False(actionWithSources.CanExecute(deletedFriend));
        Assert.False(actionWithSources.CanExecute(untrackedContact));
    }

    [Fact]
    public void InfoAndInviteActions_CanExecute_EnforceNameAndContentIdRequirements() {
        var mockLog = Substitute.For<IPluginLog>();
        var mockChat = Substitute.For<IChatGui>();
        var mockObjectTable = Substitute.For<IObjectTable>();

        var localPlayer = Substitute.For<IPlayerCharacter>();
        localPlayer.CurrentWorld.Returns(new RowRef<World>(null!, 80));
        mockObjectTable.LocalPlayer.Returns(localPlayer);

        var copyAction = new CopyNameAction(mockChat);
        var plateAction = new ViewAdventurerPlateAction(mockLog);
        var searchAction = new ViewSearchInfoAction();
        var inviteAction = new NativeInviteToPartyAction(mockObjectTable);

        var hydratedCharacter = new Character { Name = "Hydrated", ContentId = 99999UL, HomeWorldId = 80 };
        var sameWorldUnhydrated = new Character { Name = "Local Manual", ContentId = 0, HomeWorldId = 80 };
        var crossWorldUnhydrated = new Character { Name = "Remote Manual", ContentId = 0, HomeWorldId = 73 };
        var deletedCharacter = new Character { Name = string.Empty, ContentId = 99999UL, HomeWorldId = 80 };

        // Fully hydrated character passes all actions
        Assert.True(copyAction.CanExecute(hydratedCharacter));
        Assert.True(plateAction.CanExecute(hydratedCharacter));
        Assert.True(searchAction.CanExecute(hydratedCharacter));
        Assert.True(inviteAction.CanExecute(hydratedCharacter));

        // Unhydrated character (ContentId == 0) can copy name and invite on same world, but cannot open native ContentId agents
        Assert.True(copyAction.CanExecute(sameWorldUnhydrated));
        Assert.True(inviteAction.CanExecute(sameWorldUnhydrated));
        Assert.False(inviteAction.CanExecute(crossWorldUnhydrated));
        Assert.False(plateAction.CanExecute(sameWorldUnhydrated));
        Assert.False(searchAction.CanExecute(sameWorldUnhydrated));

        // Deleted character (empty name) is rejected across all actions
        Assert.False(copyAction.CanExecute(deletedCharacter));
        Assert.False(plateAction.CanExecute(deletedCharacter));
        Assert.False(searchAction.CanExecute(deletedCharacter));
        Assert.False(inviteAction.CanExecute(deletedCharacter));
    }
}