namespace Befriender.Core.GameData;

using Befriender.Core.Framework;
using Befriender.Core.GameData.Contracts;
using Befriender.Core.GameData.Services;
using Befriender.Core.Sources.Friends.Contracts;
using Befriender.UI.MainWindow.Contracts;
using Microsoft.Extensions.DependencyInjection;

public class GameDataFeature : IFeatureModule {
    public void RegisterServices(IServiceCollection services) {
        services.AddSingleton<IGameDataService, GameDataService>();
        services.AddSingleton<ILocalPlayerContext, LocalPlayerContext>();
        services.AddSingleton<IMainCommandProvider, MainCommandProvider>();
        services.AddSingleton<IChatBoxService, ChatBoxService>();

        services.AddSingleton<NativeFriendListWindowService>();
        services.AddSingleton<IFriendListWindowController>(provider => provider.GetRequiredService<NativeFriendListWindowService>());
        services.AddSingleton<INativeFriendListLauncher>(provider => provider.GetRequiredService<NativeFriendListWindowService>());
    }
}