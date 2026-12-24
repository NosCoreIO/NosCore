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
        Task<bool> CastAsync(PlayerComponentBundle owner, Mate mate, SkillDto skill, IAliveEntity target,
            SpPartnerRank rank = SpPartnerRank.NotIdentifiedYet);
    }

    public sealed class MateSkillCastService(IBattleService battleService, IHeuristic distanceCalculator, IClock clock,
        IHeldEffectService heldEffects, IBuffService buffService) : IMateSkillCastService, ISingletonService
    {
        private const int MinimumCooldownMs = 200;

        public async Task<bool> CastAsync(PlayerComponentBundle owner, Mate mate, SkillDto skill, IAliveEntity target,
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
                await owner.SendPacketAsync(owner.GenerateSayi(SayColorType.Yellow, Game18NConstString.CantUseIt));
                return false;
            }

            // Both are settled before the blow, so a card the skill itself gives only counts from the next cast.
            var held = heldEffects.Of(entity);
            var mpCost = buffService.KeepsMp(entity) ? 0 : SkillCosts.Mp(entity, held, skill.MpCost);
            var cooldown = Math.Max(MinimumCooldownMs, SkillCosts.Cooldown(entity, held, skill.Cooldown * 100,
                DamageCalculator.KindOf(skill.Type, CharacterClassType.Adventurer, skill.UsesSecondaryWeapon)));
            if (entity.Mp < mpCost)
            {
                return false;
            }

            var distance = (int)distanceCalculator.GetDistance((entity.PositionX, entity.PositionY),
                (target.PositionX, target.PositionY));
            var targetArea = target is INonPlayableEntity { NpcMonster: { } npcMonster } ? npcMonster.BasicArea : (byte)0;
            if (!SkillReach.IsInReach(skill.TargetType, skill.Range, skill.TargetRange, distance, targetArea)
                || !await battleService.Hit(entity, target, new HitArguments { SkillId = skill.CastId, Skill = skill, PartnerSkillRank = rank }))
            {
                return false;
            }

            entity.NextUsableAt[skill.SkillVNum] = now.Plus(Duration.FromMilliseconds(cooldown));
            entity.Mp -= mpCost;
            await buffService.ApplyCastingEffectsAsync(entity, mpCost, skill.Kind == SkillKind.Attack);
            await owner.SendPacketAsync(mate.GeneratePst());
            return true;
        }
    }
}
