namespace Befriender.Core.Characters.Services;

using Befriender.Core.Characters.Contracts;
using Befriender.Core.Characters.Models;
using Befriender.Core.GameData.Contracts;
using Befriender.Core.Migrations.Contracts;
using Dalamud.Plugin.Services;
using System;
using System.Collections.Generic;
using System.Linq;

public class CharacterRegistry : ICharacterRegistry, IDisposable {
    public event Action<Character>? CharacterLoggedOn;
    public event Action? RegistryUpdated;

    private List<ICharacterSource> sources = new();
    private Dictionary<Guid, Action> sourceHandlers = new();
    private List<Character> masterList = new();
    private HashSet<Guid> nearbyCharacterIds = new();

    private ICharacterStorage storage;
    private IMigrationService migrationService;
    private ICharacterIdentityService identityService;
    private IClientState clientState;
    private IFramework framework;
    private IPluginLog pluginLog;
    private ILocalPlayerContext localPlayerContext;

    private string currentAccountIdentity = string.Empty;
    private readonly object lockObj = new();

    public CharacterRegistry(
        ICharacterStorage storage,
        IEnumerable<ICharacterSource> initialSources,
        IMigrationService migrationService,
        ICharacterIdentityService identityService,
        IClientState clientState,
        IFramework framework,
        IPluginLog pluginLog,
        ILocalPlayerContext localPlayerContext) {

        this.storage = storage;
        this.migrationService = migrationService;
        this.identityService = identityService;
        this.clientState = clientState;
        this.framework = framework;
        this.pluginLog = pluginLog;
        this.localPlayerContext = localPlayerContext;

        foreach (var source in initialSources) this.RegisterSource(source);

        this.clientState.Logout += this.OnLogout;
        this.framework.Update += this.OnFrameworkUpdate;
    }

    private void OnFrameworkUpdate(IFramework fw) {
        if (this.clientState.IsLoggedIn && string.IsNullOrEmpty(this.currentAccountIdentity)) {
            var accountId = this.identityService.GetCurrentCharacterId();
            if (!string.IsNullOrEmpty(accountId)) {
                this.pluginLog.Debug($"[CharacterRegistry] LocalPlayer detected: {accountId}. Initializing registry...");
                this.migrationService.RunMigrations(accountId);
                this.LoadMasterList(accountId);
            }
        }
    }

    private void OnLogout(int type, int code) {
        lock (this.lockObj) {
            bool resetUntracked = false;
            foreach (var character in this.masterList) {
                if (!character.IsActivelyTracked && character.IsOnline) {
                    character.IsOnline = false;
                    resetUntracked = true;
                }
            }

            if (resetUntracked) this.SaveMasterList();

            this.nearbyCharacterIds.Clear();
            this.masterList.Clear();
            this.currentAccountIdentity = string.Empty;
        }
        this.RegistryUpdated?.Invoke();
    }

    public void LoadMasterList(string accountIdentity) {
        ulong localContentId = this.localPlayerContext.GetLocalContentId();

        lock (this.lockObj) {
            this.currentAccountIdentity = accountIdentity;
            this.masterList = this.storage.Load("MasterCharacterList", accountIdentity).ToList();

            var localChar = this.masterList.FirstOrDefault(c =>
                (localContentId > 0 && c.ContentId == localContentId) ||
                $"{c.Name}_{c.HomeWorldId}" == accountIdentity);

            if (localChar != null) {
                localChar.IsOnline = true;
                localChar.LastSeenAt = DateTime.Now;
            }
        }
        this.RegistryUpdated?.Invoke();
    }

    public void SaveMasterList() {
        lock (this.lockObj) {
            if (!string.IsNullOrEmpty(this.currentAccountIdentity)) this.storage.Save("MasterCharacterList", this.currentAccountIdentity, this.masterList);
        }
    }

    public void RegisterSource(ICharacterSource source) {
        lock (this.lockObj) {
            if (this.sources.Any(s => s.SourceId == source.SourceId)) return;

            Action handler = () => this.ProcessSourceUpdate(source);
            this.sources.Add(source);
            this.sourceHandlers[source.SourceId] = handler;
            source.DataUpdated += handler;
        }
    }

    public void UnregisterSource(Guid sourceId) {
        lock (this.lockObj) {
            var source = this.sources.FirstOrDefault(s => s.SourceId == sourceId);
            if (source == null) return;

            if (this.sourceHandlers.Remove(sourceId, out var handler)) source.DataUpdated -= handler;
            this.sources.Remove(source);
        }
    }

    public void SetCharacterProximityState(Guid characterId, bool isNearby) {
        lock (this.lockObj) {
            if (isNearby) this.nearbyCharacterIds.Add(characterId);
            else this.nearbyCharacterIds.Remove(characterId);
        }
    }

