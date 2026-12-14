namespace Befriender.UI.MainWindow.Contracts;

public interface INativeFriendListDriver {
    bool IsAnySocialWindowVisible();
    bool IsTrackedCloakedAddon(nint addonAddress);
    bool HasActiveCloakedAddons { get; }

    bool OpenNativeWindow();
    void CloseNativeWindow();
    void RevealCloakedWindow();

    void CloakAddonOnSetup(nint addonAddress);
    void CloakAddonOnFrame(nint addonAddress);
    void FinalizeCloakedAddon(nint addonAddress);
}