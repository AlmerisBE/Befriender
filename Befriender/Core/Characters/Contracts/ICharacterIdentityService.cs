namespace Befriender.Core.Characters.Contracts;

public interface ICharacterIdentityService {
    string GetCurrentCharacterId();
    string GetLegacyCharacterId();
}