    private void ProcessSourceUpdate(ICharacterSource source) {
        var newlyOnlineCharacters = new List<Character>();
        ulong localContentId = this.localPlayerContext.GetLocalContentId();
        var sourceState = source.GetCurrentState().ToList();

        lock (this.lockObj) {
            var previousOnlineStates = this.masterList.ToDictionary(c => c.Id, c => c.IsOnline);
            var processedIds = new HashSet<Guid>();

            // 1. Merge incoming data and persist isolated source state
            foreach (var incoming in sourceState) {
                var existing = this.masterList.FirstOrDefault(c => c.IsSameIdentity(incoming.ContentId, incoming.Name, incoming.HomeWorldId));

                if (existing == null) {
                    if (string.IsNullOrWhiteSpace(incoming.Name)) continue;

                    existing = incoming;
                    if (existing.Id == Guid.Empty) existing.Id = Guid.NewGuid();
                    if (existing.AddedAt == DateTime.MinValue) existing.AddedAt = DateTime.Now;

                    if (!existing.SourceSpecificData.ContainsKey(source.SourceId)) existing.SourceSpecificData[source.SourceId] = new Dictionary<string, string>();

                    this.masterList.Add(existing);
                }
                else {
                    existing.ReconcileIdentity(incoming.ContentId, incoming.Name, incoming.HomeWorldId);

                    if (incoming.Race > 0) existing.Race = incoming.Race;
                    if (incoming.Tribe > 0) existing.Tribe = incoming.Tribe;
                    if (incoming.Gender > 0) existing.Gender = incoming.Gender;
                    if (incoming.ClientLanguages > 0) existing.ClientLanguages = incoming.ClientLanguages;
                    if (incoming.GrandCompany > 0) existing.GrandCompany = incoming.GrandCompany;

                    if (!existing.SourceSpecificData.ContainsKey(source.SourceId)) existing.SourceSpecificData[source.SourceId] = new Dictionary<string, string>();
                }

                if (incoming.SourceSpecificData.TryGetValue(source.SourceId, out var incomingSpecific)) {
                    foreach (var kvp in incomingSpecific) existing.SourceSpecificData[source.SourceId][kvp.Key] = kvp.Value;
                }

                existing.SourceSpecificData[source.SourceId]["IsOnline"] = incoming.IsOnline.ToString();
                existing.SourceSpecificData[source.SourceId]["OnlineStateMask"] = incoming.OnlineStateMask.ToString();

                bool isPhysicallyNearby = this.nearbyCharacterIds.Contains(existing.Id);

                if (incoming.IsOnline) {
                    existing.LastSeenAt = DateTime.Now;

                    if (incoming.CurrentWorldId > 0) {
                        if (existing.CurrentWorldId != incoming.CurrentWorldId && incoming.LocationId == 0 && !isPhysicallyNearby) existing.LocationId = 0;
                        existing.CurrentWorldId = incoming.CurrentWorldId;
                    }

                    if (incoming.LocationId > 0) existing.LocationId = incoming.LocationId;
                    else if (source.Priority >= 10 && !isPhysicallyNearby) existing.LocationId = 0;

                    if (incoming.JobId > 0) existing.JobId = incoming.JobId;
                    if (incoming.Level > 0) existing.Level = incoming.Level;
                }

                if (!string.IsNullOrEmpty(incoming.FcTag)) existing.FcTag = incoming.FcTag;

                existing.ActiveSourceIds.Add(source.SourceId);
                processedIds.Add(existing.Id);
            }

            // 2. Remove isolated state for characters no longer present in this source
            foreach (var character in this.masterList) {
                if (character.ActiveSourceIds.Contains(source.SourceId) && !processedIds.Contains(character.Id)) {
                    character.ActiveSourceIds.Remove(source.SourceId);
                    character.SourceSpecificData.Remove(source.SourceId);
                    if (!character.IsActivelyTracked && !this.nearbyCharacterIds.Contains(character.Id)) character.IsOnline = false;
                }
            }

            // 3. Re-evaluate absolute online state across all active sources and live proximity
            foreach (var character in this.masterList) {
                if (!character.IsActivelyTracked) continue;

                bool isAnySourceOnline = this.nearbyCharacterIds.Contains(character.Id);
                ulong activeMask = character.OnlineStateMask;
                int highestOnlinePriority = int.MinValue;

                foreach (var sourceId in character.ActiveSourceIds) {
                    if (character.SourceSpecificData.TryGetValue(sourceId, out var data)) {
                        if (data.TryGetValue("IsOnline", out var isOnlineStr) && bool.TryParse(isOnlineStr, out var isOnline) && isOnline) {
                            isAnySourceOnline = true;
                            int sourcePriority = this.sources.FirstOrDefault(s => s.SourceId == sourceId)?.Priority ?? 0;

                            if (sourcePriority >= highestOnlinePriority) {
                                highestOnlinePriority = sourcePriority;
                                if (data.TryGetValue("OnlineStateMask", out var maskStr) && ulong.TryParse(maskStr, out var mask)) activeMask = mask;
                            }
                        }
                    }
                }

                character.IsOnline = isAnySourceOnline;
                if (isAnySourceOnline) character.OnlineStateMask = activeMask;
            }

            if (!string.IsNullOrEmpty(this.currentAccountIdentity)) {
                var localChar = this.masterList.FirstOrDefault(c =>
                    (localContentId > 0 && c.ContentId == localContentId) ||
                    $"{c.Name}_{c.HomeWorldId}" == this.currentAccountIdentity);

                if (localChar != null && !localChar.IsOnline) {
                    localChar.IsOnline = true;
                    localChar.LastSeenAt = DateTime.Now;
                }
            }

            this.SaveMasterList();

            // 4. Diff states for login notifications
            foreach (var character in this.masterList) {
                bool wasOnline = previousOnlineStates.TryGetValue(character.Id, out var online) && online;
                if (!wasOnline && character.IsOnline) newlyOnlineCharacters.Add(character);
            }
        }

        foreach (var character in newlyOnlineCharacters) this.CharacterLoggedOn?.Invoke(character);

        this.RegistryUpdated?.Invoke();
    }

