namespace Befriender.Core.Sources.Friends.Contracts;

public enum SilentRefreshAttemptResult {
    Started = 0,
    SkippedNativeWindowOpen = 1,
    SkippedCooldown = 2,
    DeferredClientBusy = 3
}

public interface INativeFriendListRefresher {
    bool IsRefreshing { get; }
    bool CanCompleteRefresh { get; }
    bool IsNativeWindowOpen { get; }

    SilentRefreshAttemptResult TryTriggerSilentRefresh(bool isUserInitiated);
    void NotifyDataSynchronized();
    void OpenOrRevealNativeWindow();
}