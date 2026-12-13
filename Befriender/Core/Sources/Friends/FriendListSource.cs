namespace Befriender.Core.Sources.Friends;

using Befriender.Core.Sources.Common;
using Befriender.Core.Sources.Friends.Contracts;
using Dalamud.Plugin.Services;
using System;

public class FriendListSource : AbstractPolledCharacterSource {
    private IFriendListScanner scanner;

    public override Guid SourceId { get; } = Guid.Parse("51000000-0000-0000-0000-000000000001");
    public override string Name => "FriendList";
    public override int Priority => 10;

    public FriendListSource(IFriendListScanner scanner, IFramework framework, IClientState clientState)
        : base(scanner, framework, clientState) {
        this.scanner = scanner;
    }

    protected override void DispatchRefreshRequest(bool isUserInitiated) {
        this.scanner.RequestServerUpdate();
    }
}