//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.SkillService;
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.MateService
{
    public sealed class MateAttackService(IBattleService battleService, IHeuristic distanceCalculator, IClock clock,
        IMateStrikeService strikes, INpcCombatCatalog catalog, ISkillCatalog skillCatalog)
        : IMateAttackService
    {
        // Keyed like the monster AI's basic attack, so both paths share one cooldown.
        private const short BasicAttackKey = 0;
        private const int MinimumCooldownMs = 200;

        public async Task<bool> BasicAttackAsync(INonPlayableEntity attacker, IAliveEntity target)
        {
            var npcMonster = attacker.NpcMonster;
            if (npcMonster == null || attacker.MapInstance is not { OnlyPlayersAct: false } map || target.MapInstance != map
                || map.EcsWorld.TryGetComponent<SkillCooldownComponent>(attacker.Entity) is not { } cooldowns)
            {
                return false;
            }

            var now = clock.GetCurrentInstant();
            if (cooldowns.NextUsableAt.TryGetValue(BasicAttackKey, out var readyAt) && readyAt > now)
            {
                return false;
            }

            var distance = (int)distanceCalculator.GetDistance((attacker.PositionX, attacker.PositionY),
                (target.PositionX, target.PositionY));
            var skill = attacker.IsLed() && catalog.BasicAttackSkill(npcMonster.NpcMonsterVNum) is { } basic
                ? skillCatalog.GetSkill(basic.SkillVNum)
                : null;
            var range = Math.Max(npcMonster.BasicRange, skill?.Range ?? 0);
            if (!SkillReach.IsInReach(SkillReach.TargetedSkill, range, 0, distance, SkillReach.SizeOf(target)))
            {
                return false;
            }

            var hit = new HitArguments { SkillId = skill?.CastId ?? 0, Skill = skill, BasicAttack = skill == null };
            return await strikes.StrikeAsync(attacker, new MateStrike(target, skill?.CastTime ?? npcMonster.BasicArea,
                DamageCalculator.KindOf(skill?.Type ?? npcMonster.AttackClass, CharacterClassType.Adventurer), BasicAttackKey, async () =>
                {
                    if (!await battleService.Hit(attacker, target, hit))
                    {
                        return false;
                    }

                    // The owner's client counts from its order, so the wind-up is part of the pause.
                    cooldowns.NextUsableAt[BasicAttackKey] =
                        now.Plus(Duration.FromMilliseconds(Math.Max(MinimumCooldownMs, npcMonster.BasicCooldown * 100)));
                    return true;
                }));
        }
    }
}
