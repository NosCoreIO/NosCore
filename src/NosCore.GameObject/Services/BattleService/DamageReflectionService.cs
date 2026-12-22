//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.BCardEffects;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.SpecialistGaugeService;

namespace NosCore.GameObject.Services.BattleService;

public sealed class DamageReflectionService(IBuffService buffService, IEquipmentStatsService equipmentStatsService,
    IRandomProvider random, ISpecialistGaugeService specialistGauges) : IDamageReflectionService
{
    // The card texts of 104/11 and 20/32 cap them at "50% of the max. HP of the player with the buff".
    private const int MaxReflectedPercentOfMaxHp = 50;

    public async Task ReflectAsync(IAliveEntity target, IAliveEntity attacker, int damageTaken, bool critical = false)
    {
        if (damageTaken <= 0 || ReferenceEquals(target, attacker) || !attacker.IsAlive)
        {
            return;
        }

        var cards = buffService.GetActiveBuffs(target).SelectMany(b => b.BCards)
            .Concat(equipmentStatsService.Resolve(target).BCards ?? [])
            .ToList();
        if (cards.Count == 0)
        {
            return;
        }

        var totals = new ReflectTotals(damageTaken, critical, (long)target.MaxHp * MaxReflectedPercentOfMaxHp / 100, random,
            target is PlayerComponentBundle heated && specialistGauges.IsHighlyHeated(heated));
        foreach (var card in cards)
        {
            BCardEffectDispatch.ApplyReflect(new BCardLineContext<ReflectTotals>(totals, card, target.Level));
        }

        // The attacker is left standing: a reflected blow is not a kill to reward.
        var hp = (int)Math.Clamp(attacker.Hp + totals.HpGain - (buffService.KeepsHp(attacker) ? 0 : totals.HpLoss), 1, attacker.MaxHp);
        var mp = (int)Math.Clamp(attacker.Mp + totals.MpChange, 0, attacker.MaxMp);
        if (hp == attacker.Hp && mp == attacker.Mp)
        {
            return;
        }

        var hurt = hp < attacker.Hp;
        attacker.Hp = hp;
        attacker.Mp = mp;
        if (hurt)
        {
            await buffService.RemoveEffectAsync(attacker, BCardEffect.SeSpecialistEndsOnDamageTaken);
        }

        if (attacker is PlayerComponentBundle player)
        {
            await player.SendPacketAsync(player.GenerateStat());
        }
    }
}
