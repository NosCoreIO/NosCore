//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.SkillService;

namespace NosCore.GameObject.Services.BattleService.KillRewards;

public sealed class LootBonusService(IBuffService buffService, IEquipmentStatsService equipmentStatsService,
    IItemCatalog itemCatalog, ICardCatalog cardCatalog, IPassiveSkillService passiveSkillService) : ILootBonusService
{
    public (int Double, int None) DropChances(PlayerComponentBundle player)
    {
        int doubleChance = 0, noDropChance = 0;
        foreach (var bCard in Cards(player))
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
        foreach (var bCard in Cards(player))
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

    private IEnumerable<BCardDto> Cards(PlayerComponentBundle player) =>
        buffService.GetActiveBuffs(player).SelectMany(b => b.BCards)
            .Concat(equipmentStatsService.Resolve(player).BCards ?? [])
            .Concat(player.MedalBCards(itemCatalog, cardCatalog))
            .Concat(passiveSkillService.GetBCards(player));
}
