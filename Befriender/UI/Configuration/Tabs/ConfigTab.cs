namespace Befriender.UI.Configuration.Tabs;

using Befriender.Core.Configuration.Contracts;
using Befriender.Core.Localization.Contracts;
using Befriender.UI.MainWindow.Components;
using Befriender.UI.MainWindow.Contracts;
using Befriender.UI.Theme.Contracts;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Interface.Components;
using System;
using System.Diagnostics;
using System.Linq;
using System.Numerics;

public class ConfigTab : ITab {
    private static readonly VirtualKey[] AvailableKeys = Enum.GetValues<VirtualKey>();
    private static readonly string[] AvailableKeyNames = AvailableKeys.Select(k => k.ToString()).ToArray();

    private IConfigurationService configurationService;
    private ILocalizationService loc;
    private IThemeService themeService;
    private GroupManagementComponent groupComponent;
    private TagManagementComponent tagComponent;

    public string InternalName => "Tab_Config";
    public string Name => this.loc.Translate("Tab_Config");
    public int Order => 40;
    public bool IsProfilePanelOpen => false;

    public ConfigTab(
        IConfigurationService configurationService,
        ILocalizationService loc,
        IThemeService themeService,
        GroupManagementComponent groupComponent,
        TagManagementComponent tagComponent) {

        this.configurationService = configurationService;
        this.loc = loc;
        this.themeService = themeService;
        this.groupComponent = groupComponent;
        this.tagComponent = tagComponent;
    }

    public void Draw() {
        float footerHeight = ImGui.GetFrameHeight() + (ImGui.GetStyle().ItemSpacing.Y * 3);

        if (ImGui.BeginChild("ConfigContent", new Vector2(0, -footerHeight))) {
            if (ImGui.BeginTabBar("ConfigurationTabBar")) {
                if (ImGui.BeginTabItem(this.loc.Translate("Tab_General"))) {
                    ImGui.Spacing();
                    this.DrawGeneralConfiguration();
                    ImGui.EndTabItem();
                }

                if (ImGui.BeginTabItem(this.loc.Translate("Tab_Groups"))) {
                    ImGui.Spacing();
                    this.groupComponent.Draw();
                    ImGui.EndTabItem();
                }

                if (ImGui.BeginTabItem(this.loc.Translate("Tab_Tags"))) {
                    ImGui.Spacing();
                    this.tagComponent.Draw();
                    ImGui.EndTabItem();
                }

                ImGui.EndTabBar();
            }
        }
        ImGui.EndChild();
    }

    private void DrawGeneralConfiguration() {
        var config = this.configurationService.GetConfig();
        bool configChanged = false;

        ImGui.Text(this.loc.Translate("Config_ThemeSettings"));
        ImGui.Separator();

        var themes = this.themeService.GetAvailableThemes();
        var themeArray = themes.ToArray();
        int currentIndex = Math.Max(0, Array.IndexOf(themeArray, this.themeService.CurrentThemeName));

        if (ImGui.Combo(this.loc.Translate("Config_Theme"), ref currentIndex, themeArray, themeArray.Length)) this.themeService.SetTheme(themeArray[currentIndex]);

        ImGui.Spacing();
        ImGui.Text(this.loc.Translate("Config_ThemesDirectory"));

        string themeDir = this.themeService.ThemesDirectory;
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - 100f);
        ImGui.InputText("##themeDir", ref themeDir, 1024, ImGuiInputTextFlags.ReadOnly);
        ImGui.SameLine();

        if (ImGui.Button(this.loc.Translate("Config_OpenDirectory"), new Vector2(90f, 0))) {
            try {
                Process.Start(new ProcessStartInfo {
                    FileName = this.themeService.ThemesDirectory,
                    UseShellExecute = true
                });
            }
            catch {
                // Ignore if the OS fails to open the directory
            }
        }

        ImGui.Spacing();
        ImGui.Text(this.loc.Translate("Config_AutomationSettings"));
        ImGui.SameLine();
        ImGuiComponents.HelpMarker(this.loc.Translate("Tooltip_CrossWorldSyncHelp"));
        ImGui.Separator();

        bool syncOnLogin = config.SyncOnLogin;
        if (ImGui.Checkbox(this.loc.Translate("Config_SyncOnLogin"), ref syncOnLogin)) {
            config.SyncOnLogin = syncOnLogin;
            configChanged = true;
        }

        bool autoSyncFc = config.AutoSyncFreeCompanyOnLogin;
        if (ImGui.Checkbox(this.loc.Translate("Config_AutoSyncFC"), ref autoSyncFc)) {
            config.AutoSyncFreeCompanyOnLogin = autoSyncFc;
            configChanged = true;
        }

