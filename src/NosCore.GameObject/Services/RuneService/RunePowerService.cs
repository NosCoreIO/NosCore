//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NosCore.Algorithm.RuneCarvingService;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;

namespace NosCore.GameObject.Services.RuneService;

public sealed class RunePowerService(IEquipmentStatsService equipmentStatsService, IRuneCarvingService runeCarvingService,
        IRandomProvider random)
    : IRunePowerService, ISingletonService
{
    private const int Always = 100;

    private static readonly FrozenDictionary<BCardEffect, RuneType> DamagingPowers = new Dictionary<BCardEffect, RuneType>
        {
            [BCardEffect.ApocalypsePowerChance] = RuneType.WeaponApocalypsePower,
            [BCardEffect.WolfPowerChance] = RuneType.WeaponWolfPower,
            [BCardEffect.ExplosionPowerChance] = RuneType.WeaponExplosionPower,
            [BCardEffect.LightningPowerChance] = RuneType.WeaponLightningPower,
            [BCardEffect.BearPowerChance] = RuneType.WeaponBearPower,
        }.ToFrozenDictionary();

    public RunePowerHit Roll(IAliveEntity attacker)
    {
        var triggered = Effects(attacker)
            .Where(c => DamagingPowers.ContainsKey(c.Effect()) && random.RollsPercent(c.FirstData))
            .ToList();
        return triggered.Count == 0
            ? RunePowerHit.None
            : new RunePowerHit(
                triggered.Sum(c => runeCarvingService.GetPowerDamage(DamagingPowers[c.Effect()], attacker.Level)),
                triggered.Select(c => new BCardDto
                {
                    Type = BCardEffect.BuffChanceCausing.Type(),
                    SubType = BCardEffect.BuffChanceCausing.SubType(),
                    FirstData = Always,
                    SecondData = c.SecondData,
                }).ToList());
    }

    public IReadOnlyList<BCardDto> GetKnockBacks(IAliveEntity attacker) =>
        Effects(attacker).Where(c => c.Effect() == BCardEffect.KnockBackOnAttackChance).ToList();

    private IReadOnlyList<BCardDto> Effects(IAliveEntity attacker) => equipmentStatsService.Resolve(attacker).BCards ?? [];
}
