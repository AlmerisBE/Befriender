namespace Befriender.Core.Sources.Friends;

using Befriender.Core.Sources.Common;
using Befriender.Core.Sources.Friends.Contracts;
using Dalamud.Plugin.Services;
using System;

public class FriendListSource : AbstractPolledCharacterSource {
    private IFriendListScanner scanner;
    private INativeFriendListRefresher nativeRefresher;

    public override Guid SourceId { get; } = Guid.Parse("51000000-0000-0000-0000-000000000001");
    public override string Name => "FriendList";
    public override int Priority => 10;

    public override bool IsSyncing => base.IsSyncing || this.nativeRefresher.IsRefreshing;

    public FriendListSource(
        IFriendListScanner scanner,
        INativeFriendListRefresher nativeRefresher,
        IFramework framework,
        IClientState clientState)
        : base(scanner, framework, clientState) {

        this.scanner = scanner;
        this.nativeRefresher = nativeRefresher;
    }

    protected override void DispatchRefreshRequest(bool isUserInitiated) {
        if (!this.nativeRefresher.TryTriggerSilentRefresh(isUserInitiated)) this.scanner.RequestServerUpdate();
    }

    protected override void OnStateRefreshed() {
        this.nativeRefresher.NotifyDataSynchronized();
    }
}