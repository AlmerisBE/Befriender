namespace Befriender.Core.Sources.Friends;

using Befriender.Core.Sources.Common;
using Befriender.Core.Sources.Friends.Contracts;
using Dalamud.Plugin.Services;
using System;

public class FriendListSource : AbstractPolledCharacterSource {
    private IFriendListScanner scanner;
    private IFriendListWindowController windowController;

    private bool isTemporaryWindowOpen;
    private DateTime autoCloseDeadlineUtc = DateTime.MaxValue;

    internal TimeSpan ManualOpenDuration = TimeSpan.FromSeconds(3.5);

    public override Guid SourceId { get; } = Guid.Parse("51000000-0000-0000-0000-000000000001");
    public override string Name => "FriendList";
    public override int Priority => 10;

    protected override TimeSpan RefreshTimeout => TimeSpan.FromSeconds(5);

    public override bool IsSyncing => base.IsSyncing || this.isTemporaryWindowOpen;

    public FriendListSource(
        IFriendListScanner scanner,
        IFriendListWindowController windowController,
        IFramework framework,
        IClientState clientState)
        : base(scanner, framework, clientState) {

        this.scanner = scanner;
        this.windowController = windowController;
        this.windowController.ManualToggleTriggered += this.OnManualToggleTriggered;
    }

    private void OnManualToggleTriggered() {
        this.isTemporaryWindowOpen = false;
        this.autoCloseDeadlineUtc = DateTime.MaxValue;
    }

    protected override void OnLogout(int type, int code) {
        base.OnLogout(type, code);
        this.isTemporaryWindowOpen = false;
        this.autoCloseDeadlineUtc = DateTime.MaxValue;
    }

    protected override void DispatchRefreshRequest(bool isUserInitiated) {
        if (!isUserInitiated) {
            // Only call RequestServerUpdate if the proxy is completely empty; otherwise read memory passively to preserve cross-world statuses
            if (this.currentState.Count == 0 && this.scanner.GetEntryCount() == 0) this.scanner.RequestServerUpdate();
            else this.ScheduleImmediatePassiveScan();
            return;
        }

        if (this.windowController.OpenFriendList()) {
            this.isTemporaryWindowOpen = true;
            this.autoCloseDeadlineUtc = DateTime.UtcNow.Add(this.ManualOpenDuration);
        }
        else this.ScheduleImmediatePassiveScan();
    }

    protected override void OnTick() {
        if (!this.isTemporaryWindowOpen) return;
        if (DateTime.UtcNow < this.autoCloseDeadlineUtc) return;

        this.isTemporaryWindowOpen = false;
        this.autoCloseDeadlineUtc = DateTime.MaxValue;

        // Capture fresh proxy entries right before closing the native window
        this.ForceImmediateRefresh();
        this.windowController.CloseFriendList();
    }

    public override void Dispose() {
        this.windowController.ManualToggleTriggered -= this.OnManualToggleTriggered;

        if (this.isTemporaryWindowOpen) {
            this.isTemporaryWindowOpen = false;
            this.windowController.CloseFriendList();
        }

        base.Dispose();
    }
}