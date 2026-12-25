//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Ecs.Extensions;

public static class TimeSpaceAttemptExtensions
{
    public const short LoserModeFailures = 2;

    public static short RecordTimeSpaceFailure(this PlayerComponentBundle character, short timeSpaceId)
    {
        var failures = character.TimeSpaceFailures ?? ImmutableDictionary<short, short>.Empty;
        var count = (short)(failures.GetValueOrDefault(timeSpaceId) + 1);
        character.TimeSpaceFailures = failures.SetItem(timeSpaceId, count);
        return count;
    }

    // Clearing any time-space starts every count over, not only the one for the time-space cleared.
    public static void ClearTimeSpaceFailures(this PlayerComponentBundle character)
    {
        character.TimeSpaceFailures = null;
    }

    // The short wait shown on the player's cards before another mission.
    public static async Task WaitForNextMissionAsync(this PlayerComponentBundle character, ICardCatalog cardCatalog, IBuffService buffService)
    {
        if (cardCatalog.GetTriggeredCard(CardTrigger.MissionEnded) is { } waiting)
        {
            await buffService.ApplyAsync(character, waiting, cardCatalog.GetCardBCards(waiting.CardId), character);
        }
    }

    public static bool OffersLoserMode(this PlayerComponentBundle character, short timeSpaceId) =>
        character.TimeSpaceFailures?.GetValueOrDefault(timeSpaceId) >= LoserModeFailures;
}
