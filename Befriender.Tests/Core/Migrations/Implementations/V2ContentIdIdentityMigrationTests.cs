namespace Befriender.Tests.Core.Migrations.Implementations;

using Befriender.Core.Characters.Contracts;
using Befriender.Core.Characters.Models;
using Befriender.Core.GameData.Contracts;
using Befriender.Core.Migrations.Implementations;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using NSubstitute;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

public class V2ContentIdIdentityMigrationTests : IDisposable {
    private IDalamudPluginInterface mockPluginInterface;
    private ICharacterIdentityService mockIdentityService;
    private ILocalPlayerContext mockLocalPlayerContext;
    private ICharacterStorage mockStorage;
    private IPluginLog mockLog;
    private string tempDirectory;

    public V2ContentIdIdentityMigrationTests() {
        this.mockPluginInterface = Substitute.For<IDalamudPluginInterface>();
        this.mockIdentityService = Substitute.For<ICharacterIdentityService>();
        this.mockLocalPlayerContext = Substitute.For<ILocalPlayerContext>();
        this.mockStorage = Substitute.For<ICharacterStorage>();
        this.mockLog = Substitute.For<IPluginLog>();

        this.tempDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(this.tempDirectory);

        this.mockPluginInterface.ConfigDirectory.Returns(new DirectoryInfo(this.tempDirectory));
    }

    [Fact]
    public void Execute_CompletesV1MigrationImmediately_WhenLegacyV0FriendsFileExists() {
        const string legacyId = "Hero Name_33";
        const string contentId = "1234567890123456";

        this.mockIdentityService.GetLegacyCharacterId().Returns(legacyId);

        string legacyFriendsPath = Path.Combine(this.tempDirectory, $"friends_{legacyId}.json");
        string legacyJson = @"[
            {
                ""Id"": ""12345678-1234-1234-1234-123456789012"",
                ""ContentId"": 999,
                ""Name"": ""Old Friend"",
                ""HomeWorldId"": 33,
                ""IsMarkedForRemoval"": true
            }
        ]";
        File.WriteAllText(legacyFriendsPath, legacyJson);

        var migration = new V2ContentIdIdentityMigration(
            this.mockPluginInterface,
            this.mockIdentityService,
            this.mockLocalPlayerContext,
            this.mockStorage,
            this.mockLog);

        migration.Execute(contentId);

        this.mockStorage.Received(1).Save(
            "MasterCharacterList",
            contentId,
            Arg.Is<IEnumerable<Character>>(chars =>
                chars.Count() == 1 &&
                chars.First().Name == "Old Friend" &&
                chars.First().IsMarkedForRemoval
            )
        );

        Assert.False(File.Exists(legacyFriendsPath));
        Assert.True(File.Exists(Path.Combine(this.tempDirectory, $"friends_{contentId}.json.migrated")));
    }

    public void Dispose() {
        if (Directory.Exists(this.tempDirectory)) Directory.Delete(this.tempDirectory, true);
    }
}

