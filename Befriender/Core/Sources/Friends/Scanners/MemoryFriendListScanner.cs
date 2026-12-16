namespace Befriender.Core.Sources.Friends.Scanners;

using Befriender.Core.Sources.Common.Scanners;
using Befriender.Core.Sources.Friends.Contracts;
using FFXIVClientStructs.FFXIV.Client.UI.Info;

public class MemoryFriendListScanner : AbstractInfoProxyScanner, IFriendListScanner {
    protected override InfoProxyId ProxyId => InfoProxyId.FriendList;
    protected override uint MaxValidEntries => 200;
}