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

    private bool hasAttemptedAutoOpenThisSession = false;
    private bool isNativeListOpen = false;
    private int closeFrameDelay = 0;

    public override Guid SourceId { get; } = Guid.Parse("51000000-0000-0000-0000-000000000002");
    public override string Name => "FreeCompany";
    public override int Priority => 5;

    public override bool IsSyncing => base.IsSyncing || this.isNativeListOpen;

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
        this.isNativeListOpen = false;
        this.closeFrameDelay = 0;
    }

    protected override void DispatchRefreshRequest(bool isUserInitiated) {
        var config = this.configService.GetConfig();
        bool shouldOpenNativeUi = isUserInitiated;

        if (!shouldOpenNativeUi && !this.hasAttemptedAutoOpenThisSession && config.AutoSyncFreeCompanyOnLogin) {
            this.hasAttemptedAutoOpenThisSession = true;
            shouldOpenNativeUi = true;
        }

        if (shouldOpenNativeUi && this.scanner.CanToggleNativeList()) {
            this.scanner.ToggleNativeList();
            this.isNativeListOpen = true;
            this.closeFrameDelay = 10;
        }
        else this.scanner.RequestServerUpdate();
    }

    protected override void OnTick() {
        if (!this.isNativeListOpen) return;

        if (this.closeFrameDelay > 0) this.closeFrameDelay--;
        else {
            this.isNativeListOpen = false;
            this.scanner.ToggleNativeList();
        }
    }

    protected override bool ShouldAbortEmptyScan(int expectedEntryCount) {
        var localPlayer = this.objectTable.LocalPlayer;
        bool hasFc = localPlayer != null && localPlayer.CompanyTag != null && !string.IsNullOrEmpty(localPlayer.CompanyTag.TextValue);
        return hasFc || expectedEntryCount > 0;
    }
}