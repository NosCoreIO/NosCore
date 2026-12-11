//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.EquipmentService;

namespace NosCore.GameObject.Services.BattleService;

public sealed class DamageReflectionService(IBuffService buffService, IEquipmentStatsService equipmentStatsService,
    IRandomProvider random) : IDamageReflectionService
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

        var cap = (long)target.MaxHp * MaxReflectedPercentOfMaxHp / 100;
        long hpLoss = 0, hpGain = 0, mpChange = 0;
        foreach (var card in cards)
        {
            switch (card.Effect())
            {
                case BCardEffect.ReflectOnDefence when Rolls(card.FirstData):
                    hpLoss += Math.Min(Share(damageTaken, card.SecondData), cap);
                    break;
                case BCardEffect.ReflectOnDefenceNegated when Rolls(card.FirstData):
                    hpLoss += Share(damageTaken, card.SecondData);
                    break;
                case BCardEffect.ReflectCritOnDefence when critical && Rolls(card.FirstData):
                    hpLoss += Share(damageTaken, card.SecondData);
                    break;
                case BCardEffect.ReflectionEnemyHpDecreased:
                    hpLoss += Math.Min(Share(damageTaken, card.FirstData), cap);
                    break;
                case BCardEffect.ReflectionEnemyHpIncreased:
                    hpGain += Share(damageTaken, card.FirstData);
                    break;
                case BCardEffect.ReflectionEnemyMpIncreased:
                    mpChange += Share(damageTaken, card.FirstData);
                    break;
                case BCardEffect.ReflectionEnemyMpDecreased:
                    mpChange -= Share(damageTaken, card.FirstData);
                    break;
            }
        }

        // The attacker is left standing: a reflected blow is not a kill to reward.
        var hp = (int)Math.Clamp(attacker.Hp + hpGain - hpLoss, 1, attacker.MaxHp);
        var mp = (int)Math.Clamp(attacker.Mp + mpChange, 0, attacker.MaxMp);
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

    private static long Share(int damage, int percent) => (long)damage * Math.Max(0, percent) / 100;

    private bool Rolls(int percent) => percent > 0 && random.Next(0, 100) < percent;
}
