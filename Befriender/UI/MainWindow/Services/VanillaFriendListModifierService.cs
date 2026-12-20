namespace Befriender.UI.MainWindow.Services;

using Befriender.Core.Characters.Contracts;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Memory;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Graphics;
using FFXIVClientStructs.FFXIV.Component.GUI;
using System;
using System.Collections.Generic;
using System.Linq;

public unsafe class VanillaFriendListModifierService : IDisposable {
    private const int MaxTraversalDepth = 16;

    private struct NodeState {
        public string Text;
        public ByteColor Color;
    }

    private IAddonLifecycle addonLifecycle;
    private ICharacterRegistry registry;
    private IPluginLog pluginLog;

    private Dictionary<nint, NodeState> originalNodeStates = new();
    private HashSet<nint> activeNodesThisFrame = new();
    private List<nint> staleKeysToRemove = new();
    private nint trackedAddonAddress = nint.Zero;

    private volatile HashSet<string> cachedMarkedCharacters = new(StringComparer.OrdinalIgnoreCase);

    public VanillaFriendListModifierService(IAddonLifecycle addonLifecycle, ICharacterRegistry registry, IPluginLog pluginLog) {
        this.addonLifecycle = addonLifecycle;
        this.registry = registry;
        this.pluginLog = pluginLog;

        this.registry.RegistryUpdated += this.UpdateMarkedCharactersCache;
        this.addonLifecycle.RegisterListener(AddonEvent.PreDraw, "FriendList", this.OnFriendListPreDraw);
        this.addonLifecycle.RegisterListener(AddonEvent.PreFinalize, "FriendList", this.OnFriendListPreFinalize);

        this.UpdateMarkedCharactersCache();
    }

    private void UpdateMarkedCharactersCache() {
        this.cachedMarkedCharacters = this.registry.GetAllCharacters()
            .Where(c => c.IsMarkedForRemoval && !string.IsNullOrEmpty(c.Name))
            .Select(c => c.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private void OnFriendListPreFinalize(AddonEvent type, AddonArgs args) {
        this.originalNodeStates.Clear();
        this.activeNodesThisFrame.Clear();
        this.trackedAddonAddress = nint.Zero;
    }

    private void OnFriendListPreDraw(AddonEvent type, AddonArgs args) {
        try {
            this.activeNodesThisFrame.Clear();

            var addonAddress = args.Addon.Address;
            var addon = (AtkUnitBase*)addonAddress;
            if (addon == null || !addon->IsVisible) {
                this.originalNodeStates.Clear();
                this.trackedAddonAddress = nint.Zero;
                return;
            }

            if (addonAddress != this.trackedAddonAddress) {
                this.originalNodeStates.Clear();
                this.trackedAddonAddress = addonAddress;
            }

            var markedNames = this.cachedMarkedCharacters;
            if (markedNames.Count > 0 || this.originalNodeStates.Count > 0) {
                this.TraverseAndColor(&addon->UldManager, markedNames, 0, true);
            }

            this.CleanupStaleNodes();
        }
        catch (Exception ex) {
            this.pluginLog.Error(ex, "Failed to apply native colors to FriendList.");
        }
    }

    private void TraverseAndColor(AtkUldManager* uldManager, HashSet<string> markedNames, int depth, bool parentVisible) {
        if (uldManager == null || depth > MaxTraversalDepth) return;

        for (int i = 0; i < uldManager->NodeListCount; i++) {
            var node = uldManager->NodeList[i];
            if (node == null) continue;

            bool isVisible = parentVisible && node->IsVisible();

            if (node->Type == NodeType.Text) {
                var textNode = (AtkTextNode*)node;
                var nodePtr = (nint)textNode;

                if (!isVisible) {
                    // Restore original color before node is recycled for another entry or dropped as stale
                    if (this.originalNodeStates.TryGetValue(nodePtr, out var hiddenState)) {
                        textNode->TextColor = hiddenState.Color;
                        this.originalNodeStates.Remove(nodePtr);
                    }
                    continue;
                }

                if (markedNames.Count == 0) {
                    if (this.originalNodeStates.TryGetValue(nodePtr, out var previousState)) {
                        textNode->TextColor = previousState.Color;
                        this.originalNodeStates.Remove(nodePtr);
                    }
                    continue;
                }

                byte* stringPtr = (byte*)textNode->NodeText.StringPtr;
                if (stringPtr != null) {
                    var text = MemoryHelper.ReadSeStringNullTerminated((nint)stringPtr).TextValue.Trim();

                    if (!string.IsNullOrEmpty(text) && markedNames.Contains(text)) {
                        if (!this.originalNodeStates.TryGetValue(nodePtr, out var state) || state.Text != text) {
                            this.originalNodeStates[nodePtr] = new NodeState {
                                Text = text,
                                Color = textNode->TextColor
                            };
                        }

                        textNode->TextColor = new ByteColor { A = 255, R = 255, G = 75, B = 75 };
                        this.activeNodesThisFrame.Add(nodePtr);
                    }
                    else if (this.originalNodeStates.TryGetValue(nodePtr, out var previousState)) {
                        textNode->TextColor = previousState.Color;
                        this.originalNodeStates.Remove(nodePtr);
                    }
                }
            }
            else if ((ushort)node->Type >= 1000 && (isVisible || this.originalNodeStates.Count > 0)) {
                var compNode = (AtkComponentNode*)node;
                if (compNode->Component != null) this.TraverseAndColor(&compNode->Component->UldManager, markedNames, depth + 1, isVisible);
            }
        }
    }

    private void CleanupStaleNodes() {
        if (this.originalNodeStates.Count == 0) return;

        this.staleKeysToRemove.Clear();

        foreach (var kvp in this.originalNodeStates) {
            if (!this.activeNodesThisFrame.Contains(kvp.Key)) this.staleKeysToRemove.Add(kvp.Key);
        }

        foreach (var key in this.staleKeysToRemove) this.originalNodeStates.Remove(key);
    }

    public void Dispose() {
        this.registry.RegistryUpdated -= this.UpdateMarkedCharactersCache;
        this.addonLifecycle.UnregisterListener(AddonEvent.PreDraw, "FriendList", this.OnFriendListPreDraw);
        this.addonLifecycle.UnregisterListener(AddonEvent.PreFinalize, "FriendList", this.OnFriendListPreFinalize);
        this.originalNodeStates.Clear();
        this.activeNodesThisFrame.Clear();
        this.trackedAddonAddress = nint.Zero;
    }
}
