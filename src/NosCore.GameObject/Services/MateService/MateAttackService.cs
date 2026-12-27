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
using NosCore.GameObject.Services.BattleService.MonsterBehaviours;
using NosCore.GameObject.Services.SkillService;
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.MateService
{
    public sealed class MateAttackService(IBattleService battleService, IHeuristic distanceCalculator, IClock clock,
        IMateStrikeService strikes, INpcCombatCatalog catalog, ISkillCatalog skillCatalog, ICastTermsService castTerms)
        : IMateAttackService
    {
        // Keyed like the monster AI's basic attack, so both paths share one cooldown.
        private const short BasicAttackKey = 0;
        private const int MinimumCooldownMs = 200;

        // An NPC a player leads also fights by itself, at half the pace. Its own blow must not hold up the next order.
        private const short OrderedAttackKey = -1;

        public async Task<bool> BasicAttackAsync(INonPlayableEntity attacker, IAliveEntity target)
        {
            var npcMonster = attacker.NpcMonster;
            if (npcMonster == null || attacker.MapInstance is not { OnlyPlayersAct: false } map || target.MapInstance != map
                || map.EcsWorld.TryGetComponent<SkillCooldownComponent>(attacker.Entity) is not { } cooldowns)
            {
                return false;
            }

            var now = clock.GetCurrentInstant();
            var isLed = attacker.IsLed() && !attacker.IsSunWolf();
            var cooldownKey = isLed ? OrderedAttackKey : BasicAttackKey;
            if (cooldowns.NextUsableAt.TryGetValue(cooldownKey, out var readyAt) && readyAt > now)
            {
                return false;
            }

            var distance = (int)distanceCalculator.GetDistance((attacker.PositionX, attacker.PositionY),
                (target.PositionX, target.PositionY));
            var skill = isLed && catalog.BasicAttackSkill(npcMonster.NpcMonsterVNum) is { } basic
                ? skillCatalog.GetSkill(basic.SkillVNum)
                : null;
            var range = Math.Max(npcMonster.BasicRange, skill?.Range ?? 0);
            if (!SkillReach.IsInReach(SkillReach.TargetedSkill, range, 0, distance, SkillReach.SizeOf(target),
                    castTerms.RangeBonus(attacker)))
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
                    cooldowns.NextUsableAt[cooldownKey] =
                        now.Plus(Duration.FromMilliseconds(Math.Max(MinimumCooldownMs, npcMonster.BasicCooldown * 100)));
                    if (isLed)
                    {
                        cooldowns.NextUsableAt[BasicAttackKey] = now.Plus(AttackBehaviour.BasicCooldown(npcMonster));
                    }

                    return true;
                }));
        }
    }
}
