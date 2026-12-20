namespace Befriender.Core.Characters.Actions;

using Befriender.Core.Characters.Contracts;
using Befriender.Core.Characters.Models;
using Dalamud.Interface;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using System;

public unsafe class ViewSearchInfoAction : ICharacterAction {
    private static readonly (InfoProxyId ProxyId, uint MaxEntries)[] SearchableProxies = {
        (InfoProxyId.FriendList, 200),
        (InfoProxyId.FreeCompanyMember, 1000)
    };

    public Guid ActionId { get; } = Guid.Parse("A1000000-0000-0000-0000-000000000025");
    public string InternalName => "Action_ViewSearchInfo";
    public FontAwesomeIcon Icon => FontAwesomeIcon.InfoCircle;

    public bool CanExecute(Character character) {
        return !string.IsNullOrEmpty(character.Name) && character.ContentId > 0;
    }

    public void Execute(Character character) {
        if (character.ContentId == 0) return;

        var uiModule = UIModule.Instance();
        if (uiModule == null) return;

        var infoModule = uiModule->GetInfoModule();
        if (infoModule == null) return;

        foreach (var (proxyId, maxEntries) in SearchableProxies) {
            if (TryOpenSearchInfoFromProxy(infoModule, proxyId, maxEntries, character.ContentId)) return;
        }
    }

    private static bool TryOpenSearchInfoFromProxy(InfoModule* infoModule, InfoProxyId proxyId, uint maxEntries, ulong contentId) {
        var proxy = (InfoProxyCommonList*)infoModule->GetInfoProxyById(proxyId);
        if (proxy == null) return false;

        var count = proxy->InfoProxyPageInterface.InfoProxyInterface.GetEntryCount();
        if (count > maxEntries) return false;

        for (uint i = 0; i < count; i++) {
            var entry = proxy->GetEntry(i);
            if (entry != null && entry->ContentId == contentId) {
                var agent = AgentDetail.Instance();
                if (agent != null) agent->OpenForCharacterData(entry);
                return true;
            }
        }

        return false;
    }
}