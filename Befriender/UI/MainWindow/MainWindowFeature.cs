namespace Befriender.UI.MainWindow;

using Befriender.Core.Framework;
using Befriender.Core.Localization.Contracts;
using Befriender.Core.Sources.Friends.Contracts;
using Befriender.UI.Command.Contracts;
using Befriender.UI.MainWindow.Commands;
using Befriender.UI.MainWindow.Components;
using Befriender.UI.MainWindow.Contracts;
using Befriender.UI.MainWindow.Lists.FreeCompany;
using Befriender.UI.MainWindow.Lists.Friends;
using Befriender.UI.MainWindow.Lists.Others;
using Befriender.UI.MainWindow.Providers;
using Befriender.UI.MainWindow.Services;
using Befriender.UI.MainWindow.Tabs;
using Befriender.UI.MainWindow.Windows;
using Dalamud.Interface.Windowing;
using Microsoft.Extensions.DependencyInjection;

public class MainWindowFeature : IFeatureModule {
    public void RegisterServices(IServiceCollection services) {
        services.AddSingleton<IWindowNavigationService, WindowNavigationService>();
        services.AddSingleton<VanillaFriendListModifierService>();

        services.AddSingleton<ILocalizationProvider, MainWindowLocalizationProvider>();

        services.AddSingleton<INativeFriendListDriver, NativeFriendListDriver>();
        services.AddSingleton<INativeFriendListRefresher, CloakedNativeFriendListRefresher>();

        // Components
        services.AddSingleton<ListToolbarComponent>();
        services.AddSingleton<CharacterProfilePanelComponent>();
        services.AddSingleton<FriendStatusBarComponent>();
        services.AddSingleton<GroupManagementComponent>();
        services.AddSingleton<TagManagementComponent>();
        services.AddSingleton<RemoveConfirmationModalComponent>();
        services.AddSingleton<DeleteConfirmationModalComponent>();

        // Register the tabs
        services.AddSingleton<ITab, FriendListTab>();
        services.AddSingleton<ITab, OthersTab>();
        services.AddSingleton<ITab, FreeCompanyTab>();
        services.AddSingleton<ITab, AboutTab>();

        // Window & Command
        services.AddSingleton<MainWindow>();
        services.AddSingleton<Window>(provider => provider.GetRequiredService<MainWindow>());
        services.AddSingleton<ICommand, OpenMainWindowCommand>();
    }
}