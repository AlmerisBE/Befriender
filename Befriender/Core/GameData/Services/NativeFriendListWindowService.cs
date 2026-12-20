namespace Befriender.Core.GameData.Services;

using Befriender.Core.Sources.Friends.Contracts;
using Befriender.UI.MainWindow.Contracts;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using System;

public unsafe class NativeFriendListWindowService : IFriendListWindowController, INativeFriendListLauncher, IDisposable {
    private const uint FriendListMainCommandId = 13;
    private static readonly string[] ContainerAddonNames = { "Social", "SocialBase" };

    private IGameGui gameGui;
    private IClientState clientState;
    private ICondition condition;
    private IFramework framework;

    private ushort trackedParentAddonId;
    private int pendingCloseVerificationFrames;

    public event Action? ManualToggleTriggered;

    public NativeFriendListWindowService(
        IGameGui gameGui,
        IClientState clientState,
        ICondition condition,
        IFramework framework) {

        this.gameGui = gameGui;
        this.clientState = clientState;
        this.condition = condition;
        this.framework = framework;

        this.framework.Update += this.OnFrameworkUpdate;
        this.clientState.Logout += this.OnLogout;
    }

    public bool IsFriendListOpen {
        get {
            bool isVisible = this.IsAddonVisibleByName("FriendList", out ushort parentId);
            if (isVisible && parentId != 0) this.trackedParentAddonId = parentId;
            return isVisible;
        }
    }

    public bool CanManipulateFriendList() {
        if (!this.clientState.IsLoggedIn || this.clientState.IsGPosing) return false;

        return !this.condition[ConditionFlag.BetweenAreas] &&
               !this.condition[ConditionFlag.BetweenAreas51] &&
               !this.condition[ConditionFlag.BoundByDuty] &&
               !this.condition[ConditionFlag.BoundByDuty56] &&
               !this.condition[ConditionFlag.OccupiedInCutSceneEvent] &&
               !this.condition[ConditionFlag.WatchingCutscene];
    }

    public bool OpenFriendList() {
        this.pendingCloseVerificationFrames = 0;

        if (this.IsFriendListOpen) return true;
        if (!this.CanManipulateFriendList()) return false;

        return this.ExecuteNativeMainCommand(FriendListMainCommandId);
    }

    public void CloseFriendList() {
        bool isFriendListVisible = this.IsFriendListOpen;
        bool closedContainer = this.TryCloseVisibleContainerAddon();

        if (!isFriendListVisible && !closedContainer) {
            this.pendingCloseVerificationFrames = 0;
            return;
        }

        if (closedContainer) {
            this.pendingCloseVerificationFrames = 15;
            return;
        }

        if (isFriendListVisible && this.CanManipulateFriendList()) {
            if (this.ExecuteNativeMainCommand(FriendListMainCommandId)) this.pendingCloseVerificationFrames = 15;
        }
    }

    public void ToggleFriendList() {
        this.ManualToggleTriggered?.Invoke();

        if (this.IsFriendListOpen) this.CloseFriendList();
        else this.OpenFriendList();
    }

    private bool TryCloseVisibleContainerAddon() {
        if (this.trackedParentAddonId != 0) {
            ushort parentId = this.trackedParentAddonId;
            this.trackedParentAddonId = 0;
            if (this.TryCloseAddonById(parentId)) return true;
        }

        foreach (var containerName in ContainerAddonNames) {
            if (this.TryCloseAddonByName(containerName)) return true;
        }

        return false;
    }

    internal static bool IsContainerAddonName(string? addonName) {
        if (string.IsNullOrEmpty(addonName)) return false;

        foreach (var containerName in ContainerAddonNames) {
            if (string.Equals(addonName, containerName, StringComparison.Ordinal)) return true;
        }

        return false;
    }

    private void OnFrameworkUpdate(IFramework fw) {
        if (this.pendingCloseVerificationFrames <= 0) return;

        this.pendingCloseVerificationFrames--;
        if (this.pendingCloseVerificationFrames > 0) return;

        // Verify that neither the parent Social container nor FriendList survived due to unfocused window state
        if (this.TryCloseVisibleContainerAddon()) return;

        if (this.IsFriendListOpen && this.CanManipulateFriendList()) this.ExecuteNativeMainCommand(FriendListMainCommandId);
    }

    private void OnLogout(int type, int code) {
        this.trackedParentAddonId = 0;
        this.pendingCloseVerificationFrames = 0;
    }

    protected virtual bool IsAddonVisibleByName(string addonName, out ushort parentId) {
        parentId = 0;
        var addonPtr = this.gameGui.GetAddonByName(addonName, 1);
        if (addonPtr.Address == nint.Zero) return false;

        var addon = (AtkUnitBase*)addonPtr.Address;
        if (!addon->IsVisible) return false;

        parentId = addon->ParentId;
        return true;
    }

    protected virtual bool TryCloseAddonById(ushort addonId) {
        if (addonId == 0) return false;

        var unitMgr = RaptureAtkUnitManager.Instance();
        if (unitMgr == null) return false;

        var addon = unitMgr->GetAddonById(addonId);
        if (addon == null || !addon->IsVisible) return false;

        // Guard against recycled AddonIds pointing to an unrelated UI window
        if (!IsContainerAddonName(addon->NameString)) return false;

        addon->Close(true);
        return true;
    }

    protected virtual bool TryCloseAddonByName(string addonName) {
        var addonPtr = this.gameGui.GetAddonByName(addonName, 1);
        if (addonPtr.Address == nint.Zero) return false;

        var addon = (AtkUnitBase*)addonPtr.Address;
        if (!addon->IsVisible) return false;

        addon->Close(true);
        return true;
    }

    protected virtual bool ExecuteNativeMainCommand(uint commandId) {
        var uiModule = UIModule.Instance();
        if (uiModule == null) return false;

        uiModule->ExecuteMainCommand(commandId);
        return true;
    }

    public void Dispose() {
        this.framework.Update -= this.OnFrameworkUpdate;
        this.clientState.Logout -= this.OnLogout;
    }
}