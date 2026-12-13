namespace Befriender.UI.ContextMenu.Services;

using Befriender.Core.Characters.Contracts;
using Befriender.Core.Localization.Contracts;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.Gui.ContextMenu;
using Dalamud.Plugin.Services;
using System;
using System.Linq;

public class ContextMenuService : IDisposable {
    private IContextMenu contextMenu;
    private ICharacterRegistry registry;
    private ILocalizationService loc;
    private IClientState clientState;

    public ContextMenuService(
        IContextMenu contextMenu,
        ICharacterRegistry registry,
        ILocalizationService loc,
        IClientState clientState) {

        this.contextMenu = contextMenu;
        this.registry = registry;
        this.loc = loc;
        this.clientState = clientState;

        this.contextMenu.OnMenuOpened += this.OnMenuOpened;
    }

    private void OnMenuOpened(IMenuOpenedArgs args) {
        if (args.Target is not MenuTargetDefault target) return;

        string name = target.TargetName;
        uint homeWorldId = target.TargetHomeWorld.RowId;
        if (string.IsNullOrWhiteSpace(name) || homeWorldId == 0) return;

        ulong contentId = this.ResolveTargetContentId(target);

        var existing = this.registry.GetAllCharacters().FirstOrDefault(c => c.IsSameIdentity(contentId, name, homeWorldId));

        if (existing == null || !existing.IsActivelyTracked) {
            args.AddMenuItem(new MenuItem {
                Name = this.loc.Translate("Action_AddToBefriender"),
                OnClicked = _ => this.OnAddClicked(contentId, name, homeWorldId)
            });
        }
    }

    private unsafe ulong ResolveTargetContentId(MenuTargetDefault target) {
        if (target.TargetContentId > 0) return target.TargetContentId;

        if (target.TargetObject is IPlayerCharacter pc && pc.Address != nint.Zero) {
            var nativeChar = (FFXIVClientStructs.FFXIV.Client.Game.Character.Character*)pc.Address;
            if (nativeChar != null && nativeChar->ContentId > 0) return nativeChar->ContentId;
        }

        return 0;
    }

    private void OnAddClicked(ulong contentId, string name, uint homeWorldId) {
        uint locationId = this.clientState.TerritoryType;
        this.registry.TryAddManualCharacter(contentId, name, homeWorldId, locationId);
    }

    public void Dispose() {
        this.contextMenu.OnMenuOpened -= this.OnMenuOpened;
    }
}