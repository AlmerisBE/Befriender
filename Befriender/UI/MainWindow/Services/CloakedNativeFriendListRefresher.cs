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
    private DateTime minCompletionUtc = DateTime.MinValue;
    private DateTime sessionDeadlineUtc = DateTime.MinValue;
    private DateTime lastRefreshUtc = DateTime.MinValue;

    internal TimeSpan MinSessionDuration = TimeSpan.FromMilliseconds(2500);
    internal TimeSpan MaxSessionDuration = TimeSpan.FromMilliseconds(4500);
    internal TimeSpan AutomatedCooldown = TimeSpan.FromSeconds(60);
    internal TimeSpan ManualCooldown = TimeSpan.FromSeconds(5);

    public bool IsRefreshing => this.isCloakedSessionActive;

    public bool CanCompleteRefresh => !this.isCloakedSessionActive || DateTime.UtcNow >= this.minCompletionUtc;

    public bool IsNativeWindowOpen => this.driver.IsAnySocialWindowVisible();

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

        this.addonLifecycle.RegisterListener(AddonEvent.PostSetup, "FriendList", this.OnFriendListCloakTick);
        this.addonLifecycle.RegisterListener(AddonEvent.PreUpdate, "FriendList", this.OnFriendListCloakTick);
        this.addonLifecycle.RegisterListener(AddonEvent.PreDraw, "FriendList", this.OnFriendListCloakTick);
        this.addonLifecycle.RegisterListener(AddonEvent.PreFinalize, "FriendList", this.OnFriendListPreFinalize);

        this.framework.Update += this.OnFrameworkUpdate;
        this.clientState.Logout += this.OnLogout;
    }

    public SilentRefreshAttemptResult TryTriggerSilentRefresh(bool isUserInitiated) {
        if (this.isCloakedSessionActive) return SilentRefreshAttemptResult.Started;
        if (this.driver.IsAnySocialWindowVisible()) return SilentRefreshAttemptResult.SkippedNativeWindowOpen;
        if (!this.IsClientReadyForNativeCommand()) return SilentRefreshAttemptResult.DeferredClientBusy;

        var now = DateTime.UtcNow;
        var requiredCooldown = isUserInitiated ? this.ManualCooldown : this.AutomatedCooldown;
        if ((now - this.lastRefreshUtc) < requiredCooldown) return SilentRefreshAttemptResult.SkippedCooldown;

        this.isCloakedSessionActive = true;
        this.lastRefreshUtc = now;
        this.minCompletionUtc = now.Add(this.MinSessionDuration);
        this.sessionDeadlineUtc = now.Add(this.MaxSessionDuration);

        if (!this.driver.OpenNativeWindow()) {
            this.isCloakedSessionActive = false;
            this.minCompletionUtc = DateTime.MinValue;
            this.sessionDeadlineUtc = DateTime.MinValue;
            return SilentRefreshAttemptResult.DeferredClientBusy;
        }

        return SilentRefreshAttemptResult.Started;
    }

    public void NotifyDataSynchronized() {
        if (this.isCloakedSessionActive && this.CanCompleteRefresh) this.EndCloakedSession();
    }

    private bool IsClientReadyForNativeCommand() {
        if (!this.clientState.IsLoggedIn || this.clientState.IsGPosing || !this.clientState.IsClientIdle()) return false;

        return !this.condition[ConditionFlag.BetweenAreas] &&
               !this.condition[ConditionFlag.BetweenAreas51] &&
               !this.condition[ConditionFlag.BoundByDuty] &&
               !this.condition[ConditionFlag.BoundByDuty56] &&
               !this.condition[ConditionFlag.OccupiedInCutSceneEvent] &&
               !this.condition[ConditionFlag.WatchingCutscene];
    }

    private void OnFriendListCloakTick(AddonEvent type, AddonArgs args) {
        if (this.isCloakedSessionActive) this.driver.CloakAddon(args.Addon.Address);
    }

    private void OnFriendListPreFinalize(AddonEvent type, AddonArgs args) {
        if (this.isCloakedSessionActive) {
            this.driver.RestoreAddon(args.Addon.Address);
            this.isCloakedSessionActive = false;
        }
        else {
            // Player manually closed the native Friend List after viewing fresh server data
            this.lastRefreshUtc = DateTime.UtcNow;
        }
    }

    private void OnFrameworkUpdate(IFramework fw) {
        if (!this.isCloakedSessionActive) return;

        bool isTransitioning = this.condition[ConditionFlag.BetweenAreas] || this.condition[ConditionFlag.BetweenAreas51];
        if (isTransitioning || DateTime.UtcNow >= this.sessionDeadlineUtc) this.EndCloakedSession();
    }

    private void EndCloakedSession() {
        this.isCloakedSessionActive = false;
        this.minCompletionUtc = DateTime.MinValue;
        this.sessionDeadlineUtc = DateTime.MinValue;
        this.driver.CloseNativeWindow();
    }

    private void OnLogout(int type, int code) {
        if (this.isCloakedSessionActive) this.EndCloakedSession();
        this.lastRefreshUtc = DateTime.MinValue;
    }

    public void Dispose() {
        if (this.isCloakedSessionActive) this.EndCloakedSession();

        this.addonLifecycle.UnregisterListener(AddonEvent.PostSetup, "FriendList", this.OnFriendListCloakTick);
        this.addonLifecycle.UnregisterListener(AddonEvent.PreUpdate, "FriendList", this.OnFriendListCloakTick);
        this.addonLifecycle.UnregisterListener(AddonEvent.PreDraw, "FriendList", this.OnFriendListCloakTick);
        this.addonLifecycle.UnregisterListener(AddonEvent.PreFinalize, "FriendList", this.OnFriendListPreFinalize);

        this.framework.Update -= this.OnFrameworkUpdate;
        this.clientState.Logout -= this.OnLogout;
    }
}