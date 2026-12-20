namespace Befriender.Core.Sources.FreeCompany;

using Befriender.Core.Configuration.Contracts;
using Befriender.Core.Sources.Common;
using Befriender.Core.Sources.FreeCompany.Contracts;
using Dalamud.Plugin.Services;
using System;

public class FreeCompanySource : AbstractPolledCharacterSource {
    private IFreeCompanyScanner scanner;
    private IObjectTable objectTable;
    private IConfigurationService configService;

    private bool hasAttemptedAutoOpenThisSession;
    private bool isWaitingToOpenNativeList;
    private bool isNativeListOpen;
    private int frameDelay;

    public override Guid SourceId { get; } = Guid.Parse("51000000-0000-0000-0000-000000000002");
    public override string Name => "FreeCompany";
    public override int Priority => 5;

    public override bool IsSyncing => base.IsSyncing || this.isWaitingToOpenNativeList || this.isNativeListOpen;

    public FreeCompanySource(
        IFreeCompanyScanner scanner,
        IFramework framework,
        IObjectTable objectTable,
        IClientState clientState,
        IConfigurationService configService)
        : base(scanner, framework, clientState) {

        this.scanner = scanner;
        this.objectTable = objectTable;
        this.configService = configService;
    }

    protected override void OnLogout(int type, int code) {
        base.OnLogout(type, code);
        this.hasAttemptedAutoOpenThisSession = false;
        this.isWaitingToOpenNativeList = false;
        this.isNativeListOpen = false;
        this.frameDelay = 0;
    }

    protected override void DispatchRefreshRequest(bool isUserInitiated) {
        var config = this.configService.GetConfig();
        bool shouldOpenNativeUi = isUserInitiated;

        if (!shouldOpenNativeUi && !this.hasAttemptedAutoOpenThisSession && config.AutoSyncFreeCompanyOnLogin) {
            this.hasAttemptedAutoOpenThisSession = true;
            shouldOpenNativeUi = true;
        }

        if (shouldOpenNativeUi && this.scanner.CanToggleNativeList()) {
            // Stagger execution by 20 frames so MainCommand 27 never collides on the same frame as MainCommand 13
            this.isWaitingToOpenNativeList = true;
            this.frameDelay = 20;
        }
        else {
            this.CancelPendingRefreshFlag();
            this.scanner.RequestServerUpdate();
        }
    }

    protected override void OnTick() {
        if (this.isWaitingToOpenNativeList) {
            if (this.frameDelay > 0) {
                this.frameDelay--;
                return;
            }

            this.isWaitingToOpenNativeList = false;
            if (!this.scanner.CanToggleNativeList()) return;

            this.scanner.ToggleNativeList();
            this.isNativeListOpen = true;
            this.frameDelay = 15;
            return;
        }

        if (!this.isNativeListOpen) return;

        if (this.frameDelay > 0) this.frameDelay--;
        else {
            this.isNativeListOpen = false;
            if (this.scanner.CanToggleNativeList()) this.scanner.ToggleNativeList();
        }
    }

    protected override bool ShouldAbortEmptyScan(int expectedEntryCount) {
        var localPlayer = this.objectTable.LocalPlayer;
        bool hasFc = localPlayer != null && localPlayer.CompanyTag != null && !string.IsNullOrEmpty(localPlayer.CompanyTag.TextValue);
        return hasFc || expectedEntryCount > 0;
    }
}