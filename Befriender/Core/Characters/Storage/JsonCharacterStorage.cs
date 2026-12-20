namespace Befriender.Core.Characters.Storage;

using Befriender.Core.Characters.Contracts;
using Befriender.Core.Characters.Models;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

public class JsonCharacterStorage : ICharacterStorage {
    private IDalamudPluginInterface pluginInterface;
    private IPluginLog pluginLog;
    private JsonSerializerOptions jsonOptions;
    private readonly object ioLock = new();

    public JsonCharacterStorage(IDalamudPluginInterface pluginInterface, IPluginLog pluginLog) {
        this.pluginInterface = pluginInterface;
        this.pluginLog = pluginLog;
        this.jsonOptions = new JsonSerializerOptions {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            IncludeFields = true
        };
    }

    private string GetFilePath(string storeName, string accountIdentity) {
        return Path.Combine(this.pluginInterface.ConfigDirectory.FullName, $"{storeName}_{accountIdentity}.json");
    }

    public IEnumerable<Character> Load(string storeName, string accountIdentity) {
        if (string.IsNullOrEmpty(storeName) || string.IsNullOrEmpty(accountIdentity)) {
            return new List<Character>();
        }

        lock (this.ioLock) {
            string filePath = this.GetFilePath(storeName, accountIdentity);
            if (!File.Exists(filePath) && !File.Exists($"{filePath}.bak")) {
                return new List<Character>();
            }

            if (AtomicFileHelper.TryReadJsonWithBackup<List<Character>>(filePath, this.jsonOptions, out var characters, out var primaryError, out bool recoveredFromBackup)) {
                if (recoveredFromBackup) {
                    string? quarantinedPath = AtomicFileHelper.QuarantineCorruptedFile(filePath);
                    string quarantineInfo = quarantinedPath != null ? $" Corrupted file moved to '{quarantinedPath}'." : string.Empty;
                    if (primaryError != null) {
                        this.pluginLog.Warning(primaryError, $"Primary character storage corrupted for {storeName}_{accountIdentity}; recovered from backup.{quarantineInfo}");
                    }
                    else {
                        this.pluginLog.Warning($"Primary character storage missing or null for {storeName}_{accountIdentity}; recovered from backup.{quarantineInfo}");
                    }
                }
                return characters ?? new List<Character>();
            }

            if (primaryError != null) {
                this.pluginLog.Error(primaryError, $"Failed to load character storage for {storeName}_{accountIdentity}; unreadable primary file was quarantined to preserve backup.");
            }

            return new List<Character>();
        }
    }

    public void Save(string storeName, string accountIdentity, IEnumerable<Character> characters) {
        if (string.IsNullOrEmpty(storeName) || string.IsNullOrEmpty(accountIdentity)) {
            return;
        }

        lock (this.ioLock) {
            string filePath = this.GetFilePath(storeName, accountIdentity);

            try {
                string json = JsonSerializer.Serialize(characters, this.jsonOptions);
                AtomicFileHelper.WriteAllTextAtomic(filePath, json);
            }
            catch (Exception ex) {
                this.pluginLog.Error(ex, $"Failed to save character storage for {storeName}_{accountIdentity}");
            }
        }
    }
}
