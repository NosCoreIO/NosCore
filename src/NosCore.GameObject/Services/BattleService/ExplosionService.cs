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
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Networking;

namespace NosCore.GameObject.Services.BattleService;

public sealed class ExplosionService(ITargetResolver targetResolver, IBattleStatsProvider statsProvider, IBuffService buffService,
    ISessionRegistry sessionRegistry, IRandomProvider random) : IExplosionService, ISingletonService
{
    private const int CaughtEffect = 194;

    // The packet traces show the loss 0.4 to 1 second after the death.
    private static readonly TimeSpan AfterDeath = TimeSpan.FromMilliseconds(700);

    public Explosion? Prepare(IAliveEntity attacker, IAliveEntity target, SkillInfo skill) =>
        AroundTheAttacker(attacker, skill) ?? OnTheTarget(attacker, target, skill);

    private Explosion? OnTheTarget(IAliveEntity attacker, IAliveEntity target, SkillInfo skill)
    {
        var damage = skill.BCards
            .Where(card => card.Effect() == BCardEffect.SpecialDamageAndExplosionsChanceExplosion && random.RollsPercent(card.FirstData))
            .Sum(card => BattleStatsProvider.ScaleSecondByLevel(card, attacker.Level));
        return damage <= 0 ? null : new Explosion([target], damage);
    }

    private Explosion? AroundTheAttacker(IAliveEntity attacker, SkillInfo skill)
    {
        var stats = statsProvider.GetStats(attacker);
        var skillCards = skill.BCards
            .Where(card => card.Effect() == BCardEffect.SpecialDamageAndExplosionsExplosionCauses)
            .ToList();
        var radius = skillCards.Select(card => (int)card.FirstData).Append(stats.ExplosionRadius).Max();
        var damage = stats.ExplosionDamage + skillCards.Sum(card => BattleStatsProvider.ScaleSecondByLevel(card, attacker.Level));
        return radius <= 0 || damage <= 0 || attacker.MapInstance is not { } map
            ? null
            : new Explosion(targetResolver.ResolveAroundBody(attacker, map, radius), damage);
    }

    public async Task ExplodeAsync(Explosion explosion)
    {
        foreach (var victim in explosion.Victims.Where(victim => victim.IsAlive
            && !buffService.HasEffect(victim, BCardEffect.NoDefeatAndNoDamageNeverReceiveDamage)
            && !buffService.KeepsHp(victim)))
        {
            // No trace shows an explosion that kills, so it leaves its victims at 1 HP.
            victim.Hp = Math.Max(1, victim.Hp - explosion.Damage);
            await victim.MapInstance.SendPacketAsync(victim.GenerateEff(CaughtEffect));
            await HitPackets.SendTargetStatAsync(victim, sessionRegistry);
            await HitPackets.BroadcastTargetInfoAsync(victim);
        }
    }

    public async Task ExplodeAfterDeathAsync(MonsterComponentBundle fallen, int radius, int damage)
    {
        var map = fallen.MapInstance;
        try
        {
            await Task.Delay(AfterDeath, map.Time);
            await map.Executor.RunAsync(() => map.EcsWorld.IsAlive(fallen.Entity)
                ? ExplodeAsync(new Explosion(targetResolver.ResolveAroundBody(fallen, map, radius), damage))
                : Task.CompletedTask);
        }
        catch (ObjectDisposedException)
        {
        }
    }
}
