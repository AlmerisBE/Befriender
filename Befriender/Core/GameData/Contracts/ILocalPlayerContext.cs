namespace Befriender.Core.GameData.Contracts;

public interface ILocalPlayerContext {
    ulong GetLocalContentId();
    ulong GetLegacyLocalHash();
    bool IsVisitingAnotherWorld();
}