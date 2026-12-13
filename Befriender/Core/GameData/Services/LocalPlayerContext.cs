namespace Befriender.Core.GameData.Services;

using Befriender.Core.GameData.Contracts;
using Dalamud.Plugin.Services;

public class LocalPlayerContext : ILocalPlayerContext {
    private IPlayerState playerState;

    public LocalPlayerContext(IPlayerState playerState) {
        this.playerState = playerState;
    }

    public ulong GetLocalContentId() {
        return this.playerState.IsLoaded ? this.playerState.ContentId : 0;
    }

    public ulong GetLegacyLocalHash() {
        if (!this.playerState.IsLoaded || string.IsNullOrWhiteSpace(this.playerState.CharacterName)) return 0;

        string identityKey = $"{this.playerState.CharacterName}@{this.playerState.HomeWorld.RowId}";
        ulong hash = 14695981039346656037;
        foreach (char c in identityKey) {
            hash ^= c;
            hash *= 1099511628211;
        }
        return hash;
    }

    public bool IsVisitingAnotherWorld() {
        if (!this.playerState.IsLoaded) return false;
        uint current = this.playerState.CurrentWorld.RowId;
        uint home = this.playerState.HomeWorld.RowId;
        return current > 0 && home > 0 && current != home;
    }
}