//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;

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

    // Gold a pet or partner earns is its owner's, so the cards it holds while it is out count for the owner.
    private int GoldBonusPercent(PlayerComponentBundle player) =>
        GoldBonusPercentOf(player) + player.Mates.Values.Where(m => m.IsTeamMember)
            .Sum(m => m.Entity is { Hp: > 0 } mate ? GoldBonusPercentOf(mate) : 0);

    private int GoldBonusPercentOf(IAliveEntity holder) =>
        heldEffects.Of(holder).Sum(bCard => bCard.Effect() switch
        {
            BCardEffect.ItemIncreaseEarnedGold => BattleStatsProvider.ScaleByLevel(bCard, holder.Level),
            BCardEffect.ItemIncreaseEarnedGoldNegated => -BattleStatsProvider.ScaleByLevel(bCard, holder.Level),
            _ => 0,
        });
}
