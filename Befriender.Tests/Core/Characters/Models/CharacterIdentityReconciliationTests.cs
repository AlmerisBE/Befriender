namespace Befriender.Tests.Core.Characters.Models;

using Befriender.Core.Characters.Models;
using Xunit;

public class CharacterIdentityReconciliationTests {
    [Fact]
    public void IsSameIdentity_ReturnsTrue_WhenContentIdMatchesDespiteHomeWorldAndNameTransfer() {
        var character = new Character {
            ContentId = 987654321UL,
            Name = "Old Name",
            HomeWorldId = 80
        };

        bool matches = character.IsSameIdentity(987654321UL, "New Name", 403);

        Assert.True(matches);
    }

    [Fact]
    public void IsSameIdentity_ReturnsFalse_WhenBothContentIdsArePresentAndDifferentDespiteSameNameAndWorld() {
        var originalCharacter = new Character {
            ContentId = 111111UL,
            Name = "Same Name",
            HomeWorldId = 80
        };

        bool matches = originalCharacter.IsSameIdentity(222222UL, "Same Name", 80);

        Assert.False(matches);
    }

    [Fact]
    public void ReconcileIdentity_ArchivesPreviousHomeWorldAndName_OnServerTransferAndRename() {
        var character = new Character {
            ContentId = 0,
            Name = "Y'shtola Rhul",
            HomeWorldId = 80
        };

        bool changed = character.ReconcileIdentity(555666777UL, "Matoya", 403);

        Assert.True(changed);
        Assert.Equal(555666777UL, character.ContentId);
        Assert.Equal("Matoya", character.Name);
        Assert.Equal(403u, character.HomeWorldId);
        Assert.Single(character.PreviousNames, "Y'shtola Rhul");
        Assert.Single(character.PreviousHomeWorldIds, 80u);
    }

    [Fact]
    public void IsSameIdentity_ReturnsFalse_WhenBothHomeWorldIdsAreZero() {
        var character = new Character {
            ContentId = 0,
            Name = "Unknown World",
            HomeWorldId = 0
        };

        Assert.False(character.IsSameIdentity(0, "Unknown World", 0));
    }
}