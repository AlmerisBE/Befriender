namespace Befriender.Core.Sources.FreeCompany.Scanners;

using Befriender.Core.GameData.Contracts;
using Befriender.Core.Sources.Common.Scanners;
using Befriender.Core.Sources.FreeCompany.Contracts;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Info;

public unsafe class MemoryFreeCompanyScanner : AbstractInfoProxyScanner, IFreeCompanyScanner {
    private const uint FreeCompanyMainCommandId = 27;

    private IObjectTable objectTable;
    private ICondition condition;
    private ILocalPlayerContext localPlayerContext;

    protected override InfoProxyId ProxyId => InfoProxyId.FreeCompanyMember;
    protected override uint MaxValidEntries => 1000;

    public MemoryFreeCompanyScanner(IObjectTable objectTable, ICondition condition, ILocalPlayerContext localPlayerContext) {
        this.objectTable = objectTable;
        this.condition = condition;
        this.localPlayerContext = localPlayerContext;
    }

    public override void RequestServerUpdate() {
        // Free Company proxies are inactive while visiting another World or Data Center
        if (this.localPlayerContext.IsVisitingAnotherWorld()) return;

        var uiModule = UIModule.Instance();
        if (uiModule == null) return;

        var infoModule = uiModule->GetInfoModule();
        if (infoModule == null) return;

        var fcProfileProxy = infoModule->GetInfoProxyById(InfoProxyId.FreeCompany);
        if (fcProfileProxy != null) fcProfileProxy->RequestData();

        base.RequestServerUpdate();
    }

    public bool CanToggleNativeList() {
        if (this.localPlayerContext.IsVisitingAnotherWorld()) return false;
        if (this.condition[ConditionFlag.BetweenAreas] || this.condition[ConditionFlag.BetweenAreas51]) return false;
        if (this.condition[ConditionFlag.BoundByDuty] || this.condition[ConditionFlag.BoundByDuty56]) return false;
        if (this.condition[ConditionFlag.OccupiedInCutSceneEvent] || this.condition[ConditionFlag.WatchingCutscene]) return false;

        var localPlayer = this.objectTable.LocalPlayer;
        return localPlayer != null && localPlayer.CompanyTag != null && !string.IsNullOrEmpty(localPlayer.CompanyTag.TextValue);
    }

    public void ToggleNativeList() {
        var uiModule = UIModule.Instance();
        if (uiModule != null) uiModule->ExecuteMainCommand(FreeCompanyMainCommandId);
    }
}