        bool syncOnTerritory = config.SyncOnTerritoryChange;
        if (ImGui.Checkbox(this.loc.Translate("Config_SyncOnZoneChange"), ref syncOnTerritory)) {
            config.SyncOnTerritoryChange = syncOnTerritory;
            configChanged = true;
        }

        ImGui.Spacing();
        ImGui.Text(this.loc.Translate("Config_BackgroundSync"));
        ImGui.Separator();

        int min = config.MinSyncIntervalMinutes;
        if (ImGui.SliderInt(this.loc.Translate("Config_MinInterval"), ref min, 5, 45)) {
            config.MinSyncIntervalMinutes = min;
            if (config.MaxSyncIntervalMinutes - min < 15) config.MaxSyncIntervalMinutes = min + 15;
            configChanged = true;
        }

        int max = config.MaxSyncIntervalMinutes;
        if (ImGui.SliderInt(this.loc.Translate("Config_MaxInterval"), ref max, 20, 60)) {
            config.MaxSyncIntervalMinutes = max;
            if (max - config.MinSyncIntervalMinutes < 15) config.MinSyncIntervalMinutes = max - 15;
            configChanged = true;
        }

        ImGui.Spacing();
        ImGui.Text(this.loc.Translate("Config_ProximitySettings"));
        ImGui.Separator();

        bool enableProximity = config.EnableProximityDetection;
        if (ImGui.Checkbox(this.loc.Translate("Config_EnableProximity"), ref enableProximity)) {
            config.EnableProximityDetection = enableProximity;
            configChanged = true;
        }

        if (enableProximity) {
            ImGui.Indent();
            bool notifyFriends = config.NotifyOnNearbyFriends;
            if (ImGui.Checkbox(this.loc.Translate("Config_NotifyNearbyFriends"), ref notifyFriends)) {
                config.NotifyOnNearbyFriends = notifyFriends;
                configChanged = true;
            }

            bool notifyArchived = config.NotifyOnNearbyArchived;
            if (ImGui.Checkbox(this.loc.Translate("Config_NotifyNearbyArchived"), ref notifyArchived)) {
                config.NotifyOnNearbyArchived = notifyArchived;
                configChanged = true;
            }

            bool showOnMinimap = config.ShowFriendsOnMinimap;
            if (ImGui.Checkbox(this.loc.Translate("Config_ShowOnMinimap"), ref showOnMinimap)) {
                config.ShowFriendsOnMinimap = showOnMinimap;
                configChanged = true;
            }
            ImGui.Unindent();
        }

        ImGui.Spacing();
        ImGui.Text(this.loc.Translate("Config_ContactSettings"));
        ImGui.Separator();

        bool showShared = config.ShowSharedManualContacts;
        if (ImGui.Checkbox(this.loc.Translate("Config_ShowSharedManualContacts"), ref showShared)) {
            config.ShowSharedManualContacts = showShared;
            configChanged = true;
        }

        ImGui.Spacing();
        ImGui.Text(this.loc.Translate("Config_NameplateSettings"));
        ImGui.Separator();

        bool enableNameplate = config.EnableOthersNameplateColor;
        if (ImGui.Checkbox(this.loc.Translate("Config_EnableOthersNameplateColor"), ref enableNameplate)) {
            config.EnableOthersNameplateColor = enableNameplate;
            configChanged = true;
        }

        if (enableNameplate) {
            ImGui.Indent();
            var color = config.OthersNameplateColor;
            if (ImGui.ColorEdit4(this.loc.Translate("Config_OthersNameplateColor"), ref color, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.AlphaBar)) {
                config.OthersNameplateColor = color;
                configChanged = true;
            }
            ImGui.Unindent();
        }

        ImGui.Spacing();
        ImGui.Text(this.loc.Translate("Config_HotkeySettings"));
        ImGui.Separator();

        bool ctrl = config.HotkeyCtrl;
        if (ImGui.Checkbox("Ctrl", ref ctrl)) {
            config.HotkeyCtrl = ctrl;
            configChanged = true;
        }
        ImGui.SameLine();

        bool shift = config.HotkeyShift;
        if (ImGui.Checkbox("Shift", ref shift)) {
            config.HotkeyShift = shift;
            configChanged = true;
        }
        ImGui.SameLine();

        bool alt = config.HotkeyAlt;
        if (ImGui.Checkbox("Alt", ref alt)) {
            config.HotkeyAlt = alt;
            configChanged = true;
        }

        int currentKeyIndex = Array.IndexOf(AvailableKeys, config.Hotkey);
        if (currentKeyIndex < 0) currentKeyIndex = 0;

        if (ImGui.Combo(this.loc.Translate("Config_Hotkey"), ref currentKeyIndex, AvailableKeyNames, AvailableKeyNames.Length)) {
            config.Hotkey = AvailableKeys[currentKeyIndex];
            configChanged = true;
        }

        if (configChanged) this.configurationService.Save();
    }
}