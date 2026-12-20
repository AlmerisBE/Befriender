namespace Befriender.Core.Migrations.Implementations;

using Befriender.Core.Characters.Contracts;
using Befriender.Core.GameData.Contracts;
using Befriender.Core.Migrations.Contracts;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using System.IO;
using System.Linq;

public class V2ContentIdIdentityMigration : IMigration {
    private IDalamudPluginInterface pluginInterface;
    private ICharacterIdentityService identityService;
    private ILocalPlayerContext localPlayerContext;
    private ICharacterStorage characterStorage;
    private IPluginLog? pluginLog;

    public int TargetVersion => 2;

    public V2ContentIdIdentityMigration(
        IDalamudPluginInterface pluginInterface,
        ICharacterIdentityService identityService,
        ILocalPlayerContext localPlayerContext,
        ICharacterStorage characterStorage,
        IPluginLog? pluginLog = null) {

        this.pluginInterface = pluginInterface;
        this.identityService = identityService;
        this.localPlayerContext = localPlayerContext;
        this.characterStorage = characterStorage;
        this.pluginLog = pluginLog;
    }

    public void Execute(string accountIdentity) {
        string legacyId = this.identityService.GetLegacyCharacterId();
        if (string.IsNullOrEmpty(legacyId) || legacyId == accountIdentity) return;

        string configDir = this.pluginInterface.ConfigDirectory.FullName;

        // 1. Migrate legacy v0 friends file first if still unmigrated
        bool movedLegacyFriends = this.MigrateRawFile(configDir, $"friends_{legacyId}.json", $"friends_{accountIdentity}.json");

        // 2. Migrate Groups and Tags files to immutable ContentId naming
        this.MigrateRawFile(configDir, $"groups_{legacyId}.json", $"groups_{accountIdentity}.json");
        this.MigrateRawFile(configDir, $"tags_{legacyId}.json", $"tags_{accountIdentity}.json");

        // 3. Migrate MasterCharacterList and replace legacy FNV hash with true ContentId
        string targetMasterPath = Path.Combine(configDir, $"MasterCharacterList_{accountIdentity}.json");
        string legacyMasterPath = Path.Combine(configDir, $"MasterCharacterList_{legacyId}.json");

        if (!File.Exists(targetMasterPath) && File.Exists(legacyMasterPath)) {
            var characters = this.characterStorage.Load("MasterCharacterList", legacyId).ToList();
            ulong legacyHash = this.localPlayerContext.GetLegacyLocalHash();
            ulong realContentId = this.localPlayerContext.GetLocalContentId();

            if (legacyHash > 0 && realContentId > 0) {
                foreach (var character in characters) {
                    if (character.AssociatedLocalPlayerIds.Remove(legacyHash)) character.AssociatedLocalPlayerIds.Add(realContentId);
                }
            }

            this.characterStorage.Save("MasterCharacterList", accountIdentity, characters);
            File.Move(legacyMasterPath, $"{legacyMasterPath}.migrated");
        }
        else if (movedLegacyFriends && !File.Exists(targetMasterPath)) {
            // V1 already ran before V2 renamed the legacy friends file; complete V1 migration immediately in the same session
            string migratedFriendsPath = Path.Combine(configDir, $"friends_{accountIdentity}.json");
            V1LegacyFriendStorageMigration.MigrateLegacyFile(migratedFriendsPath, accountIdentity, this.characterStorage, this.pluginLog);
        }
    }

    private bool MigrateRawFile(string directory, string oldFileName, string newFileName) {
        string oldPath = Path.Combine(directory, oldFileName);
        string newPath = Path.Combine(directory, newFileName);

        if (File.Exists(oldPath) && !File.Exists(newPath)) {
            File.Move(oldPath, newPath);
            return true;
        }

        return false;
    }
}