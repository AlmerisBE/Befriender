namespace Befriender.Core.Sources.Common;

using Befriender.Core.Characters.Contracts;
using Befriender.Core.Characters.Models;
using Befriender.Core.Sources.Common.Contracts;
using Dalamud.Plugin.Services;
using System;
using System.Collections.Generic;
using System.Linq;

public abstract class AbstractPolledCharacterSource : ICharacterSource, IDisposable {
    private IInfoProxyScanner baseScanner;
    private IFramework framework;
    private IClientState clientState;

    private ulong lastStateHash = 0;
    private ulong pendingHash = 0;
    private DateTime dataStabilizedTime = DateTime.MaxValue;
    private DateTime timeoutTime = DateTime.MaxValue;

    protected List<Character> currentState = new();
    protected bool isManualRefreshPending = false;

    public abstract Guid SourceId { get; }
    public abstract string Name { get; }
    public abstract int Priority { get; }

    protected virtual TimeSpan RefreshTimeout => TimeSpan.FromSeconds(5);

    public virtual bool IsSyncing => this.isManualRefreshPending || (this.dataStabilizedTime != DateTime.MaxValue && this.CanCommitStabilizedState());

    public event Action? DataUpdated;

    protected AbstractPolledCharacterSource(IInfoProxyScanner baseScanner, IFramework framework, IClientState clientState) {
        this.baseScanner = baseScanner;
        this.framework = framework;
        this.clientState = clientState;

        this.framework.Update += this.OnFrameworkUpdate;
        this.clientState.Logout += this.OnLogout;
    }

    protected virtual void OnLogout(int type, int code) {
        this.currentState.Clear();
        this.lastStateHash = 0;
        this.pendingHash = 0;
        this.dataStabilizedTime = DateTime.MaxValue;
        this.timeoutTime = DateTime.MaxValue;
        this.isManualRefreshPending = false;
    }

    public IEnumerable<Character> GetCurrentState() {
        return this.currentState.ToList();
    }

    public void RequestRefresh(bool isUserInitiated) {
        this.isManualRefreshPending = true;
        this.timeoutTime = DateTime.Now.Add(this.RefreshTimeout);
        this.DispatchRefreshRequest(isUserInitiated);
        this.RaiseDataUpdated();
    }

    protected void CancelPendingRefreshFlag() {
        this.isManualRefreshPending = false;
        this.timeoutTime = DateTime.MaxValue;
    }

    protected void ScheduleImmediatePassiveScan() {
        this.isManualRefreshPending = true;
        this.timeoutTime = DateTime.Now;
    }

    protected abstract void DispatchRefreshRequest(bool isUserInitiated);

    protected virtual void OnTick() { }

    protected virtual bool CanCommitStabilizedState() => true;

    protected virtual void OnStateRefreshed() { }

    protected void RaiseDataUpdated() {
        this.DataUpdated?.Invoke();
    }

    private void OnFrameworkUpdate(IFramework fw) {
        this.OnTick();

        var now = DateTime.Now;
        ulong currentHash = this.baseScanner.GetStateHash();

        if (currentHash != this.lastStateHash) {
            if (currentHash != this.pendingHash) {
                this.pendingHash = currentHash;
                this.dataStabilizedTime = now.AddSeconds(1);
            }
        }
        else if (this.pendingHash != this.lastStateHash) {
            this.pendingHash = this.lastStateHash;
            this.dataStabilizedTime = this.isManualRefreshPending ? now.AddSeconds(1) : DateTime.MaxValue;
        }

        if (this.dataStabilizedTime != DateTime.MaxValue && now >= this.dataStabilizedTime) {
            if (!this.CanCommitStabilizedState()) return;

            this.lastStateHash = this.pendingHash;
            this.dataStabilizedTime = DateTime.MaxValue;
            this.timeoutTime = DateTime.MaxValue;
            this.RefreshState();
        }
        else if (this.isManualRefreshPending && now >= this.timeoutTime) {
            if (!this.CanCommitStabilizedState()) return;

            this.lastStateHash = currentHash;
            this.pendingHash = currentHash;
            this.dataStabilizedTime = DateTime.MaxValue;
            this.timeoutTime = DateTime.MaxValue;
            this.RefreshState();
        }
    }

    protected virtual bool ShouldAbortEmptyScan(int expectedEntryCount) {
        return expectedEntryCount > 0;
    }

    private void RefreshState() {
        this.isManualRefreshPending = false;
        int expectedCount = this.baseScanner.GetEntryCount();
        var scannedCharacters = this.baseScanner.ScanEntries().ToList();

        if (scannedCharacters.Count == 0 && this.currentState.Count > 0 && this.ShouldAbortEmptyScan(expectedCount)) {
            this.OnStateRefreshed();
            this.RaiseDataUpdated();
            return;
        }

        var newState = new Dictionary<ulong, Character>();

        // Retain previous entries if the proxy returned a partial page (e.g. 100-entry page boundary truncation)
        bool isPartialPageLoad = scannedCharacters.Count < expectedCount ||
                                 (expectedCount == 100 && this.currentState.Count > 105 && scannedCharacters.Count <= 100);

        if (isPartialPageLoad) {
            foreach (var existing in this.currentState) {
                if (existing.ContentId > 0) newState[existing.ContentId] = existing;
            }
        }

        foreach (var scanned in scannedCharacters) {
            if (scanned.ContentId > 0) newState[scanned.ContentId] = scanned;
        }

        this.currentState = newState.Values.ToList();
        this.OnStateRefreshed();
        this.RaiseDataUpdated();
    }

    public virtual void Dispose() {
        this.framework.Update -= this.OnFrameworkUpdate;
        this.clientState.Logout -= this.OnLogout;
    }
}