namespace Befriender.Core.Sources.Friends.Contracts;

public interface INativeFriendListRefresher {
    bool IsRefreshing { get; }
    bool TryTriggerSilentRefresh(bool isUserInitiated);
    void NotifyDataSynchronized();
}