namespace Befriender.Core.Proximity.Services;

using Befriender.Core.Characters.Contracts;
using Befriender.Core.Characters.Models;
using Befriender.Core.Configuration.Contracts;
using Befriender.Core.GameData.Contracts;
using Befriender.Core.Localization.Contracts;
using Befriender.Core.Proximity.Contracts;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Plugin.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

public class ProximityService : IProximityService, IDisposable {
    public event Action<IEnumerable<Character>>? CharactersDeparted;

    private ICharacterRegistry registry;
    private IObjectTable objectTable;
    private IClientState clientState;
    private IConfigurationService configService;
    private INotificationManager notificationManager;
    private ILocalizationService loc;
    private IFramework framework;
    private IGameDataService gameDataService;

    private HashSet<Guid> currentlyNearbyIds = new();
    private DateTime lastScanTime = DateTime.MinValue;

    public ProximityService(
        ICharacterRegistry registry,
        IObjectTable objectTable,
        IClientState clientState,
        IConfigurationService configService,
        INotificationManager notificationManager,
        ILocalizationService loc,
        IFramework framework,
        IGameDataService gameDataService) {

        this.registry = registry;
        this.objectTable = objectTable;
        this.clientState = clientState;
        this.configService = configService;
        this.notificationManager = notificationManager;
        this.loc = loc;
        this.framework = framework;
        this.gameDataService = gameDataService;

        this.framework.Update += this.OnFrameworkUpdate;
        this.clientState.Logout += this.OnLogout;
    }

    private void OnLogout(int type, int code) {
        foreach (var id in this.currentlyNearbyIds) this.registry.SetCharacterProximityState(id, false);
        this.currentlyNearbyIds = new HashSet<Guid>();
        this.lastScanTime = DateTime.MinValue;
    }

    private void ClearTrackedProximity(DateTime now) {
        if (this.currentlyNearbyIds.Count == 0) return;

        bool stateChanged = false;
        foreach (var id in this.currentlyNearbyIds) {
            this.registry.SetCharacterProximityState(id, false);
            var character = this.registry.GetCharacterById(id);
            if (character != null && !character.IsActivelyTracked && character.IsOnline) {
                character.IsOnline = false;
                character.LastSeenAt = now;
                stateChanged = true;
            }
        }

        this.currentlyNearbyIds = new HashSet<Guid>();

        if (stateChanged) {
            this.registry.SaveMasterList();
            this.registry.NotifyDataChanged();
        }
    }

