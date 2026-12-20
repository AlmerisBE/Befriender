namespace Befriender.Tests.Core.Ipc.Services;

using Befriender.Core.Characters.Contracts;
using Befriender.Core.Ipc.Services;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Services;
using NSubstitute;
using System;
using Xunit;

public class IpcProviderServiceTests {
    [Fact]
    public void Initialize_RegistersAllIpcProviders() {
        var mockPluginInterface = Substitute.For<IDalamudPluginInterface>();
        var mockRegistry = Substitute.For<ICharacterRegistry>();
        var mockLog = Substitute.For<IPluginLog>();

        mockPluginInterface.GetIpcProvider<string>("Befriender.GetCharacters")
            .Returns(Substitute.For<ICallGateProvider<string>>());
        mockPluginInterface.GetIpcProvider<string, string, int, bool>("Befriender.RegisterSource")
            .Returns(Substitute.For<ICallGateProvider<string, string, int, bool>>());
        mockPluginInterface.GetIpcProvider<string, string, bool>("Befriender.UpdateSourceData")
            .Returns(Substitute.For<ICallGateProvider<string, string, bool>>());

        using var service = new IpcProviderService(mockPluginInterface, mockRegistry, mockLog);

        service.Initialize();

        mockPluginInterface.Received(1).GetIpcProvider<string>("Befriender.GetCharacters");
        mockPluginInterface.Received(1).GetIpcProvider<string, string, int, bool>("Befriender.RegisterSource");
        mockPluginInterface.Received(1).GetIpcProvider<string, string, bool>("Befriender.UpdateSourceData");
    }

    [Fact]
    public void RegisterAndUpdate_NormalizesGuidFormatting_AndUnregistersOnDispose() {
        var mockPluginInterface = Substitute.For<IDalamudPluginInterface>();
        var mockRegistry = Substitute.For<ICharacterRegistry>();
        var mockLog = Substitute.For<IPluginLog>();

        var mockGet = Substitute.For<ICallGateProvider<string>>();
        var mockRegister = Substitute.For<ICallGateProvider<string, string, int, bool>>();
        var mockUpdate = Substitute.For<ICallGateProvider<string, string, bool>>();

        Func<string, string, int, bool>? registerCallback = null;
        Func<string, string, bool>? updateCallback = null;

        mockRegister.When(x => x.RegisterFunc(Arg.Any<Func<string, string, int, bool>>()))
            .Do(ci => registerCallback = ci.Arg<Func<string, string, int, bool>>());
        mockUpdate.When(x => x.RegisterFunc(Arg.Any<Func<string, string, bool>>()))
            .Do(ci => updateCallback = ci.Arg<Func<string, string, bool>>());

        mockPluginInterface.GetIpcProvider<string>("Befriender.GetCharacters").Returns(mockGet);
        mockPluginInterface.GetIpcProvider<string, string, int, bool>("Befriender.RegisterSource").Returns(mockRegister);
        mockPluginInterface.GetIpcProvider<string, string, bool>("Befriender.UpdateSourceData").Returns(mockUpdate);

        var sourceId = Guid.NewGuid();
        var service = new IpcProviderService(mockPluginInterface, mockRegistry, mockLog);
        service.Initialize();

        Assert.NotNull(registerCallback);
        Assert.NotNull(updateCallback);

        Assert.True(registerCallback!(sourceId.ToString("D").ToLowerInvariant(), "ThirdParty", 1));
        Assert.True(registerCallback!(sourceId.ToString("B").ToUpperInvariant(), "ThirdParty", 1));
        mockRegistry.Received(1).RegisterSource(Arg.Is<ICharacterSource>(s => s.SourceId == sourceId));

        Assert.True(updateCallback!(sourceId.ToString("B").ToUpperInvariant(), "[]"));

        service.Dispose();
        mockRegistry.Received(1).UnregisterSource(sourceId);
    }

    [Fact]
    public void RegisterExternalSource_RejectsEmptyReservedOrBlankName_AndFiltersNullDtos() {
        var mockPluginInterface = Substitute.For<IDalamudPluginInterface>();
        var mockRegistry = Substitute.For<ICharacterRegistry>();
        var mockLog = Substitute.For<IPluginLog>();

        var mockGet = Substitute.For<ICallGateProvider<string>>();
        var mockRegister = Substitute.For<ICallGateProvider<string, string, int, bool>>();
        var mockUpdate = Substitute.For<ICallGateProvider<string, string, bool>>();

        Func<string, string, int, bool>? registerCallback = null;
        Func<string, string, bool>? updateCallback = null;

        mockRegister.When(x => x.RegisterFunc(Arg.Any<Func<string, string, int, bool>>()))
            .Do(ci => registerCallback = ci.Arg<Func<string, string, int, bool>>());
        mockUpdate.When(x => x.RegisterFunc(Arg.Any<Func<string, string, bool>>()))
            .Do(ci => updateCallback = ci.Arg<Func<string, string, bool>>());

        mockPluginInterface.GetIpcProvider<string>("Befriender.GetCharacters").Returns(mockGet);
        mockPluginInterface.GetIpcProvider<string, string, int, bool>("Befriender.RegisterSource").Returns(mockRegister);
        mockPluginInterface.GetIpcProvider<string, string, bool>("Befriender.UpdateSourceData").Returns(mockUpdate);

        using var service = new IpcProviderService(mockPluginInterface, mockRegistry, mockLog);
        service.Initialize();

        Assert.False(registerCallback!(Guid.Empty.ToString(), "Empty", 1));
        Assert.False(registerCallback!("51000000-0000-0000-0000-000000000001", "SpoofedFriendList", 1));
        Assert.False(registerCallback!("51000000-0000-0000-0000-000000000002", "SpoofedFC", 1));
        Assert.False(registerCallback!(Guid.NewGuid().ToString(), "   ", 1));
        mockRegistry.DidNotReceiveWithAnyArgs().RegisterSource(default!);

        var validId = Guid.NewGuid();
        Assert.True(registerCallback!(validId.ToString(), "ValidSource", 2));
        Assert.True(updateCallback!(validId.ToString(), "[null, {\"name\":\"Alice\",\"homeWorldId\":33}]"));
    }
}
