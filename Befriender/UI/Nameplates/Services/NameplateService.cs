namespace Befriender.UI.Nameplates.Services;

using Befriender.Core.Characters.Contracts;
using Befriender.Core.Characters.Models;
using Befriender.Core.Configuration.Contracts;
using Befriender.Core.Logging.Contracts;
using Befriender.UI.Nameplates.Contracts;
using Dalamud.Game.Gui.NamePlate;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using System;
using System.Collections.Generic;
using System.Numerics;

public class NameplateService : INameplateService, IDisposable {
    private sealed class NameWorldComparer : IEqualityComparer<(string Name, uint HomeWorldId)> {
        public bool Equals((string Name, uint HomeWorldId) x, (string Name, uint HomeWorldId) y) {
            return x.HomeWorldId == y.HomeWorldId && string.Equals(x.Name, y.Name, StringComparison.OrdinalIgnoreCase);
        }

        public int GetHashCode((string Name, uint HomeWorldId) obj) {
            return HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Name), obj.HomeWorldId);
        }
    }

    private static readonly NameWorldComparer LookupComparer = new();

    private INamePlateGui namePlateGui;
    private ICharacterRegistry registry;
    private IConfigurationService configService;
    private ILoggerService logger;

    private volatile Dictionary<(string Name, uint HomeWorldId), Character> characterLookup = new(LookupComparer);

    public NameplateService(
        INamePlateGui namePlateGui,
        ICharacterRegistry registry,
        IConfigurationService configService,
        ILoggerService logger) {

        this.namePlateGui = namePlateGui;
        this.registry = registry;
        this.configService = configService;
        this.logger = logger;

        this.RebuildLookupCache();
        this.registry.RegistryUpdated += this.RebuildLookupCache;

        this.logger.Info("[NameplateService] Initializing and subscribing to OnNamePlateUpdate.");
        this.namePlateGui.OnNamePlateUpdate += this.HandleNamePlateUpdate;
    }

    private void RebuildLookupCache() {
        var lookup = new Dictionary<(string Name, uint HomeWorldId), Character>(LookupComparer);
        foreach (var character in this.registry.GetAllCharacters()) {
            if (!string.IsNullOrEmpty(character.Name) && character.HomeWorldId > 0) {
                lookup[(character.Name, character.HomeWorldId)] = character;
            }
        }
        this.characterLookup = lookup;
    }

    private (SeString, SeString) CreateColorWrapper(Vector4 color) {
        using var leftSeString = new RentedSeStringBuilder();
        using var rightSeString = new RentedSeStringBuilder();

        leftSeString.Builder.PushColorRgba(color);
        rightSeString.Builder.PopColor();

        return (
            leftSeString.Builder.ToReadOnlySeString().ToDalamudString(),
            rightSeString.Builder.ToReadOnlySeString().ToDalamudString()
        );
    }

    private void HandleNamePlateUpdate(INamePlateUpdateContext context, IReadOnlyList<INamePlateUpdateHandler> handlers) {
        var config = this.configService.GetConfig();
        if (!config.EnableOthersNameplateColor) return;

        var lookup = this.characterLookup;
        if (lookup.Count == 0) return;

        foreach (var handler in handlers) {
            var player = handler.PlayerCharacter;
            if (player == null) continue;

            var name = player.Name.TextValue;
            var worldId = player.HomeWorld.RowId;
            if (string.IsNullOrEmpty(name) || worldId == 0) continue;

            if (lookup.TryGetValue((name, worldId), out var match) && !match.IsActivelyTracked) {
                // Must generate a new SeString instance per handler to prevent native engine memory tangling
                var wrapper = this.CreateColorWrapper(config.OthersNameplateColor);

                handler.NameParts.TextWrap = wrapper;

                // Safely apply wrappers only if the components actually contain text
                if (handler.DisplayTitle && !string.IsNullOrEmpty(handler.Title.TextValue)) {
                    handler.TitleParts.OuterWrap = wrapper;
                }

                if (!string.IsNullOrEmpty(handler.FreeCompanyTag.TextValue)) {
                    handler.FreeCompanyTagParts.OuterWrap = wrapper;
                }
            }
        }
    }

    public void Dispose() {
        this.logger.Info("[NameplateService] Disposing and unsubscribing from OnNamePlateUpdate.");
        this.namePlateGui.OnNamePlateUpdate -= this.HandleNamePlateUpdate;
        this.registry.RegistryUpdated -= this.RebuildLookupCache;
    }
}