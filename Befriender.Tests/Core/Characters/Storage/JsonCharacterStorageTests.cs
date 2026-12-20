namespace Befriender.Tests.Core.Characters.Storage;

using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using global::Befriender.Core.Characters.Models;
using global::Befriender.Core.Characters.Storage;
using NSubstitute;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

public class JsonCharacterStorageTests : IDisposable {
    private IDalamudPluginInterface mockPluginInterface;
    private IPluginLog mockPluginLog;
    private string tempDirectory;

    public JsonCharacterStorageTests() {
        this.mockPluginInterface = Substitute.For<IDalamudPluginInterface>();
        this.mockPluginLog = Substitute.For<IPluginLog>();

        this.tempDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(this.tempDirectory);

        this.mockPluginInterface.ConfigDirectory.Returns(new DirectoryInfo(this.tempDirectory));
    }

    [Fact]
    public void SaveAndLoad_PersistsCharacterDataCorrectly() {
        var storage = new JsonCharacterStorage(this.mockPluginInterface, this.mockPluginLog);
        var sourceId = Guid.NewGuid();

        var character = new Character {
            Id = Guid.NewGuid(),
            Name = "John Doe",
            ContentId = 123456789,
            HomeWorldId = 33,
            IsOnline = true,
            SourceSpecificData = new Dictionary<Guid, Dictionary<string, string>> {
                { sourceId, new Dictionary<string, string> { { "TestKey", "TestValue" } } }
            }
        };

        var charactersToSave = new List<Character> { character };
        string accountIdentity = "TestUser_33";

        // Act
        storage.Save("MasterCharacterList", accountIdentity, charactersToSave);
        var loadedCharacters = storage.Load("MasterCharacterList", accountIdentity).ToList();

        // Assert
        Assert.Single(loadedCharacters);
        var loaded = loadedCharacters[0];

        Assert.Equal(character.Id, loaded.Id);
        Assert.Equal(character.Name, loaded.Name);
        Assert.True(loaded.SourceSpecificData.ContainsKey(sourceId));
        Assert.Equal("TestValue", loaded.SourceSpecificData[sourceId]["TestKey"]);
        Assert.False(File.Exists(Path.Combine(this.tempDirectory, $"MasterCharacterList_{accountIdentity}.json.tmp")));
    }

    [Fact]
    public void Load_RecoversFromBackup_WhenPrimaryFileIsCorrupted() {
        var storage = new JsonCharacterStorage(this.mockPluginInterface, this.mockPluginLog);
        string accountIdentity = "BackupUser_33";
        var originalCharacter = new Character {
            Id = Guid.NewGuid(),
            Name = "Recovered Hero",
            ContentId = 987654321,
            HomeWorldId = 33
        };

        // First save creates primary; second save rotates previous valid snapshot to .bak
        storage.Save("MasterCharacterList", accountIdentity, new List<Character> { originalCharacter });
        storage.Save("MasterCharacterList", accountIdentity, new List<Character> { originalCharacter });

        string primaryPath = Path.Combine(this.tempDirectory, $"MasterCharacterList_{accountIdentity}.json");
        File.WriteAllText(primaryPath, "{ corrupted truncated json");

        var loaded = storage.Load("MasterCharacterList", accountIdentity).ToList();

        Assert.Single(loaded);
        Assert.Equal("Recovered Hero", loaded[0].Name);
        Assert.False(File.Exists(primaryPath)); // Corrupted primary was quarantined
        Assert.NotEmpty(Directory.GetFiles(this.tempDirectory, $"MasterCharacterList_{accountIdentity}.json.corrupted.*"));
        this.mockPluginLog.Received(1).Warning(Arg.Any<Exception>(), Arg.Is<string>(s => s.Contains("recovered from backup")));

        // Subsequent save must keep valid backup intact rather than copying corrupted primary bytes
        storage.Save("MasterCharacterList", accountIdentity, loaded);
        string backupPath = $"{primaryPath}.bak";
        Assert.True(File.Exists(backupPath));
        Assert.Contains("Recovered Hero", File.ReadAllText(backupPath));
    }

    [Fact]
    public void Load_QuarantinesCorruptedPrimary_WhenBackupIsAlsoCorrupted() {
        var storage = new JsonCharacterStorage(this.mockPluginInterface, this.mockPluginLog);
        string accountIdentity = "BothCorrupt_33";
        string primaryPath = Path.Combine(this.tempDirectory, $"MasterCharacterList_{accountIdentity}.json");
        string backupPath = $"{primaryPath}.bak";

        File.WriteAllText(primaryPath, "{ corrupted primary");
        File.WriteAllText(backupPath, "{ corrupted backup");

        var loaded = storage.Load("MasterCharacterList", accountIdentity).ToList();

        Assert.Empty(loaded);
        Assert.False(File.Exists(primaryPath));
        Assert.NotEmpty(Directory.GetFiles(this.tempDirectory, $"MasterCharacterList_{accountIdentity}.json.corrupted.*"));
        this.mockPluginLog.Received(1).Error(Arg.Any<Exception>(), Arg.Is<string>(s => s.Contains("quarantined")));
    }

    [Fact]
    public void Load_ReturnsEmptyList_WhenFileDoesNotExist() {
        var storage = new JsonCharacterStorage(this.mockPluginInterface, this.mockPluginLog);

        var loadedCharacters = storage.Load("MasterCharacterList", "UnknownUser_00").ToList();

        Assert.Empty(loadedCharacters);
    }

    public void Dispose() {
        if (Directory.Exists(this.tempDirectory)) {
            Directory.Delete(this.tempDirectory, true);
        }
    }
}
