namespace Befriender.Core.Sources.Common.Scanners;

using Befriender.Core.Characters.Models;
using Befriender.Core.Sources.Common.Contracts;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using System;
using System.Collections.Generic;
using System.Text;

public abstract unsafe class AbstractInfoProxyScanner : IInfoProxyScanner {
    protected abstract InfoProxyId ProxyId { get; }
    protected abstract uint MaxValidEntries { get; }

    protected InfoProxyCommonList* GetProxy() {
        var uiModule = UIModule.Instance();
        if (uiModule == null) return null;

        var infoModule = uiModule->GetInfoModule();
        if (infoModule == null) return null;

        return (InfoProxyCommonList*)infoModule->GetInfoProxyById(this.ProxyId);
    }

    public IEnumerable<Character> ScanEntries() {
        var results = new List<Character>();
        var proxy = this.GetProxy();
        if (proxy == null) return results;

        var count = proxy->InfoProxyPageInterface.InfoProxyInterface.GetEntryCount();
        if (count > this.MaxValidEntries) return results;

        for (uint i = 0; i < count; i++) {
            var parsed = this.ParseEntry(proxy->GetEntry(i));
            if (parsed != null && parsed.ContentId > 0) results.Add(parsed);
        }

        return results;
    }

    public Character? ParseEntry(InfoProxyCommonList.CharacterData* entry) {
        if (entry == null) return null;

        uint homeWorld = entry->HomeWorld == ushort.MaxValue ? 0u : entry->HomeWorld;
        uint currentWorld = entry->CurrentWorld == ushort.MaxValue ? 0u : entry->CurrentWorld;

        return new Character {
            ContentId = entry->ContentId,
            Name = ReadNullTerminatedSpan(entry->Name),
            HomeWorldId = homeWorld,
            CurrentWorldId = currentWorld,
            IsOnline = entry->State != 0,
            JobId = entry->Job,
            LocationId = entry->Location,
            FcTag = ReadNullTerminatedSpan(entry->FCTag),
            OnlineStateMask = (ulong)entry->State,
            ClientLanguages = (byte)entry->Languages,
            GrandCompany = (byte)entry->GrandCompany
        };
    }

    private static string ReadNullTerminatedSpan(ReadOnlySpan<byte> span) {
        if (span.IsEmpty) return string.Empty;
        int nullIndex = span.IndexOf((byte)0);
        if (nullIndex >= 0) span = span[..nullIndex];
        return span.IsEmpty ? string.Empty : Encoding.UTF8.GetString(span);
    }

    public int GetEntryCount() {
        var proxy = this.GetProxy();
        if (proxy == null) return 0;

        var count = proxy->InfoProxyPageInterface.InfoProxyInterface.GetEntryCount();
        return count > this.MaxValidEntries ? 0 : (int)count;
    }

    public ulong GetStateHash() {
        var proxy = this.GetProxy();
        if (proxy == null) return 0;

        var count = proxy->InfoProxyPageInterface.InfoProxyInterface.GetEntryCount();
        if (count > this.MaxValidEntries) return 0;

        ulong hash = 14695981039346656037UL ^ count;

        for (uint i = 0; i < count; i++) {
            var entry = proxy->GetEntry(i);
            if (entry == null) continue;

            hash = unchecked((hash ^ entry->ContentId) * 1099511628211UL);
            hash = unchecked((hash ^ (ulong)entry->State) * 1099511628211UL);
            hash = unchecked((hash ^ entry->Location) * 1099511628211UL);
            hash = unchecked((hash ^ entry->Job) * 1099511628211UL);
            hash = unchecked((hash ^ entry->CurrentWorld) * 1099511628211UL);
            hash = unchecked((hash ^ entry->HomeWorld) * 1099511628211UL);
            hash = unchecked((hash ^ (byte)entry->Languages) * 1099511628211UL);
            hash = unchecked((hash ^ (byte)entry->GrandCompany) * 1099511628211UL);
            hash = HashNullTerminatedSpan(hash, entry->Name);
            hash = HashNullTerminatedSpan(hash, entry->FCTag);
        }

        return hash;
    }

    private static ulong HashNullTerminatedSpan(ulong hash, ReadOnlySpan<byte> span) {
        foreach (byte b in span) {
            if (b == 0) break;
            hash = unchecked((hash ^ b) * 1099511628211UL);
        }
        return unchecked((hash ^ 0xFFUL) * 1099511628211UL);
    }

    public virtual void RequestServerUpdate() {
        var proxy = this.GetProxy();
        if (proxy != null) proxy->RequestData();
    }
}