namespace Befriender.Tests.Core.Sources.FreeCompany;

using Befriender.Core.Configuration.Contracts;
using Befriender.Core.Configuration.Models;
using Befriender.Core.Sources.FreeCompany;
using Befriender.Core.Sources.FreeCompany.Contracts;
using Dalamud.Plugin.Services;
using NSubstitute;
using System.Reflection;
using Xunit;

public class FreeCompanySourceTests {
    private IFreeCompanyScanner mockScanner;
    private IFramework mockFramework;
    private IObjectTable mockObjectTable;
    private IClientState mockClientState;
    private IConfigurationService mockConfigService;

    public FreeCompanySourceTests() {
        this.mockScanner = Substitute.For<IFreeCompanyScanner>();
        this.mockFramework = Substitute.For<IFramework>();
        this.mockObjectTable = Substitute.For<IObjectTable>();
        this.mockClientState = Substitute.For<IClientState>();
        this.mockConfigService = Substitute.For<IConfigurationService>();
    }

    private FreeCompanySource CreateSource() {
        return new FreeCompanySource(
            this.mockScanner,
            this.mockFramework,
            this.mockObjectTable,
            this.mockClientState,
            this.mockConfigService);
    }

    [Fact]
    public void RequestRefresh_WithUserInitiatedTrue_AndCanToggleTrue_TogglesNativeListAndClosesAfterDelay() {
        this.mockConfigService.GetConfig().Returns(new PluginConfiguration { AutoSyncFreeCompanyOnLogin = false });
        this.mockScanner.CanToggleNativeList().Returns(true);
        using var source = this.CreateSource();

        source.RequestRefresh(true);

        this.mockScanner.Received(1).ToggleNativeList();
        this.mockScanner.DidNotReceive().RequestServerUpdate();

        var updateMethod = typeof(FreeCompanySource).BaseType?.GetMethod("OnFrameworkUpdate", BindingFlags.NonPublic | BindingFlags.Instance);
        for (int i = 0; i < 11; i++) updateMethod?.Invoke(source, new object[] { this.mockFramework });

        this.mockScanner.Received(2).ToggleNativeList();
    }

    [Fact]
    public void RequestRefresh_WithUserInitiatedTrue_WhenVisitingAnotherWorld_FallsBackToSilentRequestServerUpdate() {
        this.mockConfigService.GetConfig().Returns(new PluginConfiguration { AutoSyncFreeCompanyOnLogin = true });
        this.mockScanner.CanToggleNativeList().Returns(false);
        using var source = this.CreateSource();

        source.RequestRefresh(true);

        this.mockScanner.DidNotReceive().ToggleNativeList();
        this.mockScanner.Received(1).RequestServerUpdate();
    }
}