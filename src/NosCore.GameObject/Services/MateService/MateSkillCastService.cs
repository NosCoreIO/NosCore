//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.MateService
{
    // What a skill cast from a NosMate's skill bar has to pass and what it costs, for a partner and a pet alike.
    public interface IMateSkillCastService
    {
        Task<bool> CastAsync(PlayerComponentBundle owner, Mate mate, SkillDto skill, int slot, IAliveEntity target,
            SpPartnerRank rank = SpPartnerRank.NotIdentifiedYet);
    }

    public sealed class MateSkillCastService(IBattleService battleService, IHeuristic distanceCalculator, IClock clock,
        IHeldEffectService heldEffects, IBuffService buffService, IMateStrikeService strikes) : IMateSkillCastService, ISingletonService
    {
        private const int MinimumCooldownMs = 200;

        public async Task<bool> CastAsync(PlayerComponentBundle owner, Mate mate, SkillDto skill, int slot, IAliveEntity target,
            SpPartnerRank rank = SpPartnerRank.NotIdentifiedYet)
        {
            var now = clock.GetCurrentInstant();
            if (!mate.IsTeamMember
                || mate.Entity is not { } entity
                || target.MapInstance != entity.MapInstance)
            {
                return false;
            }

            if (entity.NextUsableAt.TryGetValue(skill.SkillVNum, out var readyAt) && readyAt > now)
            {
                return false;
            }

            // Both are settled before the blow, so a card the skill itself gives only counts from the next cast.
            var held = heldEffects.Of(entity);
            var mpCost = buffService.KeepsMp(entity) ? 0 : SkillCosts.Mp(entity, held, skill.MpCost);
            var kind = DamageCalculator.KindOf(skill.Type, CharacterClassType.Adventurer, skill.UsesSecondaryWeapon);
            var cooldown = Duration.FromMilliseconds(Math.Max(MinimumCooldownMs, SkillCosts.Cooldown(entity, held, skill.Cooldown * 100, kind)));
            if (entity.Mp < mpCost)
            {
                return false;
            }

            var distance = (int)distanceCalculator.GetDistance((entity.PositionX, entity.PositionY),
                (target.PositionX, target.PositionY));
            var targetArea = target is INonPlayableEntity { NpcMonster: { } npcMonster } ? npcMonster.BasicArea : (byte)0;
            if (!SkillReach.IsInReach(skill.TargetType, skill.Range, skill.TargetRange, distance, targetArea))
            {
                return false;
            }

            var map = entity.MapInstance;
            var form = mate.SpecialistMorph;
            return await strikes.StrikeAsync(entity, new MateStrike(skill.CastTime, kind, skill.SkillVNum, async () =>
            {
                if (!await battleService.Hit(entity, target,
                        new HitArguments { SkillId = skill.CastId, Skill = skill, PartnerSkillRank = rank, Cooldown = cooldown }))
                {
                    return false;
                }

                // The blow can knock the mate out, which takes its entity away.
                if (!map.EcsWorld.IsAlive(entity.Entity))
                {
                    return true;
                }

                // The map tells the owner when the slot is ready again, as it does for a player's own skills.
                var usableAt = clock.GetCurrentInstant().Plus(cooldown);
                entity.NextUsableAt[skill.SkillVNum] = usableAt;
                // A partner that turned back while winding up has no such slot any more.
                if (mate.SpecialistMorph == form)
                {
                    entity.PendingResets[slot] = usableAt;
                }

                entity.Mp = Math.Max(0, entity.Mp - mpCost);
                await buffService.ApplyCastingEffectsAsync(entity, mpCost, skill.Kind == SkillKind.Attack);
                await owner.SendPacketAsync(mate.GeneratePst());
                return true;
            }));
        }
    }
}
