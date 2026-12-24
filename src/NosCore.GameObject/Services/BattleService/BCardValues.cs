//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.Services.BattleService;

public static class BCardValues
{
    // The lines with every value that grows with a level worked out at this one.
    public static IReadOnlyList<BCardDto> AtLevel(this IReadOnlyList<BCardDto> bCards, int level) =>
        bCards.Any(IsScaled)
            ? bCards.Select(b => IsScaled(b)
                ? b.WithValues(BattleStatsProvider.ScaleByLevel(b, level), BattleStatsProvider.ScaleSecondByLevel(b, level), false)
                : b).ToArray()
            : bCards;

    public static BCardDto WithValues(this BCardDto bCard, int firstData, int secondData, bool isLevelScaled) => new()
    {
        BCardId = bCard.BCardId,
        CardId = bCard.CardId,
        SkillVNum = bCard.SkillVNum,
        Type = bCard.Type,
        SubType = bCard.SubType,
        FirstData = firstData,
        SecondData = secondData,
        ThirdData = bCard.ThirdData,
        CastType = bCard.CastType,
        IsLevelScaled = isLevelScaled,
        IsLevelDivided = bCard.IsLevelDivided,
        AppliesToCaster = bCard.AppliesToCaster,
        Chance = bCard.Chance,
        IsSideEffect = bCard.IsSideEffect,
        Slot = bCard.Slot,
        Recipient = bCard.Recipient
    };

    private static bool IsScaled(BCardDto bCard) => bCard.IsLevelScaled || bCard.IsSecondLevelScaled;
}
