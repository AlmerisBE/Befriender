namespace Befriender.UI.MainWindow.Contracts;

public interface INativeFriendListDriver {
    bool IsNativeWindowVisible();
    bool ShowAgent();
    void HideAgent();
    void CloakAddon(nint addonAddress);
    void RestoreAddon(nint addonAddress = 0);
}