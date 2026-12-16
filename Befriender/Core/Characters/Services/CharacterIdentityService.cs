namespace Befriender.Core.Characters.Services;

using Befriender.Core.Characters.Contracts;
using Dalamud.Plugin.Services;

public class CharacterIdentityService : ICharacterIdentityService {
    private IClientState clientState;
    private IPlayerState playerState;

    public CharacterIdentityService(IClientState clientState, IPlayerState playerState) {
        this.clientState = clientState;
        this.playerState = playerState;
    }

    public string GetCurrentCharacterId() {
        if (!this.clientState.IsLoggedIn || !this.playerState.IsLoaded || this.playerState.ContentId == 0) return string.Empty;
        return this.playerState.ContentId.ToString();
    }

    public string GetLegacyCharacterId() {
        if (!this.clientState.IsLoggedIn || !this.playerState.IsLoaded) return string.Empty;
        var name = this.playerState.CharacterName;
        var homeWorldId = this.playerState.HomeWorld.RowId;
        if (string.IsNullOrWhiteSpace(name) || homeWorldId == 0) return string.Empty;
        return $"{name}_{homeWorldId}";
    }
}