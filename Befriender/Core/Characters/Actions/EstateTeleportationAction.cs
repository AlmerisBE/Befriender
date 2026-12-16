namespace Befriender.Core.Characters.Actions;

using Befriender.Core.Characters.Contracts;
using Befriender.Core.Characters.Models;
using Dalamud.Interface;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using System;
using System.Collections.Generic;
using System.Linq;

public unsafe class EstateTeleportationAction : ICharacterAction {
    private Guid? friendSourceId;

    public Guid ActionId { get; } = Guid.Parse("A1000000-0000-0000-0000-000000000015");
    public string InternalName => "Action_EstateTeleportation";
    public FontAwesomeIcon Icon => FontAwesomeIcon.HouseUser;

    public EstateTeleportationAction(IEnumerable<ICharacterSource>? sources = null) {
        var friendSource = sources?.FirstOrDefault(s => s.Name == "FriendList");
        if (friendSource != null) this.friendSourceId = friendSource.SourceId;
    }

    public bool CanExecute(Character character) {
        if (string.IsNullOrEmpty(character.Name) || character.ContentId == 0) return false;
        if (this.friendSourceId.HasValue) return character.ActiveSourceIds.Contains(this.friendSourceId.Value);
        return character.IsActivelyTracked;
    }

    public void Execute(Character character) {
        var agent = AgentFriendlist.Instance();
        if (agent != null) agent->OpenFriendEstateTeleportation(character.ContentId);
    }
}