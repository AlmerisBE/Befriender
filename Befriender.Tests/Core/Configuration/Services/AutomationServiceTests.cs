namespace Befriender.Tests.Core.Configuration.Services;

using Befriender.Core.Characters.Contracts;
using Befriender.Core.Configuration.Contracts;
using Befriender.Core.Configuration.Models;
using Befriender.Core.Configuration.Services;
using Befriender.Core.Proximity.Contracts;
using Dalamud.Plugin.Services;
using NSubstitute;
using System;
using System.Threading;
using Xunit;

public class AutomationServiceTests {
    [Fact]
    public void OnLogin_TriggersRefresh_IfConfigured_AfterDelay() {
        var mockClientState = Substitute.For<IClientState>();
        var mockConfigService = Substitute.For<IConfigurationService>();
        var mockRegistry = Substitute.For<ICharacterRegistry>();
        var mockProximity = Substitute.For<IProximityService>();
        var mockFramework = Substitute.For<IFramework>();
        var mockCondition = Substitute.For<ICondition>();

        mockClientState.IsLoggedIn.Returns(true);
        mockConfigService.GetConfig().Returns(new PluginConfiguration { SyncOnLogin = true });

        using var service = new AutomationService(mockClientState, mockConfigService, mockRegistry, mockProximity, mockFramework, mockCondition) {
            LoginDelay = TimeSpan.FromMilliseconds(50) // Micro-delay for test brevity
        };

        mockClientState.Login += Raise.Event<Action>();
        mockRegistry.DidNotReceive().RequestRefresh(false);

        Thread.Sleep(60);
        mockFramework.Update += Raise.Event<IFramework.OnUpdateDelegate>(mockFramework);

        mockRegistry.Received(1).RequestRefresh(false);
    }

    [Fact]
    public void OnTerritoryChanged_IgnoresRefresh_IfNotConfigured() {
        var mockClientState = Substitute.For<IClientState>();
        var mockConfigService = Substitute.For<IConfigurationService>();
        var mockRegistry = Substitute.For<ICharacterRegistry>();
        var mockProximity = Substitute.For<IProximityService>();
        var mockFramework = Substitute.For<IFramework>();
        var mockCondition = Substitute.For<ICondition>();

        mockConfigService.GetConfig().Returns(new PluginConfiguration { SyncOnTerritoryChange = false });

        using var service = new AutomationService(mockClientState, mockConfigService, mockRegistry, mockProximity, mockFramework, mockCondition);

        mockClientState.TerritoryChanged += Raise.Event<Action<uint>>(123u);

        mockRegistry.DidNotReceive().RequestRefresh(false);
    }

    [Fact]
    public void OnFrameworkUpdate_TriggersPeriodicSync_WhenTimeElapsed_AndClampsInvalidIntervals() {
        var mockClientState = Substitute.For<IClientState>();
        var mockConfigService = Substitute.For<IConfigurationService>();
        var mockRegistry = Substitute.For<ICharacterRegistry>();
        var mockProximity = Substitute.For<IProximityService>();
        var mockFramework = Substitute.For<IFramework>();
        var mockCondition = Substitute.For<ICondition>();

        mockClientState.IsLoggedIn.Returns(true);
        mockConfigService.GetConfig().Returns(new PluginConfiguration { MinSyncIntervalMinutes = 0, MaxSyncIntervalMinutes = int.MaxValue });

        using var service = new AutomationService(mockClientState, mockConfigService, mockRegistry, mockProximity, mockFramework, mockCondition);

        // Invalid interval values must be clamped safely instead of triggering every frame or overflowing
        Assert.True(service.NextPeriodicSyncTime > DateTime.UtcNow.AddSeconds(30));

        service.NextPeriodicSyncTime = DateTime.UtcNow.AddMilliseconds(-10);
        mockFramework.Update += Raise.Event<IFramework.OnUpdateDelegate>(mockFramework);

        mockRegistry.Received(1).RequestRefresh(false);
    }

    [Fact]
    public void OnLogout_ClearsPendingRefresh_AndPreventsSyncWhileLoggedOut() {
        var mockClientState = Substitute.For<IClientState>();
        var mockConfigService = Substitute.For<IConfigurationService>();
        var mockRegistry = Substitute.For<ICharacterRegistry>();
        var mockProximity = Substitute.For<IProximityService>();
        var mockFramework = Substitute.For<IFramework>();
        var mockCondition = Substitute.For<ICondition>();

        mockClientState.IsLoggedIn.Returns(true);
        mockConfigService.GetConfig().Returns(new PluginConfiguration { SyncOnLogin = true });

        using var service = new AutomationService(mockClientState, mockConfigService, mockRegistry, mockProximity, mockFramework, mockCondition) {
            LoginDelay = TimeSpan.Zero
        };

        mockClientState.Login += Raise.Event<Action>();
        mockClientState.Logout += Raise.Event<IClientState.LogoutDelegate>(0, 0);
        mockClientState.IsLoggedIn.Returns(false);

        mockFramework.Update += Raise.Event<IFramework.OnUpdateDelegate>(mockFramework);

        mockRegistry.DidNotReceive().RequestRefresh(false);
    }
}