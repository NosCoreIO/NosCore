//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService;

// Cards under which nothing takes HP or MP from their bearer.
public static class VitalLocks
{
    public static bool KeepsHp(this IBuffService buffs, IAliveEntity bearer) =>
        buffs.HasEffect(bearer, BCardEffect.TimeCircleSkillsDisableHpConsumption)
        || buffs.HasEffect(bearer, BCardEffect.HideBarrelSkillNoHpConsumption)
        || buffs.HasEffect(bearer, BCardEffect.SummonedMonsterAttackNoHpMpConsumption);

    public static bool KeepsMp(this IBuffService buffs, IAliveEntity bearer) =>
        buffs.HasEffect(bearer, BCardEffect.TimeCircleSkillsDisableMpConsumption)
        || buffs.HasEffect(bearer, BCardEffect.SummonedMonsterAttackNoHpMpConsumption);
}
