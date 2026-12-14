namespace Befriender.UI.MainWindow.Contracts;

public interface INativeFriendListDriver {
    bool IsAnySocialWindowVisible();
    bool OpenNativeWindow();
    void CloseNativeWindow();
    void CloakAddon(nint addonAddress);
    void RestoreAddon(nint addonAddress = 0);
}