    private void OnFrameworkUpdate(IFramework fw) {
        var nowUtc = DateTime.UtcNow;
        if ((nowUtc - this.lastScanTime).TotalSeconds < 2.0) return;

        this.lastScanTime = nowUtc;
        var now = DateTime.Now;

        var config = this.configService.GetConfig();
        if (!config.EnableProximityDetection) {
            this.ClearTrackedProximity(now);
            return;
        }

        var localPlayer = this.objectTable.LocalPlayer;
        if (localPlayer == null) return;

        var allCharacters = this.registry.GetAllCharacters();
        var contentIdLookup = new Dictionary<ulong, Character>();
        var nameWorldLookup = new Dictionary<(string, uint), Character>();

        foreach (var c in allCharacters) {
            if (c.ContentId > 0) contentIdLookup[c.ContentId] = c;
            if (!string.IsNullOrEmpty(c.Name) && c.HomeWorldId > 0) nameWorldLookup[(c.Name, c.HomeWorldId)] = c;
        }

        uint currentTerritory = this.clientState.TerritoryType;
        uint localCurrentWorld = localPlayer.CurrentWorld.RowId;
        bool isStandardTerritory = this.gameDataService.IsStandardTerritory(currentTerritory);

        uint effectiveLocationId = currentTerritory;
        bool hasServerLocation = isStandardTerritory;

        if (!isStandardTerritory) {
            ulong localContentId = 0;
            unsafe {
                if (localPlayer.Address >= 0x10000) {
                    var csLocal = (FFXIVClientStructs.FFXIV.Client.Game.Character.Character*)localPlayer.Address;
                    localContentId = csLocal->ContentId;
                }
            }

            var localPlayerChar = allCharacters.FirstOrDefault(c =>
                c.IsSameIdentity(localContentId, localPlayer.Name.TextValue, localPlayer.HomeWorld.RowId));

            if (localPlayerChar != null && localPlayerChar.LocationId > 0 && localPlayerChar.LocationId != currentTerritory) {
                effectiveLocationId = localPlayerChar.LocationId;
                hasServerLocation = true;
            }
        }

        var newNearbyIds = new HashSet<Guid>();
        bool stateChanged = false;

        for (int i = 0; i < this.objectTable.Length; i++) {
            var obj = this.objectTable[i];
            if (obj is not IPlayerCharacter pc || pc.Address == localPlayer.Address || pc.HomeWorld.RowId == 0) continue;

            try {
                ulong nativeContentId = 0;
                unsafe {
                    // Guard against synthetic low-value addresses used by mocked unit test objects
                    if (pc.Address >= 0x10000) {
                        var csChar = (FFXIVClientStructs.FFXIV.Client.Game.Character.Character*)pc.Address;
                        nativeContentId = csChar->ContentId;
                    }
                }

                Character? friend = null;
                if (nativeContentId > 0) contentIdLookup.TryGetValue(nativeContentId, out friend);
                if (friend == null) nameWorldLookup.TryGetValue((pc.Name.TextValue, pc.HomeWorld.RowId), out friend);
                if (friend == null) continue;

                bool wasAlreadyNearby = this.currentlyNearbyIds.Contains(friend.Id);
                newNearbyIds.Add(friend.Id);
                if (!wasAlreadyNearby) this.registry.SetCharacterProximityState(friend.Id, true);

                bool changed = friend.ReconcileIdentity(nativeContentId, pc.Name.TextValue, pc.HomeWorld.RowId);

                if (friend.Level != pc.Level) {
                    friend.Level = pc.Level;
                    changed = true;
                }

                if (friend.JobId != pc.ClassJob.RowId) {
                    friend.JobId = (byte)pc.ClassJob.RowId;
                    changed = true;
                }

                if (pc.CompanyTag != null) {
                    var tag = pc.CompanyTag.TextValue;
                    if (friend.FcTag != tag) {
                        friend.FcTag = tag;
                        changed = true;
                    }
                }

                if (friend.CurrentWorldId != localCurrentWorld) {
                    friend.CurrentWorldId = localCurrentWorld;
                    changed = true;
                }

                unsafe {
                    if (pc.Address >= 0x10000) {
                        var csChar = (FFXIVClientStructs.FFXIV.Client.Game.Character.Character*)pc.Address;

                        if (friend.TitleId != csChar->TitleId) {
                            friend.TitleId = csChar->TitleId;
                            changed = true;
                        }

                        if (friend.OnlineStatusId != csChar->CharacterData.OnlineStatus) {
                            friend.OnlineStatusId = csChar->CharacterData.OnlineStatus;
                            changed = true;
                        }

                        byte race = csChar->DrawData.CustomizeData.Race;
                        byte tribe = csChar->DrawData.CustomizeData.Tribe;
                        byte gender = csChar->DrawData.CustomizeData.Sex;

                        if (friend.Race != 0 && (friend.Race != race || friend.Gender != gender)) {
                            friend.IsFantasiaDetected = true;
                            changed = true;
                        }

                        if (friend.Race != race) {
                            friend.Race = race;
                            changed = true;
                        }

                        if (friend.Tribe != tribe) {
                            friend.Tribe = tribe;
                            changed = true;
                        }

                        if (friend.Gender != gender) {
                            friend.Gender = gender;
                            changed = true;
                        }
                    }
                }

                if (friend.LastKnownPosition != pc.Position) friend.LastKnownPosition = pc.Position;

                bool canUpdateLocation = hasServerLocation || !friend.IsActivelyTracked || friend.LocationId == 0;
                if (canUpdateLocation && friend.LocationId != effectiveLocationId) {
                    friend.LocationId = effectiveLocationId;
                    changed = true;
                }

                if (!friend.IsOnline) {
                    friend.IsOnline = true;
                    changed = true;
                }

                if ((now - friend.LastSeenAt).TotalMinutes > 5) {
                    friend.LastSeenAt = now;
                    changed = true;
                }

                if (changed) stateChanged = true;

                if (!wasAlreadyNearby) {
                    bool shouldNotify = (friend.IsActivelyTracked && config.NotifyOnNearbyFriends) ||
                                        (!friend.IsActivelyTracked && config.NotifyOnNearbyArchived);

                    if (shouldNotify) {
                        this.notificationManager.AddNotification(new Notification {
                            Title = "Befriender",
                            Content = this.loc.Translate("Notification_FriendNearby", friend.Name),
                            Type = NotificationType.Info
                        });
                    }
                }
            }
            catch (Exception) {
                // Ignore transient exceptions on partially initialized game entities
            }
        }

        var departedIds = this.currentlyNearbyIds.Except(newNearbyIds).ToList();
        if (departedIds.Count > 0) {
            var departedCharacters = new List<Character>();

            foreach (var id in departedIds) {
                this.registry.SetCharacterProximityState(id, false);
                var departed = this.registry.GetCharacterById(id);
                if (departed == null) continue;

                // Untracked contacts rely solely on proximity for online presence
                if (!departed.IsActivelyTracked && departed.IsOnline) {
                    departed.IsOnline = false;
                    departed.LastSeenAt = now;
                    stateChanged = true;
                }

                departedCharacters.Add(departed);
            }

            if (departedCharacters.Count > 0) this.CharactersDeparted?.Invoke(departedCharacters);
        }

        this.currentlyNearbyIds = newNearbyIds;

        if (stateChanged) {
            this.registry.SaveMasterList();
            this.registry.NotifyDataChanged();
        }
    }

