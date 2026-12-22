//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.BCardEffects;

// One carried card line being added to Totals, for a holder of the given level.
public readonly record struct BCardLineContext<TTotals>(TTotals Totals, BCardDto Card, int Level, bool Reduces = false)
{
    // FirstData, scaled by the holder's level when the line says so.
    public int Value => Reduces
        ? -BattleStatsProvider.ScaleByLevel(Card, Level)
        : BattleStatsProvider.ScaleByLevel(Card, Level);

    public int First => Reduces ? -Card.FirstData : Card.FirstData;

    public int Second => Reduces
        ? -BattleStatsProvider.ScaleSecondByLevel(Card, Level)
        : BattleStatsProvider.ScaleSecondByLevel(Card, Level);
}
