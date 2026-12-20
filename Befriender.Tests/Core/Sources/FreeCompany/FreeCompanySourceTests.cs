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
    public void RequestRefresh_WithUserInitiatedTrue_AndCanToggleTrue_StaggersOpenAndClosesAfterDelay() {
        this.mockConfigService.GetConfig().Returns(new PluginConfiguration { AutoSyncFreeCompanyOnLogin = false });
        this.mockScanner.CanToggleNativeList().Returns(true);
        using var source = this.CreateSource();

        source.RequestRefresh(true);
        this.mockScanner.DidNotReceive().ToggleNativeList();

        var updateMethod = typeof(FreeCompanySource).BaseType?.GetMethod("OnFrameworkUpdate", BindingFlags.NonPublic | BindingFlags.Instance);

        // Advance 20 delay frames + 1 execution frame to trigger open
        for (int i = 0; i < 21; i++) updateMethod?.Invoke(source, new object[] { this.mockFramework });
        this.mockScanner.Received(1).ToggleNativeList();

        // Advance 15 delay frames + 1 execution frame to trigger close
        for (int i = 0; i < 16; i++) updateMethod?.Invoke(source, new object[] { this.mockFramework });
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

    [Fact]
    public void OnTick_SkipsClosingToggle_WhenCanToggleBecomesFalseBeforeDelayExpires() {
        this.mockConfigService.GetConfig().Returns(new PluginConfiguration { AutoSyncFreeCompanyOnLogin = false });
        this.mockScanner.CanToggleNativeList().Returns(true);
        using var source = this.CreateSource();

        source.RequestRefresh(true);
        var updateMethod = typeof(FreeCompanySource).BaseType?.GetMethod("OnFrameworkUpdate", BindingFlags.NonPublic | BindingFlags.Instance);

        for (int i = 0; i < 21; i++) updateMethod?.Invoke(source, new object[] { this.mockFramework });
        this.mockScanner.Received(1).ToggleNativeList();

        // Simulate entering duty/cutscene/logout before the close delay finishes
        this.mockScanner.CanToggleNativeList().Returns(false);
        for (int i = 0; i < 16; i++) updateMethod?.Invoke(source, new object[] { this.mockFramework });

        this.mockScanner.Received(1).ToggleNativeList();
    }
}