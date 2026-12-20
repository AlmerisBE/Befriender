namespace Befriender.UI.MainWindow.Components;

using Befriender.Core.Characters.Contracts;
using Befriender.Core.Localization.Contracts;
using Befriender.UI.MainWindow.Contracts;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using FFXIVClientStructs.FFXIV.Client.UI;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;

public class FriendStatusBarComponent : IDisposable {
    private ICharacterRegistry registry;
    private ILocalizationService loc;
    private ICharacterSource? friendSource;
    private INativeFriendListLauncher? nativeLauncher;

    private DateTime lastSyncTime = DateTime.MinValue;
    private int onlineCount;
    private int vanillaCount;
    private int unsynchronizedCount;
    private int deletedCount;
    private int totalCount;

    public FriendStatusBarComponent(
        ICharacterRegistry registry,
        IEnumerable<ICharacterSource> sources,
        ILocalizationService loc)
        : this(registry, sources, loc, null) {
    }

    [ActivatorUtilitiesConstructor]
    public FriendStatusBarComponent(
        ICharacterRegistry registry,
        IEnumerable<ICharacterSource> sources,
        ILocalizationService loc,
        INativeFriendListLauncher? nativeLauncher) {

        this.registry = registry;
        this.loc = loc;
        this.nativeLauncher = nativeLauncher;

        this.friendSource = sources.FirstOrDefault(s => s.Name == "FriendList");
        this.registry.RegistryUpdated += this.OnRegistryUpdated;

        this.RecalculateCounts();
    }

    private void OnRegistryUpdated() {
        this.lastSyncTime = DateTime.UtcNow;
        this.RecalculateCounts();
    }

    private void RecalculateCounts() {
        var allCharacters = this.registry.GetAllCharacters();

        int online = 0, vanilla = 0, unsynchronized = 0, deleted = 0;
        foreach (var c in allCharacters) {
            bool isDeleted = string.IsNullOrEmpty(c.Name);
            bool isVanilla = this.friendSource != null && c.ActiveSourceIds.Contains(this.friendSource.SourceId);

            if (isVanilla && !isDeleted) {
                vanilla++;
                if (c.IsOnline) online++;
            }

            if (!c.IsActivelyTracked && !isDeleted) unsynchronized++;
            if (isDeleted) deleted++;
        }

        this.onlineCount = online;
        this.vanillaCount = vanilla;
        this.unsynchronizedCount = unsynchronized;
        this.deletedCount = deleted;
        this.totalCount = allCharacters.Count;
    }

    public void Draw() {
        bool isNativeOpen = this.nativeLauncher != null && this.nativeLauncher.IsFriendListOpen;

        if (ImGuiComponents.IconButton(FontAwesomeIcon.AddressBook)) {
            if (this.nativeLauncher != null) this.nativeLauncher.ToggleFriendList();
            else {
                unsafe {
                    var uiModule = UIModule.Instance();
                    if (uiModule != null) uiModule->ExecuteMainCommand(13);
                }
            }
        }

        if (ImGui.IsItemHovered()) {
            string tooltipKey = isNativeOpen ? "Tooltip_CloseNativeList" : "Tooltip_OpenNativeList";
            ImGui.SetTooltip(this.loc.Translate(tooltipKey));
        }

        ImGui.SameLine();
        ImGuiComponents.HelpMarker(this.loc.Translate("Tooltip_CrossWorldSyncHelp"));

        ImGui.SameLine();

        bool isCurrentlySyncing = (this.friendSource != null && this.friendSource.IsSyncing) || this.lastSyncTime == DateTime.MinValue;

        string syncText;
        if (isCurrentlySyncing) syncText = this.loc.Translate("Status_Scanning");
        else {
            var diff = DateTime.UtcNow - this.lastSyncTime;
            if (diff < TimeSpan.Zero) diff = TimeSpan.Zero;
            string timeStr;

            if (diff.TotalDays >= 1) timeStr = this.loc.Translate("Status_DaysAgo", (int)diff.TotalDays);
            else if (diff.TotalHours >= 1) timeStr = this.loc.Translate("Status_HoursAgo", (int)diff.TotalHours);
            else if (diff.TotalMinutes >= 1) timeStr = this.loc.Translate("Status_MinutesAgo", (int)diff.TotalMinutes);
            else timeStr = this.loc.Translate("Status_JustNow");

            syncText = this.loc.Translate("Status_LastSync", timeStr);
        }

        var compactText = this.loc.Translate("Status_CompactCounts", syncText, this.onlineCount, this.totalCount);
        var tooltipText = this.loc.Translate("Status_TooltipCounts", this.onlineCount, this.vanillaCount, this.unsynchronizedCount, this.deletedCount, this.totalCount);

        var textSize = ImGui.CalcTextSize(compactText);
        var rightAlignPos = ImGui.GetWindowWidth() - textSize.X - (ImGui.GetStyle().WindowPadding.X * 2);

        ImGui.SetCursorPosX(Math.Max(rightAlignPos, ImGui.GetCursorPosX()));
        ImGui.Text(compactText);

        if (ImGui.IsItemHovered()) ImGui.SetTooltip(tooltipText);
    }

    public void Dispose() {
        this.registry.RegistryUpdated -= this.OnRegistryUpdated;
    }
}