namespace Befriender.Core.Characters.Models;

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Serialization;

public class Character {
    // --- Intrinsic & Immutable Data (Master List identity) ---
    public Guid Id { get; set; } = Guid.NewGuid();
    public ulong ContentId { get; set; }
    public string Name { get; set; } = string.Empty;
    public uint HomeWorldId { get; set; }
    public byte Race { get; set; }
    public byte Tribe { get; set; }
    public byte Gender { get; set; }

    // --- Volatile MMO Data ---
    public uint CurrentWorldId { get; set; }
    public byte JobId { get; set; }
    public byte Level { get; set; }
    public uint LocationId { get; set; }
    public bool IsOnline { get; set; }
    public string FcTag { get; set; } = string.Empty;
    public ulong OnlineStateMask { get; set; }
    public byte OnlineStatusId { get; set; }
    public byte ClientLanguages { get; set; }
    public ushort TitleId { get; set; }
    public byte GrandCompany { get; set; }
    public DateTime LastSeenAt { get; set; }

    [JsonIgnore]
    public Vector3 LastKnownPosition { get; set; }

    // --- Plugin Metadata (User defined) ---
    public HashSet<ulong> AssociatedLocalPlayerIds { get; set; } = new();
    public DateTime AddedAt { get; set; }
    public uint AddedLocationId { get; set; }
    public Guid? CustomGroupId { get; set; }
    public List<Guid> Tags { get; set; } = new();
    public List<string> PreviousNames { get; set; } = new();
    public List<uint> PreviousHomeWorldIds { get; set; } = new();
    public string Notes { get; set; } = string.Empty;
    public bool IsFantasiaDetected { get; set; }
    public bool IsMarkedForRemoval { get; set; }
    public bool IsTrackedForNotifications { get; set; }

    // --- Tracking & Architecture ---
    public HashSet<Guid> ActiveSourceIds { get; set; } = new();
    public Dictionary<Guid, Dictionary<string, string>> SourceSpecificData { get; set; } = new();
    public bool IsActivelyTracked => this.ActiveSourceIds.Count > 0;

    public bool IsSameIdentity(ulong otherContentId, string otherName, uint otherHomeWorldId) {
        if (this.ContentId > 0 && otherContentId > 0) return this.ContentId == otherContentId;
        if (this.HomeWorldId > 0 && otherHomeWorldId > 0 && this.HomeWorldId == otherHomeWorldId && !string.IsNullOrWhiteSpace(otherName) && string.Equals(this.Name, otherName, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public bool ReconcileIdentity(ulong incomingContentId, string incomingName, uint incomingHomeWorldId) {
        bool changed = false;

        if (incomingContentId > 0 && this.ContentId != incomingContentId) {
            this.ContentId = incomingContentId;
            changed = true;
        }

        if (!string.IsNullOrWhiteSpace(incomingName) && !string.Equals(this.Name, incomingName, StringComparison.Ordinal)) {
            if (!string.IsNullOrEmpty(this.Name) && !this.PreviousNames.Contains(this.Name)) this.PreviousNames.Add(this.Name);
            this.Name = incomingName;
            changed = true;
        }

        if (incomingHomeWorldId > 0 && incomingHomeWorldId < ushort.MaxValue && this.HomeWorldId != incomingHomeWorldId) {
            if (this.HomeWorldId > 0 && !this.PreviousHomeWorldIds.Contains(this.HomeWorldId)) this.PreviousHomeWorldIds.Add(this.HomeWorldId);
            this.HomeWorldId = incomingHomeWorldId;
            changed = true;
        }

        return changed;
    }
}