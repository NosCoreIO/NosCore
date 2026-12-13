//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.FamilyService;

namespace NosCore.GameObject.Services.BattleService;

public sealed class RecoveryBonusService(IBuffService buffService, IEquipmentStatsService equipmentStatsService)
    : IRecoveryBonusService
{
    public int Boost(IAliveEntity user, int amount, ItemType itemType)
    {
        if (amount <= 0)
        {
            return amount;
        }

        var equipment = equipmentStatsService.Resolve(user);
        var percent = buffService.GetActiveBuffs(user).SelectMany(b => b.BCards)
            .Concat(equipment.BCards ?? [])
            .Sum(c => c.Effect() switch
            {
                BCardEffect.LeonaPassiveSkillIncreaseRecoveryItems => BattleStatsProvider.ScaleByLevel(c, user.Level),
                BCardEffect.LeonaPassiveSkillDecreaseRecoveryItems => -BattleStatsProvider.ScaleByLevel(c, user.Level),
                _ => 0,
            })
            + (user is PlayerComponentBundle player ? player.FamilyRecoveryPercent(itemType) : 0)
            + (itemType is ItemType.Food or ItemType.Snack ? equipment.FoodRecoveryPercent : 0);
        return (int)((long)amount * Math.Max(0, 100 + percent) / 100);
    }
}
