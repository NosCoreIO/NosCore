//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

// Type 65 subtype 4 on a skill stores a share of what it does to each target, and type 58 subtype 4
// on the card it leaves on the caster adds the total to every blow of the next attack.
public static class StoredDamage
{
    // Each storing skill has a card of its own: Soulripper's and Iceberg Warning's.
    public static readonly IReadOnlyList<BCardEffect> Spending =
        [BCardEffect.BearSpiritNextSkillDamageFromStored, BCardEffect.BearSpiritNextSkillDamageFromStoredNegated];

    public static async Task<SkillInfo> SpendAsync(IBuffService buffService, IAliveEntity origin, SkillInfo skill)
    {
        if (skill.Kind == SkillKind.Debuff || origin is not PlayerComponentBundle player)
        {
            return skill;
        }

        var stored = player.StoredDamage;
        player.StoredDamage = 0;
        var card = buffService.GetActiveBuffs(player).SelectMany(buff => buff.BCards)
            .FirstOrDefault(bCard => Spending.Contains(bCard.Effect()));
        if (card == null)
        {
            return skill;
        }

        await buffService.RemoveEffectAsync(player, card.Effect());
        return skill with { StoredDamage = Math.Max(card.FirstData, Math.Min(stored, card.SecondData)) };
    }

    public static void Store(IAliveEntity origin, SkillInfo skill, int damage)
    {
        if (origin is not PlayerComponentBundle player || damage <= 0
            || skill.BCards.FirstOrDefault(card => card.Effect() is BCardEffect.FireCannoneerRangeBuffStoresDamage
                or BCardEffect.FireCannoneerRangeBuffStoresDamageNegated) is not { } storing)
        {
            return;
        }

        player.StoredDamage += (int)Math.Min((long)damage * storing.FirstData / 100, storing.SecondData);
    }
}
