namespace Befriender.UI.MainWindow.Services;

using Befriender.Core.Sources.Friends.Contracts;
using Befriender.UI.MainWindow.Contracts;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using System;

public class CloakedNativeFriendListRefresher : INativeFriendListRefresher, IDisposable {
    private INativeFriendListDriver driver;
    private IAddonLifecycle addonLifecycle;
    private IClientState clientState;
    private ICondition condition;
    private IFramework framework;

    private bool isCloakedSessionActive;
    private DateTime sessionDeadlineUtc = DateTime.MinValue;
    private DateTime lastRefreshUtc = DateTime.MinValue;

    internal TimeSpan MaxSessionDuration = TimeSpan.FromMilliseconds(1500);
    internal TimeSpan AutomatedCooldown = TimeSpan.FromSeconds(60);
    internal TimeSpan ManualCooldown = TimeSpan.FromSeconds(5);

    public bool IsRefreshing => this.isCloakedSessionActive;

    public CloakedNativeFriendListRefresher(
        INativeFriendListDriver driver,
        IAddonLifecycle addonLifecycle,
        IClientState clientState,
        ICondition condition,
        IFramework framework) {

        this.driver = driver;
        this.addonLifecycle = addonLifecycle;
        this.clientState = clientState;
        this.condition = condition;
        this.framework = framework;

        this.addonLifecycle.RegisterListener(AddonEvent.PostSetup, "FriendList", this.OnFriendListPostSetup);
        this.addonLifecycle.RegisterListener(AddonEvent.PreDraw, "FriendList", this.OnFriendListPreDraw);
        this.addonLifecycle.RegisterListener(AddonEvent.PreFinalize, "FriendList", this.OnFriendListPreFinalize);

        this.framework.Update += this.OnFrameworkUpdate;
        this.clientState.Logout += this.OnLogout;
    }

    public bool TryTriggerSilentRefresh(bool isUserInitiated) {
        if (this.isCloakedSessionActive) return true;
        if (!this.CanExecuteSilentRefresh(isUserInitiated)) return false;

        // Never cloak or interfere if the player already opened the native Friend List manually
        if (this.driver.IsNativeWindowVisible()) return false;

        this.isCloakedSessionActive = true;
        var now = DateTime.UtcNow;
        this.lastRefreshUtc = now;
        this.sessionDeadlineUtc = now.Add(this.MaxSessionDuration);

        if (!this.driver.ShowAgent()) {
            this.isCloakedSessionActive = false;
            return false;
        }

        return true;
    }

    public void NotifyDataSynchronized() {
        if (this.isCloakedSessionActive) this.EndCloakedSession();
    }

    private bool CanExecuteSilentRefresh(bool isUserInitiated) {
        if (!this.clientState.IsLoggedIn || !this.clientState.IsClientIdle()) return false;

        if (this.condition[ConditionFlag.BetweenAreas] ||
            this.condition[ConditionFlag.BetweenAreas51] ||
            this.condition[ConditionFlag.BoundByDuty] ||
            this.condition[ConditionFlag.BoundByDuty56] ||
            this.condition[ConditionFlag.OccupiedInCutSceneEvent] ||
            this.condition[ConditionFlag.WatchingCutscene]) {
            return false;
        }

        var requiredCooldown = isUserInitiated ? this.ManualCooldown : this.AutomatedCooldown;
        return (DateTime.UtcNow - this.lastRefreshUtc) >= requiredCooldown;
    }

    private void OnFriendListPostSetup(AddonEvent type, AddonArgs args) {
        if (this.isCloakedSessionActive) this.driver.CloakAddon(args.Addon.Address);
    }

    private void OnFriendListPreDraw(AddonEvent type, AddonArgs args) {
        if (this.isCloakedSessionActive) this.driver.CloakAddon(args.Addon.Address);
    }

    private void OnFriendListPreFinalize(AddonEvent type, AddonArgs args) {
        this.driver.RestoreAddon(args.Addon.Address);
        this.isCloakedSessionActive = false;
    }

    private void OnFrameworkUpdate(IFramework fw) {
        if (!this.isCloakedSessionActive) return;

        bool isTransitioning = this.condition[ConditionFlag.BetweenAreas] || this.condition[ConditionFlag.BetweenAreas51];
        if (isTransitioning || DateTime.UtcNow >= this.sessionDeadlineUtc) this.EndCloakedSession();
    }

    private void EndCloakedSession() {
        this.isCloakedSessionActive = false;
        this.sessionDeadlineUtc = DateTime.MinValue;
        this.driver.HideAgent();
    }

    private void OnLogout(int type, int code) {
        if (this.isCloakedSessionActive) this.EndCloakedSession();
        this.lastRefreshUtc = DateTime.MinValue;
    }

    public void Dispose() {
        if (this.isCloakedSessionActive) this.EndCloakedSession();

        this.addonLifecycle.UnregisterListener(AddonEvent.PostSetup, "FriendList", this.OnFriendListPostSetup);
        this.addonLifecycle.UnregisterListener(AddonEvent.PreDraw, "FriendList", this.OnFriendListPreDraw);
        this.addonLifecycle.UnregisterListener(AddonEvent.PreFinalize, "FriendList", this.OnFriendListPreFinalize);

        this.framework.Update -= this.OnFrameworkUpdate;
        this.clientState.Logout -= this.OnLogout;
    }
}