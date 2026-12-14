namespace Befriender.UI.MainWindow.Services;

using Befriender.UI.MainWindow.Contracts;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;

public unsafe class NativeFriendListDriver : INativeFriendListDriver {
    private const uint FriendListMainCommandId = 13;
    private static readonly string[] SocialAddonNames = { "FriendList", "SocialList", "PartyMemberList" };

    private IGameGui gameGui;

    private bool hasSavedVisualState;
    private short savedX;
    private short savedY;
    private byte savedAlpha = 255;

    public NativeFriendListDriver(IGameGui gameGui) {
        this.gameGui = gameGui;
    }

    public bool IsAnySocialWindowVisible() {
        foreach (var addonName in SocialAddonNames) {
            var addonPtr = this.gameGui.GetAddonByName(addonName, 1);
            if (addonPtr.Address == nint.Zero) continue;

            var addon = (AtkUnitBase*)addonPtr.Address;
            if (!addon->IsVisible) continue;

            // Ignore our own cloaked FriendList instance
            if (addonName == "FriendList" && this.hasSavedVisualState) continue;
            return true;
        }

        return false;
    }

    public bool OpenNativeWindow() {
        if (this.IsAnySocialWindowVisible()) return false;

        var uiModule = UIModule.Instance();
        if (uiModule == null) return false;

        uiModule->ExecuteMainCommand(FriendListMainCommandId);
        return true;
    }

    public void CloseNativeWindow() {
        this.RestoreAddon();

        var addonPtr = this.gameGui.GetAddonByName("FriendList", 1);
        if (addonPtr.Address != nint.Zero) {
            var addon = (AtkUnitBase*)addonPtr.Address;
            if (addon->IsVisible) addon->Close(true);
        }

        var agent = (AgentInterface*)AgentFriendlist.Instance();
        if (agent != null && agent->IsAgentActive()) agent->Hide();
    }

    public void CloakAddon(nint addonAddress) {
        if (addonAddress == nint.Zero) return;

        var addon = (AtkUnitBase*)addonAddress;
        if (!this.hasSavedVisualState && addon->X > -5000 && addon->Y > -5000) {
            this.savedX = addon->X;
            this.savedY = addon->Y;
            this.savedAlpha = addon->Alpha > 0 ? addon->Alpha : (byte)255;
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