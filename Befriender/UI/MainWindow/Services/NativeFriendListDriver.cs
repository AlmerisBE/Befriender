namespace Befriender.UI.MainWindow.Services;

using Befriender.UI.MainWindow.Contracts;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;

public unsafe class NativeFriendListDriver : INativeFriendListDriver {
    private IGameGui gameGui;

    private bool hasSavedVisualState;
    private short savedX;
    private short savedY;
    private byte savedAlpha;

    public NativeFriendListDriver(IGameGui gameGui) {
        this.gameGui = gameGui;
    }

    public bool IsNativeWindowVisible() {
        var addonPtr = this.gameGui.GetAddonByName("FriendList", 1);
        if (addonPtr.Address == nint.Zero) return false;

        var addon = (AtkUnitBase*)addonPtr.Address;
        return addon->IsVisible && !this.hasSavedVisualState;
    }

    public bool ShowAgent() {
        var agent = (AgentInterface*)AgentFriendlist.Instance();
        if (agent == null) return false;

        agent->Show();
        return true;
    }

    public void HideAgent() {
        this.RestoreAddon();

        var agent = (AgentInterface*)AgentFriendlist.Instance();
        if (agent != null && agent->IsAgentActive()) agent->Hide();

        var addonPtr = this.gameGui.GetAddonByName("FriendList", 1);
        if (addonPtr.Address != nint.Zero) {
            var addon = (AtkUnitBase*)addonPtr.Address;
            if (addon->IsVisible) addon->Close(true);
        }
    }

    public void CloakAddon(nint addonAddress) {
        if (addonAddress == nint.Zero) return;

        var addon = (AtkUnitBase*)addonAddress;
        if (!this.hasSavedVisualState) {
            this.savedX = addon->X;
            this.savedY = addon->Y;
            this.savedAlpha = addon->Alpha;
            this.hasSavedVisualState = true;
        }

        addon->Alpha = 0;
        addon->X = -10000;
        addon->Y = -10000;
    }

    public void RestoreAddon(nint addonAddress = 0) {
        if (!this.hasSavedVisualState) return;

        if (addonAddress == nint.Zero) addonAddress = this.gameGui.GetAddonByName("FriendList", 1).Address;

        if (addonAddress != nint.Zero) {
            var addon = (AtkUnitBase*)addonAddress;
            addon->X = this.savedX;
            addon->Y = this.savedY;
            addon->Alpha = this.savedAlpha;
        }

        this.hasSavedVisualState = false;
    }
}