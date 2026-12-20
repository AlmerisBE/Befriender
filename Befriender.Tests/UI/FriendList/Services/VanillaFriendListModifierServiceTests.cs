namespace Befriender.Tests.UI.FriendList.Services;

using Befriender.UI.MainWindow.Services;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Plugin.Services;
using global::Befriender.Core.Characters.Contracts;
using NSubstitute;
using Xunit;

public class VanillaFriendListModifierServiceTests {
    [Fact]
    public void Constructor_RegistersLifecycleListeners_AndDisposeUnregistersThem() {
        var mockLifecycle = Substitute.For<IAddonLifecycle>();
        var mockRegistry = Substitute.For<ICharacterRegistry>();
        var mockLog = Substitute.For<IPluginLog>();

        var service = new VanillaFriendListModifierService(mockLifecycle, mockRegistry, mockLog);

        mockLifecycle.Received(1).RegisterListener(AddonEvent.PreDraw, "FriendList", Arg.Any<IAddonLifecycle.AddonEventDelegate>());
        mockLifecycle.Received(1).RegisterListener(AddonEvent.PreFinalize, "FriendList", Arg.Any<IAddonLifecycle.AddonEventDelegate>());

        service.Dispose();

        mockLifecycle.Received(1).UnregisterListener(AddonEvent.PreDraw, "FriendList", Arg.Any<IAddonLifecycle.AddonEventDelegate>());
        mockLifecycle.Received(1).UnregisterListener(AddonEvent.PreFinalize, "FriendList", Arg.Any<IAddonLifecycle.AddonEventDelegate>());
    }
}
