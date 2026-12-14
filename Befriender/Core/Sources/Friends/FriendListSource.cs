namespace Befriender.Core.Sources.Friends;

using Befriender.Core.Sources.Common;
using Befriender.Core.Sources.Friends.Contracts;
using Dalamud.Plugin.Services;
using System;

public class FriendListSource : AbstractPolledCharacterSource {
    private INativeFriendListRefresher nativeRefresher;
    private bool isDeferredRefreshPending;
    private DateTime nextDeferredRetryUtc = DateTime.MinValue;

    public override Guid SourceId { get; } = Guid.Parse("51000000-0000-0000-0000-000000000001");
    public override string Name => "FriendList";
    public override int Priority => 10;

    protected override TimeSpan RefreshTimeout => TimeSpan.FromMilliseconds(4500);

    public override bool IsSyncing => base.IsSyncing || this.nativeRefresher.IsRefreshing;

    public FriendListSource(
        IFriendListScanner scanner,
        INativeFriendListRefresher nativeRefresher,
        IFramework framework,
        IClientState clientState)
        : base(scanner, framework, clientState) {

        this.nativeRefresher = nativeRefresher;
    }

    protected override void OnLogout(int type, int code) {
        base.OnLogout(type, code);
        this.isDeferredRefreshPending = false;
        this.nextDeferredRetryUtc = DateTime.MinValue;
    }

    protected override void DispatchRefreshRequest(bool isUserInitiated) {
        var result = this.nativeRefresher.TryTriggerSilentRefresh(isUserInitiated);

        switch (result) {
            case SilentRefreshAttemptResult.Started:
                this.isDeferredRefreshPending = false;
                break;

            case SilentRefreshAttemptResult.SkippedNativeWindowOpen:
                this.isDeferredRefreshPending = false;
                this.ScheduleImmediatePassiveScan();
                break;

            case SilentRefreshAttemptResult.SkippedCooldown:
                // Never call proxy->RequestData() here: doing so wipes cached cross-world / visited-DC online states
                this.CancelPendingRefreshFlag();
                break;

            case SilentRefreshAttemptResult.DeferredClientBusy:
                this.CancelPendingRefreshFlag();
                this.isDeferredRefreshPending = true;
                this.nextDeferredRetryUtc = DateTime.UtcNow.AddSeconds(2);
                break;
        }
    }

    protected override void OnTick() {
        if (!this.isDeferredRefreshPending) return;

        var now = DateTime.UtcNow;
        if (now < this.nextDeferredRetryUtc) return;

        this.nextDeferredRetryUtc = now.AddSeconds(2);
        var result = this.nativeRefresher.TryTriggerSilentRefresh(false);

        if (result == SilentRefreshAttemptResult.Started) {
            this.isDeferredRefreshPending = false;
            this.isManualRefreshPending = true;
            this.RaiseDataUpdated();
        }
        else if (result == SilentRefreshAttemptResult.SkippedNativeWindowOpen || result == SilentRefreshAttemptResult.SkippedCooldown) {
            this.isDeferredRefreshPending = false;
        }
    }

    protected override bool CanCommitStabilizedState() {
        return this.nativeRefresher.CanCompleteRefresh;
    }

    protected override void OnStateRefreshed() {
        this.nativeRefresher.NotifyDataSynchronized();
    }
}