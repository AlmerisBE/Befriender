namespace Befriender.UI.MainWindow.Services;

using Befriender.UI.MainWindow.Contracts;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;
using System.Collections.Generic;
using System.Linq;

public unsafe class NativeFriendListDriver : INativeFriendListDriver {
    private sealed class AddonVisualSnapshot {
        public short SavedX;
        public short SavedY;
        public byte SavedAlpha = 255;
        public ushort ParentId;
        public bool HasPosition;
        public bool HasAlpha;
        public bool IsClosing;
    }

    private const uint FriendListMainCommandId = 13;
    private const short OffscreenCoordinate = -10000;
    private const short ValidCoordinateFloor = -5000;
    private static readonly string[] SocialAddonNames = { "Social", "FriendList", "SocialList" };

    private IGameGui gameGui;
    private Dictionary<nint, AddonVisualSnapshot> cloakedAddons = new();

    public bool HasActiveCloakedAddons => this.cloakedAddons.Count > 0;

    public NativeFriendListDriver(IGameGui gameGui) {
        this.gameGui = gameGui;
    }

    public bool IsTrackedCloakedAddon(nint addonAddress) {
        return addonAddress != nint.Zero && this.cloakedAddons.ContainsKey(addonAddress);
    }

    public bool IsAnySocialWindowVisible() {
        this.PruneStaleTrackedAddons();

        foreach (var addonName in SocialAddonNames) {
            var addonPtr = this.gameGui.GetAddonByName(addonName, 1);
            if (addonPtr.Address == nint.Zero) continue;

            var addon = (AtkUnitBase*)addonPtr.Address;
            if (!addon->IsVisible) continue;
            if (this.cloakedAddons.ContainsKey(addonPtr.Address)) continue;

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

    public void CloakAddonOnSetup(nint addonAddress) {
        if (addonAddress == nint.Zero) return;

        var current = (AtkUnitBase*)addonAddress;
        int depth = 0;

        while (current != null && depth < 4) {
            nint ptr = (nint)current;
            var snapshot = this.GetOrCreateSnapshot(ptr);
            snapshot.ParentId = current->ParentId;

            if (!snapshot.HasAlpha && current->Alpha > 0) {
                snapshot.SavedAlpha = current->Alpha;
                snapshot.HasAlpha = true;
            }

            // Force zero opacity on setup while letting ADDON.DAT load coordinates before PreUpdate
            current->Alpha = 0;

            current = this.ResolveParentAddon(current->ParentId);
            depth++;
        }
    }

    public void CloakAddonOnFrame(nint addonAddress) {
        if (addonAddress == nint.Zero) return;

        var current = (AtkUnitBase*)addonAddress;
        int depth = 0;

        while (current != null && depth < 4) {
            nint ptr = (nint)current;
            var snapshot = this.GetOrCreateSnapshot(ptr);
            snapshot.ParentId = current->ParentId;

            if (!snapshot.HasAlpha && current->Alpha > 0) {
                snapshot.SavedAlpha = current->Alpha;
                snapshot.HasAlpha = true;
            }

            if (!snapshot.HasPosition && current->X > ValidCoordinateFloor && current->Y > ValidCoordinateFloor) {
                snapshot.SavedX = current->X;
                snapshot.SavedY = current->Y;
                snapshot.HasPosition = true;
            }

            current->Alpha = 0;
            current->X = OffscreenCoordinate;
            current->Y = OffscreenCoordinate;

            current = this.ResolveParentAddon(current->ParentId);
            depth++;
        }
    }

    public void CloseNativeWindow() {
        var socialPtr = this.gameGui.GetAddonByName("Social", 1).Address;
        var friendListPtr = this.gameGui.GetAddonByName("FriendList", 1).Address;
        var socialListPtr = this.gameGui.GetAddonByName("SocialList", 1).Address;

        nint dynamicParentPtr = nint.Zero;
        if (friendListPtr != nint.Zero) {
            var parent = this.ResolveParentAddon(((AtkUnitBase*)friendListPtr)->ParentId);
            if (parent != null) dynamicParentPtr = (nint)parent;
        }

        // 1. Close root container windows ("Social" / resolved parent) first so AgentSocial tears down all tabs
        bool closedContainer = false;
        if (socialPtr != nint.Zero) closedContainer |= this.CloseSingleCloakedAddon(socialPtr);
        if (dynamicParentPtr != nint.Zero && dynamicParentPtr != socialPtr) closedContainer |= this.CloseSingleCloakedAddon(dynamicParentPtr);

        foreach (var rootPtr in this.cloakedAddons.Where(kvp => kvp.Value.ParentId == 0).Select(kvp => kvp.Key).ToList()) {
            if (rootPtr != socialPtr && rootPtr != dynamicParentPtr && this.IsLiveAddonPointer(rootPtr)) {
                closedContainer |= this.CloseSingleCloakedAddon(rootPtr);
            }
        }

        // 2. Re-query child tab addons and close them if still visible
        var remainingFriendListPtr = this.gameGui.GetAddonByName("FriendList", 1).Address;
        if (remainingFriendListPtr != nint.Zero) this.CloseSingleCloakedAddon(remainingFriendListPtr);

        var remainingSocialListPtr = this.gameGui.GetAddonByName("SocialList", 1).Address;
        if (remainingSocialListPtr != nint.Zero && this.cloakedAddons.ContainsKey(remainingSocialListPtr)) {
            this.CloseSingleCloakedAddon(remainingSocialListPtr);
        }

        if (!closedContainer) {
            var agent = (AgentInterface*)AgentFriendlist.Instance();
            if (agent != null && agent->IsAgentActive()) agent->Hide();
        }

        this.PruneStaleTrackedAddons();
    }

    public void RevealCloakedWindow() {
        foreach (var kvp in this.cloakedAddons.ToList()) {
            if (this.IsLiveAddonPointer(kvp.Key)) this.RestoreSnapshotToAddon((AtkUnitBase*)kvp.Key, kvp.Value);
        }

        this.cloakedAddons.Clear();
    }

    public void FinalizeCloakedAddon(nint addonAddress) {
        if (addonAddress == nint.Zero) return;

        if (this.cloakedAddons.Remove(addonAddress, out var snapshot)) {
            this.RestoreSnapshotToAddon((AtkUnitBase*)addonAddress, snapshot);
        }
    }

    private bool CloseSingleCloakedAddon(nint addonAddress) {
        if (addonAddress == nint.Zero) return false;

        var addon = (AtkUnitBase*)addonAddress;
        this.cloakedAddons.TryGetValue(addonAddress, out var snapshot);

        if (!addon->IsVisible) {
            if (snapshot != null) {
                this.RestoreSnapshotToAddon(addon, snapshot);
                this.cloakedAddons.Remove(addonAddress);
            }
            return false;
        }

        // Restore genuine X/Y coordinates with Alpha = 0 during Close(true) so ADDON.DAT never records -10000
        if (snapshot != null && snapshot.HasPosition) {
            addon->X = snapshot.SavedX;
            addon->Y = snapshot.SavedY;
        }
        addon->Alpha = 0;

        addon->Close(true);

        // Keep cloaked off-screen throughout the multi-frame closing fade animation until PreFinalize
        if (addon->IsVisible) {
            var activeSnapshot = snapshot ?? this.GetOrCreateSnapshot(addonAddress);
            activeSnapshot.IsClosing = true;
            addon->Alpha = 0;
            addon->X = OffscreenCoordinate;
            addon->Y = OffscreenCoordinate;
        }
        else if (snapshot != null) {
            this.RestoreSnapshotToAddon(addon, snapshot);
            this.cloakedAddons.Remove(addonAddress);
        }

        return true;
    }

    private void RestoreSnapshotToAddon(AtkUnitBase* addon, AddonVisualSnapshot snapshot) {
        if (addon == null) return;

        if (snapshot.HasPosition) {
            addon->X = snapshot.SavedX;
            addon->Y = snapshot.SavedY;
        }

        addon->Alpha = snapshot.HasAlpha ? snapshot.SavedAlpha : (byte)255;
    }

    private AddonVisualSnapshot GetOrCreateSnapshot(nint addonAddress) {
        if (!this.cloakedAddons.TryGetValue(addonAddress, out var snapshot)) {
            snapshot = new AddonVisualSnapshot();
            this.cloakedAddons[addonAddress] = snapshot;
        }
        return snapshot;
    }

    private AtkUnitBase* ResolveParentAddon(ushort parentId) {
        if (parentId == 0) return null;

        var unitMgr = RaptureAtkUnitManager.Instance();
        return unitMgr != null ? unitMgr->GetAddonById(parentId) : null;
    }

    private bool IsLiveAddonPointer(nint targetAddress) {
        if (targetAddress == nint.Zero) return false;

        foreach (var addonName in SocialAddonNames) {
            if (this.gameGui.GetAddonByName(addonName, 1).Address == targetAddress) return true;
        }

        var friendListPtr = this.gameGui.GetAddonByName("FriendList", 1).Address;
        if (friendListPtr != nint.Zero) {
            var parent = this.ResolveParentAddon(((AtkUnitBase*)friendListPtr)->ParentId);
            if (parent != null && (nint)parent == targetAddress) return true;
        }

        return false;
    }

    private void PruneStaleTrackedAddons() {
        if (this.cloakedAddons.Count == 0) return;

        foreach (var key in this.cloakedAddons.Keys.ToList()) {
            if (!this.IsLiveAddonPointer(key)) this.cloakedAddons.Remove(key);
        }
    }
}