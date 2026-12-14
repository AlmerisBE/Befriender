namespace Befriender.Core.Characters.Contracts;

using Befriender.Core.Characters.Models;
using System;
using System.Collections.Generic;

public interface ICharacterRegistry {
    event Action? RegistryUpdated;
    event Action<Character>? CharacterLoggedOn;

    void RegisterSource(ICharacterSource source);
    void UnregisterSource(Guid sourceId);

    void LoadMasterList(string accountIdentity);
    void SaveMasterList();

    IReadOnlyList<Character> GetAllCharacters();
    IReadOnlyList<Character> GetCharactersBySource(Guid sourceId);
    Character? GetCharacterById(Guid id);

    void RemoveCharacter(Guid id);
    void RequestRefresh(bool isUserInitiated = false);
    void RequestRefresh(IEnumerable<Guid> sourceIds, bool isUserInitiated = false);

    bool TryAddManualCharacter(ulong contentId, string name, uint homeWorldId, uint locationId);
    void SetCharacterProximityState(Guid characterId, bool isNearby);

    void NotifyDataChanged();
}