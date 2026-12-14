namespace Befriender.UI.MainWindow.Contracts;

public interface INativeFriendListLauncher {
    bool IsFriendListOpen { get; }
    void ToggleFriendList();
}