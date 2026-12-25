//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterRankingService;

public interface ICharacterRankingService
{
    Task<CharacterRankings> GetRankingsAsync();

    // The rankings when they were built anew since the last call, null while they are the same.
    Task<CharacterRankings?> GetRenewedRankingsAsync();

    // The character's place among every ranked character by the reputation earned this month, 1 for the highest.
    int? GetReputationPlace(long characterId);
}

public sealed record RankedCharacter(long CharacterId, byte Level, byte HeroLevel, long Score, string Name);

public sealed record CharacterRankings(
    IReadOnlyList<RankedCharacter> Popularity,
    IReadOnlyList<RankedCharacter> Reputation,
    IReadOnlyList<RankedCharacter> CombatPoints);