    public bool IsCharacterNearby(Guid characterId) => this.currentlyNearbyIds.Contains(characterId);

    public IReadOnlyCollection<Guid> GetNearbyCharacterIds() => this.currentlyNearbyIds;

    public (float Distance, string CardinalDirectionKey)? GetSpatialRelation(Vector3 targetPosition) {
        var localPlayer = this.objectTable.LocalPlayer;
        if (localPlayer == null) return null;

        var localPos = localPlayer.Position;
        float distance = Vector3.Distance(localPos, targetPosition);

        float dx = targetPosition.X - localPos.X;
        float dz = targetPosition.Z - localPos.Z;

        // FFXIV coordinate space: -Z points North, +X points East
        float headingRadians = (float)Math.Atan2(dx, -dz);
        float headingDegrees = headingRadians * 180f / (float)Math.PI;

        if (headingDegrees < 0) headingDegrees += 360f;

        string directionKey = "Dir_N";
        if (headingDegrees >= 22.5f && headingDegrees < 67.5f) directionKey = "Dir_NE";
        else if (headingDegrees >= 67.5f && headingDegrees < 112.5f) directionKey = "Dir_E";
        else if (headingDegrees >= 112.5f && headingDegrees < 157.5f) directionKey = "Dir_SE";
        else if (headingDegrees >= 157.5f && headingDegrees < 202.5f) directionKey = "Dir_S";
        else if (headingDegrees >= 202.5f && headingDegrees < 247.5f) directionKey = "Dir_SW";
        else if (headingDegrees >= 247.5f && headingDegrees < 292.5f) directionKey = "Dir_W";
        else if (headingDegrees >= 292.5f && headingDegrees < 337.5f) directionKey = "Dir_NW";

        return (distance, directionKey);
    }

    public void Dispose() {
        this.framework.Update -= this.OnFrameworkUpdate;
        this.clientState.Logout -= this.OnLogout;
    }
}