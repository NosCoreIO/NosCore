//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.BattleService.KillRewards;

public sealed class LootBonusService(IHeldEffectService heldEffects) : ILootBonusService
{
    public (int Double, int None) DropChances(PlayerComponentBundle player)
    {
        int doubleChance = 0, noDropChance = 0;
        foreach (var bCard in heldEffects.Of(player))
        {
            switch (bCard.Effect())
            {
                case BCardEffect.DropX2Chance:
                    doubleChance += BattleStatsProvider.ScaleByLevel(bCard, player.Level);
                    break;
                case BCardEffect.NoDropChance:
                    noDropChance += BattleStatsProvider.ScaleByLevel(bCard, player.Level);
                    break;
            }
        }

        return (doubleChance, noDropChance);
    }

    public long GoldBonus(PlayerComponentBundle player, long amount) =>
        (long)(amount * (1 + GoldBonusPercent(player) / 100d)) - amount;

    private int GoldBonusPercent(PlayerComponentBundle player)
    {
        var percent = 0;
        foreach (var bCard in heldEffects.Of(player))
        {
            switch (bCard.Effect())
            {
                case BCardEffect.ItemIncreaseEarnedGold:
                    percent += BattleStatsProvider.ScaleByLevel(bCard, player.Level);
                    break;
                case BCardEffect.ItemIncreaseEarnedGoldNegated:
                    percent -= BattleStatsProvider.ScaleByLevel(bCard, player.Level);
                    break;
            }
        }

        return percent;
    }
}
