namespace Befriender.UI.MainWindow.Services;

using Befriender.Core.Sources.Friends.Contracts;
using Befriender.UI.MainWindow.Contracts;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using System;

public class CloakedNativeFriendListRefresher : INativeFriendListRefresher, IDisposable {
    private static readonly string[] CloakedAddonNames = { "Social", "FriendList", "SocialList" };

    private INativeFriendListDriver driver;
    private IAddonLifecycle addonLifecycle;
    private IClientState clientState;
    private ICondition condition;
    private IFramework framework;

    private bool isCloakedSessionActive;
    private DateTime minCompletionUtc = DateTime.MinValue;
    private DateTime sessionDeadlineUtc = DateTime.MinValue;
    private DateTime lastRefreshUtc = DateTime.MinValue;
    private DateTime lastCloseAttemptUtc = DateTime.MinValue;

    internal TimeSpan MinSessionDuration = TimeSpan.FromMilliseconds(2500);
    internal TimeSpan MaxSessionDuration = TimeSpan.FromMilliseconds(4500);
    internal TimeSpan AutomatedCooldown = TimeSpan.FromSeconds(60);
    internal TimeSpan ManualCooldown = TimeSpan.FromSeconds(5);
    internal TimeSpan CloseRetryInterval = TimeSpan.FromMilliseconds(500);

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

        foreach (var addonName in CloakedAddonNames) {
            this.addonLifecycle.RegisterListener(AddonEvent.PostSetup, addonName, this.OnAddonPostSetup);
            this.addonLifecycle.RegisterListener(AddonEvent.PreUpdate, addonName, this.OnAddonPreFrame);
            this.addonLifecycle.RegisterListener(AddonEvent.PreDraw, addonName, this.OnAddonPreFrame);
            this.addonLifecycle.RegisterListener(AddonEvent.PreFinalize, addonName, this.OnAddonPreFinalize);
        }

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

    public void OpenOrRevealNativeWindow() {
        if (this.isCloakedSessionActive || this.driver.HasActiveCloakedAddons) {
            this.isCloakedSessionActive = false;
            this.minCompletionUtc = DateTime.MinValue;
            this.sessionDeadlineUtc = DateTime.MinValue;
            this.driver.RevealCloakedWindow();
            return;
        }

        this.driver.OpenNativeWindow();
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

    private void OnAddonPostSetup(AddonEvent type, AddonArgs args) {
        if (this.isCloakedSessionActive || this.driver.IsTrackedCloakedAddon(args.Addon.Address)) {
            this.driver.CloakAddonOnSetup(args.Addon.Address);
        }
    }

    private void OnAddonPreFrame(AddonEvent type, AddonArgs args) {
        // Continue cloaking during multi-frame closing animations until PreFinalize completes
        if (this.isCloakedSessionActive || this.driver.IsTrackedCloakedAddon(args.Addon.Address)) {
            this.driver.CloakAddonOnFrame(args.Addon.Address);
        }
    }

    private void OnAddonPreFinalize(AddonEvent type, AddonArgs args) {
        bool wasCloaked = this.driver.IsTrackedCloakedAddon(args.Addon.Address);
        this.driver.FinalizeCloakedAddon(args.Addon.Address);

        if (args.AddonName == "FriendList") {
            if (!this.isCloakedSessionActive && !wasCloaked) this.lastRefreshUtc = DateTime.UtcNow;
        }

        if (this.isCloakedSessionActive && !this.driver.HasActiveCloakedAddons && args.AddonName == "Social") {
            this.isCloakedSessionActive = false;
            this.minCompletionUtc = DateTime.MinValue;
            this.sessionDeadlineUtc = DateTime.MinValue;
        }
    }

    private void OnFrameworkUpdate(IFramework fw) {
        var now = DateTime.UtcNow;

        if (this.isCloakedSessionActive) {
            bool isTransitioning = this.condition[ConditionFlag.BetweenAreas] || this.condition[ConditionFlag.BetweenAreas51];
            if (isTransitioning || now >= this.sessionDeadlineUtc) this.EndCloakedSession();
            return;
        }

        // Failsafe: if a cloaked container addon ("Social") survived the initial Close call, retry closing it
        if (this.driver.HasActiveCloakedAddons && (now - this.lastCloseAttemptUtc) >= this.CloseRetryInterval) {
            this.lastCloseAttemptUtc = now;
            this.driver.CloseNativeWindow();
        }
    }

    private void EndCloakedSession() {
        this.isCloakedSessionActive = false;
        this.minCompletionUtc = DateTime.MinValue;
        this.sessionDeadlineUtc = DateTime.MinValue;
        this.lastCloseAttemptUtc = DateTime.UtcNow;
        this.driver.CloseNativeWindow();
    }

    private void OnLogout(int type, int code) {
        if (this.isCloakedSessionActive || this.driver.HasActiveCloakedAddons) this.EndCloakedSession();
        this.lastRefreshUtc = DateTime.MinValue;
    }

    public void Dispose() {
        if (this.isCloakedSessionActive || this.driver.HasActiveCloakedAddons) this.EndCloakedSession();

        foreach (var addonName in CloakedAddonNames) {
            this.addonLifecycle.UnregisterListener(AddonEvent.PostSetup, addonName, this.OnAddonPostSetup);
            this.addonLifecycle.UnregisterListener(AddonEvent.PreUpdate, addonName, this.OnAddonPreFrame);
            this.addonLifecycle.UnregisterListener(AddonEvent.PreDraw, addonName, this.OnAddonPreFrame);
            this.addonLifecycle.UnregisterListener(AddonEvent.PreFinalize, addonName, this.OnAddonPreFinalize);
        }

        this.framework.Update -= this.OnFrameworkUpdate;
        this.clientState.Logout -= this.OnLogout;
    }
}