namespace Befriender.Core.Characters.Storage;

using Befriender.Core.Characters.Contracts;
using Befriender.Core.Characters.Models;
using Dalamud.Plugin;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

public class JsonCharacterGroupStorage : ICharacterGroupStorage {
    private IDalamudPluginInterface pluginInterface;
    private JsonSerializerOptions jsonOptions;

    public JsonCharacterGroupStorage(IDalamudPluginInterface pluginInterface) {
        this.pluginInterface = pluginInterface;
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

        var filePath = this.GetFilePath(characterId);
        if (!File.Exists(filePath) && !File.Exists($"{filePath}.bak")) {
            return new List<CharacterGroup>();
        }

        if (AtomicFileHelper.TryReadJsonWithBackup<List<CharacterGroup>>(filePath, this.jsonOptions, out var groups, out _)) {
            return groups ?? new List<CharacterGroup>();
        }

        return new List<CharacterGroup>();
    }

    public void Save(string characterId, IEnumerable<CharacterGroup> groups) {
        if (string.IsNullOrEmpty(characterId)) {
            return;
        }

        var filePath = this.GetFilePath(characterId);
        var json = JsonSerializer.Serialize(groups, this.jsonOptions);
        AtomicFileHelper.WriteAllTextAtomic(filePath, json);
    }
}
