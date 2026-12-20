namespace Befriender.Core.Characters.Storage;

using Befriender.Core.Characters.Contracts;
using Befriender.Core.Characters.Models;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

public class JsonCharacterGroupStorage : ICharacterGroupStorage {
    private IDalamudPluginInterface pluginInterface;
    private IPluginLog? pluginLog;
    private JsonSerializerOptions jsonOptions;
    private readonly object ioLock = new();

    public JsonCharacterGroupStorage(IDalamudPluginInterface pluginInterface, IPluginLog? pluginLog = null) {
        this.pluginInterface = pluginInterface;
        this.pluginLog = pluginLog;
        this.jsonOptions = new JsonSerializerOptions {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            IncludeFields = true
        };
    }

    private string GetFilePath(string characterId) {
        return Path.Combine(this.pluginInterface.ConfigDirectory.FullName, $"groups_{characterId}.json");
    }

    public IReadOnlyList<CharacterGroup> Load(string characterId) {
        if (string.IsNullOrEmpty(characterId)) {
            return new List<CharacterGroup>();
        }

        lock (this.ioLock) {
            var filePath = this.GetFilePath(characterId);
            if (!File.Exists(filePath) && !File.Exists($"{filePath}.bak")) {
                return new List<CharacterGroup>();
            }

            if (AtomicFileHelper.TryReadJsonWithBackup<List<CharacterGroup>>(filePath, this.jsonOptions, out var groups, out var primaryError, out bool recoveredFromBackup)) {
                if (recoveredFromBackup) {
                    string? quarantinedPath = AtomicFileHelper.QuarantineCorruptedFile(filePath);
                    string quarantineInfo = quarantinedPath != null ? $" Corrupted file moved to '{quarantinedPath}'." : string.Empty;
                    if (primaryError != null) {
                        this.pluginLog?.Warning(primaryError, $"Primary character groups storage corrupted for character {characterId}; recovered from backup.{quarantineInfo}");
                    }
                    else {
                        this.pluginLog?.Warning($"Primary character groups storage missing or null for character {characterId}; recovered from backup.{quarantineInfo}");
                    }
                }
                return groups ?? new List<CharacterGroup>();
            }

            if (primaryError != null) {
                this.pluginLog?.Error(primaryError, $"Failed to load character groups storage for character {characterId}; unreadable primary file was quarantined to preserve backup.");
            }

            return new List<CharacterGroup>();
        }
    }

    public void Save(string characterId, IEnumerable<CharacterGroup> groups) {
        if (string.IsNullOrEmpty(characterId)) {
            return;
        }

        lock (this.ioLock) {
            var filePath = this.GetFilePath(characterId);

            try {
                var json = JsonSerializer.Serialize(groups, this.jsonOptions);
                AtomicFileHelper.WriteAllTextAtomic(filePath, json);
            }
            catch (Exception ex) {
                this.pluginLog?.Error(ex, $"Failed to save character groups storage for character {characterId}");
            }
        }
    }
}