    public IReadOnlyList<Character> GetAllCharacters() {
        lock (this.lockObj) return this.masterList.ToList();
    }

    public IReadOnlyList<Character> GetCharactersBySource(Guid sourceId) {
        lock (this.lockObj) return this.masterList.Where(c => c.ActiveSourceIds.Contains(sourceId)).ToList();
    }

    public Character? GetCharacterById(Guid id) {
        lock (this.lockObj) return this.masterList.FirstOrDefault(c => c.Id == id);
    }

    public void RemoveCharacter(Guid id) {
        ulong currentLocalId = this.localPlayerContext.GetLocalContentId();
        ulong legacyLocalHash = this.localPlayerContext.GetLegacyLocalHash();
        bool stateChanged = false;

        lock (this.lockObj) {
            var character = this.masterList.FirstOrDefault(c => c.Id == id);
            if (character == null) return;

            if (currentLocalId > 0 && character.AssociatedLocalPlayerIds.Remove(currentLocalId)) stateChanged = true;
            if (legacyLocalHash > 0 && character.AssociatedLocalPlayerIds.Remove(legacyLocalHash)) stateChanged = true;

            if (character.AssociatedLocalPlayerIds.Count == 0 && !character.IsActivelyTracked) {
                this.nearbyCharacterIds.Remove(character.Id);
                this.masterList.Remove(character);
                stateChanged = true;
            }

            if (stateChanged) this.SaveMasterList();
        }

        if (stateChanged) this.RegistryUpdated?.Invoke();
    }

    public void RequestRefresh(bool isUserInitiated = false) {
        List<ICharacterSource> snapshot;
        lock (this.lockObj) {
            snapshot = this.sources.ToList();
        }

        foreach (var source in snapshot) source.RequestRefresh(isUserInitiated);
    }

    public void RequestRefresh(IEnumerable<Guid> sourceIds, bool isUserInitiated = false) {
        var targetIdSet = sourceIds.ToHashSet();
        List<ICharacterSource> targetSources;
        lock (this.lockObj) {
            targetSources = this.sources.Where(s => targetIdSet.Contains(s.SourceId)).ToList();
        }

        foreach (var source in targetSources) source.RequestRefresh(isUserInitiated);
    }

    public void NotifyDataChanged() {
        this.RegistryUpdated?.Invoke();
    }

    public bool TryAddManualCharacter(ulong contentId, string name, uint homeWorldId, uint locationId) {
        if (string.IsNullOrWhiteSpace(name)) return false;

        ulong currentLocalPlayerId = this.localPlayerContext.GetLocalContentId();
        if (currentLocalPlayerId == 0) return false;

        string sanitizedName = name.Trim();

        lock (this.lockObj) {
            var existing = this.masterList.FirstOrDefault(c => c.IsSameIdentity(contentId, sanitizedName, homeWorldId));

            if (existing != null) {
                existing.AssociatedLocalPlayerIds.Add(currentLocalPlayerId);
                existing.ReconcileIdentity(contentId, sanitizedName, homeWorldId);

                if (locationId > 0 && existing.AddedLocationId == 0) existing.AddedLocationId = locationId;

                this.SaveMasterList();
            }
            else {
                var newCharacter = new Character {
                    Id = Guid.NewGuid(),
                    ContentId = contentId,
                    Name = sanitizedName,
                    HomeWorldId = homeWorldId,
                    AddedAt = DateTime.Now,
                    AddedLocationId = locationId,
                    LastSeenAt = DateTime.Now,
                    IsOnline = true
                };

                newCharacter.AssociatedLocalPlayerIds.Add(currentLocalPlayerId);

                this.masterList.Add(newCharacter);
                this.SaveMasterList();
            }
        }

        this.NotifyDataChanged();
        return true;
    }

    public void Dispose() {
        this.clientState.Logout -= this.OnLogout;
        this.framework.Update -= this.OnFrameworkUpdate;

        lock (this.lockObj) {
            foreach (var source in this.sources) {
                if (this.sourceHandlers.TryGetValue(source.SourceId, out var handler)) source.DataUpdated -= handler;
            }
            this.sourceHandlers.Clear();
            this.sources.Clear();
            this.nearbyCharacterIds.Clear();
        }
    }
}