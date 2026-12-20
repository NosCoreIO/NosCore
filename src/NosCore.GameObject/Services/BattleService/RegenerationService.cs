//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using NosCore.GameObject.Ecs;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Algorithm.RecoveryRateService;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;

namespace NosCore.GameObject.Services.BattleService;

public sealed class RegenerationService(
    IClock clock,
    EquipmentService.IEquipmentStatsService equipmentStatsService,
    IBuffService buffService,
    SkillService.IPassiveSkillService passiveSkillService,
    IRecoveryRateService recoveryRates) : IRegenerationService, ISingletonService
{
    // Mana comes back on every second tick, HP on every tick.
    private static readonly Duration MpInterval = Duration.FromSeconds(4);

    // Team mates regain what their standing owner regains on each tick, a flat amount while the owner rests, and
    // nothing while the mate or its owner has fought in the last 4 seconds.
    private static readonly Duration MateCombatGrace = Duration.FromSeconds(4);
    private const int MateRestingRecovery = 20;

    // Flat points added to each regeneration tick: the effects count sitting or standing alike, the
    // armour shells' resting options only while sitting.
    private (int Hp, int HpPercent, int Mp, int MpPercent) RecoveryBonus(PlayerComponentBundle character)
    {
        var gear = equipmentStatsService.Resolve(character);
        int hp = 0, hpPercent = 0, mp = 0, mpPercent = 0;
        if (character.IsSitting)
        {
            hp += gear.RestingHpRecovery;
            mp += gear.RestingMpRecovery;
        }

        Add(gear.BCards ?? []);
        foreach (var buff in buffService.GetActiveBuffs(character))
        {
            Add(buff.BCards);
        }

        Add(passiveSkillService.GetBCards(character));

        void Add(IReadOnlyList<BCardDto> cards)
        {
            for (var i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                switch (card.Effect())
                {
                    case BCardEffect.RecoveryHpRecoveryIncreased: hp += BattleStatsProvider.ScaleByLevel(card, character.Level); break;
                    case BCardEffect.RecoveryHpRecoveryDecreased: hp -= BattleStatsProvider.ScaleByLevel(card, character.Level); break;
                    case BCardEffect.RecoveryMpRecoveryIncreased: mp += BattleStatsProvider.ScaleByLevel(card, character.Level); break;
                    case BCardEffect.RecoveryMpRecoveryDecreased: mp -= BattleStatsProvider.ScaleByLevel(card, character.Level); break;
                    case BCardEffect.RecoveryMpRecoveryPercentIncreased: mpPercent += card.FirstData; break;
                    case BCardEffect.RecoveryMpRecoveryPercentReduced: mpPercent -= card.FirstData; break;
                    case BCardEffect.DamageConvertingSkillHpRecoveryIncreased: hpPercent += card.FirstData; break;
                    case BCardEffect.DamageConvertingSkillHpRecoveryDecreased: hpPercent -= card.FirstData; break;
                }
            }
        }

        return (hp, hpPercent, mp, mpPercent);
    }

    private bool NoRecovery(PlayerComponentBundle character) =>
        buffService.HasEffect(character, BCardEffect.SummonedMonsterAttackNoHpMpRecovery);

    public void NotifyDamaged(PlayerComponentBundle character)
    {
        character.LastDamaged = clock.GetCurrentInstant();
    }

    public void NotifyDamaged(MateComponentBundle mate)
    {
        mate.LastDamaged = clock.GetCurrentInstant();
    }

    public async Task RegenerateAsync(PlayerComponentBundle character)
    {
        if (!character.IsAlive)
        {
            return;
        }

        var hpRate = recoveryRates.GetRestingHpRate(character.Class);
        var mpRate = 0;
        var now = clock.GetCurrentInstant();
        if (now - character.LastMpRegen >= MpInterval)
        {
            character.LastMpRegen = now;
            mpRate = recoveryRates.GetRestingMpRate(character.Class);
        }

        if (!character.IsSitting)
        {
            hpRate = recoveryRates.GetStandingRate(hpRate, character.Level);
            mpRate = recoveryRates.GetStandingRate(mpRate, character.Level);
        }

        var (hpBonus, hpPercent, mpBonus, mpPercent) = RecoveryBonus(character);
        hpRate = (hpRate + hpBonus) * (100 + hpPercent) / 100;
        if (mpRate > 0)
        {
            mpRate = (mpRate + mpBonus) * (100 + mpPercent) / 100;
        }

        if (buffService.HasEffect(character, BCardEffect.TimeCircleSkillsDisableHpRecovery) || NoRecovery(character))
        {
            hpRate = 0;
        }

        if (buffService.HasEffect(character, BCardEffect.TimeCircleSkillsDisableMpRecovery) || NoRecovery(character))
        {
            mpRate = 0;
        }

        await RegenerateMatesAsync(character, now, character.IsSitting ? MateRestingRecovery : hpRate,
            mpRate > 0 ? character.IsSitting ? MateRestingRecovery : mpRate : 0);

        var changed = false;
        if (character.Hp < character.MaxHp && hpRate > 0)
        {
            character.Hp = Math.Min(character.MaxHp, character.Hp + hpRate);
            changed = true;
        }

        if (character.Mp < character.MaxMp && mpRate > 0)
        {
            character.Mp = Math.Min(character.MaxMp, character.Mp + mpRate);
            changed = true;
        }

        if (changed)
        {
            await character.SendPacketAsync(character.GenerateStat());
        }
    }

    private static async Task RegenerateMatesAsync(PlayerComponentBundle owner, Instant now, int hp, int mp)
    {
        if (now - owner.LastAttack < MateCombatGrace || now - owner.LastDamaged < MateCombatGrace)
        {
            return;
        }

        foreach (var mate in owner.Mates.Values)
        {
            if (!mate.IsTeamMember || mate.Entity is not { IsAlive: true } entity
                || now - entity.LastAttack < MateCombatGrace || now - entity.LastDamaged < MateCombatGrace)
            {
                continue;
            }

            var changed = false;
            if (hp > 0 && entity.Hp < entity.MaxHp)
            {
                entity.Hp = Math.Min(entity.MaxHp, entity.Hp + hp);
                changed = true;
            }

            if (mp > 0 && entity.Mp < entity.MaxMp)
            {
                entity.Mp = Math.Min(entity.MaxMp, entity.Mp + mp);
                changed = true;
            }

            if (changed)
            {
                await owner.SendPacketAsync(mate.GeneratePst());
            }
        }
    }
}
