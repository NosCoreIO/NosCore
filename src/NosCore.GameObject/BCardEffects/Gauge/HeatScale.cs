//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.BCardEffects.Gauge;

public static class HeatScale
{
    private const int FullHeat = 100;

    // A line that grows from FirstData on a cold bar to SecondData on a full one.
    public static int Of(BCardDto card, int heat) => card.FirstData + (card.SecondData - card.FirstData) * heat / FullHeat;
}
