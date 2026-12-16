namespace Befriender.Tests.Core.Characters.Services;

using Befriender.Core.Characters.Services;
using Dalamud.Plugin.Services;
using NSubstitute;
using Xunit;

public class CharacterIdentityServiceTests {
    private IClientState mockClientState;
    private IPlayerState mockPlayerState;

    public CharacterIdentityServiceTests() {
        this.mockClientState = Substitute.For<IClientState>();
        this.mockPlayerState = Substitute.For<IPlayerState>();
    }

    [Fact]
    public void GetCurrentCharacterId_ReturnsContentIdString_WhenLoggedInAndLoaded() {
        this.mockClientState.IsLoggedIn.Returns(true);
        this.mockPlayerState.IsLoaded.Returns(true);
        this.mockPlayerState.ContentId.Returns(18014398509481984UL);

        var service = new CharacterIdentityService(this.mockClientState, this.mockPlayerState);

        Assert.Equal("18014398509481984", service.GetCurrentCharacterId());
    }

    [Fact]
    public void GetCurrentCharacterId_ReturnsEmpty_WhenNotLoggedInOrNotLoaded() {
        this.mockClientState.IsLoggedIn.Returns(false);
        this.mockPlayerState.IsLoaded.Returns(true);
        this.mockPlayerState.ContentId.Returns(18014398509481984UL);

        var service = new CharacterIdentityService(this.mockClientState, this.mockPlayerState);

        Assert.Equal(string.Empty, service.GetCurrentCharacterId());
    }
}