//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.ArenaService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MovementService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using NosCore.Core.Observability;

namespace NosCore.GameObject.Services.BattleService
{
    // Orchestrator: validate → resolve skill → resolve targets → enqueue hits → send
    // packets and raise game events. Almost nothing happens here directly; the heavy lifting
    // lives in IDamageCalculator / IHitQueue / IBuffService / IRewardService. This class
    // stays testable because every collaborator is an interface.
    public sealed class BattleService(
        ISkillResolver skillResolver,
        ITargetResolver targetResolver,
        IHitQueue hitQueue,
        IGameEventDispatcher gameEvents,
        ISessionRegistry sessionRegistry,
        IClock clock,
        ICaptureService captureService,
        ICastDelayService castDelayService,
        IBuffService buffService,
        ISkillCastService skillCastService,
        ISkillComboService skillComboService,
        ISummonService summonService,
        IFollowUpSkillService followUpSkills,
        IOnyxDragonService onyxDragonService,
        ISavedLocationService savedLocations,
        IBattleStatsProvider statsProvider,
        EquipmentService.IEquipmentStatsService equipmentStats,
        IRandomProvider random,
        ILogger<BattleService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IBattleService, ISingletonService
    {
        private const long StartCooldownMark = -10;
        private const int RandomTeleportAttempts = 100;

        // Measured over the official captures: the share of damaging hits that broke a magic cast.
        // It falls when the caster far outlevels the monster, which this flat rate does not model.
        private const int HitInterruptsMagicCastChance = 25;

        public async Task<bool> Hit(IAliveEntity origin, IAliveEntity target, HitArguments arguments)
        {
            if (await RefusesFollowUpAsync(origin, arguments))
            {
                return false;
            }

            if (origin is PlayerComponentBundle or MateComponentBundle && CanCast(origin) && !IsStunned(origin)
                && Resolve(origin, arguments) is { SkillVnum: not 0, TargetType: not SkillReach.TargetedSkill and not SkillReach.GroundSkill } supportSkill)
            {
                if (IsLimitedToBasicAttacks(origin, supportSkill))
                {
                    await CancelAsync(origin, arguments.SkillId, CancelPacketType.CancelCast);
                    return false;
                }

                return await CastOnSelfOrAllyAsync(origin, target, supportSkill, arguments.SkillId);
            }

            if (origin is MonsterComponentBundle or NpcComponentBundle && CanCast(origin) && !IsStunned(origin)
                && Resolve(origin, arguments) is { SupportsItsSide: true } ownSkill)
            {
                return await CastOnSelfOrAllyAsync(origin, target, ownSkill, arguments.SkillId);
            }

            if (!CanAttack(origin, target) || IsStunned(origin))
            {
                await CancelAsync(origin, arguments.SkillId, AttackRefusal(origin, target));
                return false;
            }

            var skill = Resolve(origin, arguments);
            if (skill == null || IsLimitedToBasicAttacks(origin, skill))
            {
                await CancelAsync(origin, arguments.SkillId, CancelPacketType.CancelAutoAttack);
                return false;
            }

            if (IsKindDisabled(origin, skill))
            {
                await RefuseDisabledKindAsync(origin, arguments.SkillId);
                return false;
            }

            if (origin is PlayerComponentBundle player && skillComboService.Advance(player, skill.SkillVnum) is { } combo)
            {
                skill = skill with { AttackAnimation = combo.Animation, Effect = combo.Effect };
            }

            // A capture deals no damage: CaptureService sends its own animation and outcome, and a
            // failed attempt still costs the cooldown below.
            if (captureService.IsCaptureSkill(skill))
            {
                if (!await captureService.TryCaptureAsync(origin, target, skill))
                {
                    return false;
                }

                ScheduleCooldownReset(origin, skill);
                await StartCooldownAsync(origin, skill);
                return true;
            }

            skill = skill with { AmbushDamage = AmbushDamage(origin, skill), FromHiding = IsHidden(origin) };
            var windUp = await CastAsync(origin, target, skill);
            if (windUp != WindUp.Ready)
            {
                await RefuseCastAsync(origin, arguments.SkillId, windUp, AttackRefusal(origin, target));
                return false;
            }

            await TeleportRandomlyAsync(origin, skill);

            await RevealAsync(origin);
            await RevealHiddenAroundAsync(origin, skill);
            await summonService.SummonAlliesAsync(origin);
            skill = await SpendChargeAsync(origin, skill);
            if (origin is MonsterComponentBundle && StrikesAroundItsCaster(skill) && origin.MapInstance is { } ownMap)
            {
                await StrikeAroundAsync(origin, ownMap, skill);
                return true;
            }

            var targets = targetResolver.Resolve(origin, target, skill);
            var explosion = PrepareExplosion(origin, skill);
            if (skill.HitsSeveral && arguments.ListedTargets is { Count: > 0 } listed)
            {
                targets = targets
                    .Concat(listed.Where(t => CanAttack(origin, t) && ReferenceEquals(t.MapInstance, origin.MapInstance)))
                    .DistinctBy(t => (t.VisualType, t.VisualId))
                    .ToList();
            }
            else if (skill.SplashesAroundTarget && target.MapInstance is { } targetMap)
            {
                // The client sends no target list for a splash around the target, so the server finds what it reaches.
                targets = targets
                    .Concat(targetResolver.ResolveArea(origin, targetMap, target.PositionX, target.PositionY, skill))
                    .DistinctBy(t => (t.VisualType, t.VisualId))
                    .ToList();
            }

            // Primary target is always first; we pass IsPrimaryTarget so the queue /
            // packet layer can treat the main hit specially (big animation, SkillEffect).
            for (var i = 0; i < targets.Count; i++)
            {
                await TryProcessHitAsync(origin, targets[i], skill, i == 0, i == 0 ? StrikeOn(origin, skill) : HitPresentation.Direct);
            }

            if (targets.Count == 1 && !skill.HitsSeveral)
            {
                foreach (var bystander in SurroundingTargets(origin, target, skill))
                {
                    await TryProcessHitAsync(origin, bystander, skill, false, HitPresentation.Area);
                }
            }

            if (origin is PlayerComponentBundle caster && skill.BCards.Any(b => b.Effect() == BCardEffect.FalconSkillFalconFollowing))
            {
                caster.SendFalconAfter(target);
            }

            await ExplodeAsync(origin, explosion);
            await FinishCastAsync(origin, skill);
            return true;
        }

        // Type 43 subtype 4 on the skill or on the caster counts only while the caster is still hidden.
        private int AmbushDamage(IAliveEntity origin, SkillInfo skill)
        {
            if (!IsHidden(origin))
            {
                return 0;
            }

            return statsProvider.GetStats(origin).AmbushDamage + skill.BCards
                .Where(card => card.Effect() == BCardEffect.LightAndShadowAdditionalDamageWhenHidden)
                .Sum(card => BattleStatsProvider.ScaleByLevel(card, origin.Level));
        }

        private bool IsHidden(IAliveEntity origin) =>
            buffService.HasEffect(origin, BCardEffect.SpecialActionsHide)
            || buffService.HasEffect(origin, BCardEffect.FalconSkillHide);

        private async Task RevealAsync(IAliveEntity origin)
        {
            await buffService.RemoveEffectAsync(origin, BCardEffect.SpecialActionsHide);
            await buffService.RemoveEffectAsync(origin, BCardEffect.FalconSkillHide);
        }

        // Type 88 subtype 41 on a cast skill: hidden enemies within its range are revealed.
        private async Task RevealHiddenAroundAsync(IAliveEntity origin, SkillInfo skill)
        {
            var range = skill.BCards.Where(card => card.Effect() == BCardEffect.RevealsHiddenEnemy)
                .Select(card => card.FirstData).DefaultIfEmpty(0).Max();
            if (range <= 0 || origin.MapInstance is not { } map)
            {
                return;
            }

            foreach (var enemy in targetResolver.ResolveAround(origin, map, range).Where(IsHidden))
            {
                await RevealAsync(enemy);
            }
        }

        // Type 29 subtype 2, on the attacker or on the skill it casts: the attacker blows up, and
        // every enemy within the radius takes the card's damage as it is. Who is caught is settled
        // when the cast lands, before its hits push anyone out of the radius.
        private Explosion? PrepareExplosion(IAliveEntity origin, SkillInfo skill)
        {
            var stats = statsProvider.GetStats(origin);
            var skillCards = skill.BCards
                .Where(card => card.Effect() == BCardEffect.SpecialDamageAndExplosionsExplosionCauses)
                .ToList();
            var radius = skillCards.Select(card => (int)card.FirstData).Append(stats.ExplosionRadius).Max();
            var damage = stats.ExplosionDamage + skillCards.Sum(card => card.SecondData);
            if (radius <= 0 || damage <= 0 || origin.MapInstance is not { } map)
            {
                return null;
            }

            var blast = skill with
            {
                TargetRange = (byte)Math.Min(radius, byte.MaxValue),
                FixedDamage = damage,
                BCards = [],
                ChargeBCards = null,
            };
            var victims = targetResolver.ResolveArea(origin, map, origin.PositionX, origin.PositionY, blast)
                .Where(victim => !(victim.VisualType == origin.VisualType && victim.VisualId == origin.VisualId))
                .Where(victim => !(origin is MonsterComponentBundle && victim is MonsterComponentBundle))
                .ToList();
            return new Explosion(blast, victims);
        }

        private async Task ExplodeAsync(IAliveEntity origin, Explosion? explosion)
        {
            if (explosion is not { } blast)
            {
                return;
            }

            // The cast's own hits can have changed who may still be hit, though not who stood in the radius.
            foreach (var victim in blast.Victims.Where(victim => CanAttack(origin, victim)))
            {
                await TryProcessHitAsync(origin, victim, blast.Skill, false, HitPresentation.Area);
            }
        }

        private sealed record Explosion(SkillInfo Skill, IReadOnlyList<IAliveEntity> Victims);

        // Type 29 subtype 3: a lucky single-target hit also lands on everyone around the target.
        private IReadOnlyList<IAliveEntity> SurroundingTargets(IAliveEntity origin, IAliveEntity target, SkillInfo skill)
        {
            var stats = statsProvider.GetStats(origin);
            if (stats.SurroundingDamageChance <= 0 || stats.SurroundingDamageRadius <= 0 || target.MapInstance is not { } map
                || random.Next(0, 100) >= stats.SurroundingDamageChance)
            {
                return [];
            }

            return targetResolver
                .ResolveArea(origin, map, target.PositionX, target.PositionY, skill with { TargetRange = (byte)stats.SurroundingDamageRadius })
                .Where(e => !(e.VisualType == target.VisualType && e.VisualId == target.VisualId))
                .Where(e => !(e.VisualType == origin.VisualType && e.VisualId == origin.VisualId))
                .ToList();
        }

        public async Task<bool> HitArea(IAliveEntity origin, short mapX, short mapY, HitArguments arguments)
        {
            if (await RefusesFollowUpAsync(origin, arguments))
            {
                return false;
            }

            var mapInstance = origin.MapInstance;
            var skill = CanCast(origin) && !IsStunned(origin) && mapInstance != null ? Resolve(origin, arguments) : null;
            if (skill != null && IsKindDisabled(origin, skill))
            {
                await RefuseDisabledKindAsync(origin, arguments.SkillId);
                return false;
            }

            if (mapInstance == null || skill == null || IsLimitedToBasicAttacks(origin, skill) || !(skill.HitsSeveral || skill.TargetType == SkillReach.GroundSkill) || captureService.IsCaptureSkill(skill))
            {
                await CancelAsync(origin, arguments.SkillId, CancelPacketType.CancelAutoAttack);
                return false;
            }

            skill = skill with { AmbushDamage = AmbushDamage(origin, skill), FromHiding = IsHidden(origin) };
            var windUp = await CastAsync(origin, null, skill);
            if (windUp != WindUp.Ready)
            {
                await RefuseCastAsync(origin, arguments.SkillId, windUp, CancelPacketType.CancelAutoAttack);
                return false;
            }

            await RevealAsync(origin);
            await RevealHiddenAroundAsync(origin, skill);
            skill = await SpendChargeAsync(origin, skill);
            await summonService.DropMeteoritesAsync(origin, skill.SkillVnum, skill.BCards, mapX, mapY);

            if (skill.BCards.Any(b => b.Effect() == BCardEffect.FairyXpIncreaseTeleportToLocation)
                && mapInstance.Map.IsWalkable(mapX, mapY))
            {
                await origin.TeleportAsync(mapX, mapY);
            }

            await mapInstance.SendPacketAsync(new BsPacket
            {
                VisualType = origin.VisualType,
                VisualId = origin.VisualId,
                MapX = mapX,
                MapY = mapY,
                SkillVnum = skill.SkillVnum,
                SkillCooldown = skill.Cooldown,
                AttackAnimation = skill.AttackAnimation,
                SkillEffect = skill.Effect
            });
            var presentation = new HitPresentation(mapX, mapY, true);
            var targets = targetResolver.ResolveArea(origin, mapInstance, mapX, mapY, skill);
            var explosion = PrepareExplosion(origin, skill);
            for (var i = 0; i < targets.Count; i++)
            {
                await TryProcessHitAsync(origin, targets[i], skill, i == 0, presentation);
            }

            await ExplodeAsync(origin, explosion);
            await FinishCastAsync(origin, skill);
            return true;
        }

        // A falling meteorite: no cast time, it marks itself, then every enemy around it takes the blow.
        public async Task<bool> StrikeAroundItselfAsync(IAliveEntity origin, HitArguments arguments)
        {
            if (origin.MapInstance is not { } mapInstance || !CanCast(origin) || Resolve(origin, arguments) is not { } skill)
            {
                return false;
            }

            await StrikeAroundAsync(origin, mapInstance, skill);
            return true;
        }

        // A skill a monster casts on itself is shown on the monster, then lands on every enemy within its area of
        // where the monster stands. Whoever the monster was fighting is struck only when caught in that area.
        private async Task StrikeAroundAsync(IAliveEntity origin, MapInstance mapInstance, SkillInfo skill)
        {
            await mapInstance.SendPacketAsync(new SuPacket
            {
                VisualType = origin.VisualType,
                VisualId = origin.VisualId,
                TargetVisualType = origin.VisualType,
                TargetId = origin.VisualId,
                SkillVnum = skill.SkillVnum,
                SkillCooldown = skill.Cooldown,
                AttackAnimation = skill.AttackAnimation,
                SkillEffect = skill.Effect,
                TargetIsAlive = true,
                HpPercentage = origin.MaxHp > 0 ? (byte)(origin.Hp * 100 / origin.MaxHp) : (byte)0,
                Damage = 0,
                HitMode = SuPacketHitMode.NoDamageFail,
                TargetCurrentHp = origin.Hp,
                TargetMaxHp = origin.MaxHp,
            });
            IReadOnlyList<IAliveEntity> targets = skill.TargetRange > 0
                ? targetResolver.ResolveArea(origin, mapInstance, origin.PositionX, origin.PositionY, skill)
                : [];
            for (var i = 0; i < targets.Count; i++)
            {
                await TryProcessHitAsync(origin, targets[i], skill, i == 0, HitPresentation.Area);
            }

            await FinishCastAsync(origin, skill);
        }

        // A monster's own skill lands on itself and on whoever stands in its area, never on the
        // one it was looking at; with a single hit and an area it is still a blow at that one.
        private static bool StrikesAroundItsCaster(SkillInfo skill) =>
            skill.SkillVnum != 0 && skill.TargetType == SkillReach.SelfSkill
            && (skill.HitType != TargetHitType.SingleTargetHit || skill.TargetRange == 0);

        // A skill aimed at the caster or a friendly player: a buff for them, a buff for everyone
        // around, or a blow to every enemy around the caster, by its hit type.
        private async Task<bool> CastOnSelfOrAllyAsync(IAliveEntity origin, IAliveEntity target, SkillInfo skill, long castId)
        {
            var mapInstance = origin.MapInstance;
            var storedSkill = skill;
            var isReturn = savedLocations.IsReturn(origin, skill);
            if (isReturn)
            {
                skill = savedLocations.PrepareReturn(skill);
            }

            var recipient = skill.TargetType == SkillReach.AllySkill ? target : origin;
            var aroundCaster = skill.TargetType == SkillReach.SelfSkill && skill.HitType == TargetHitType.SingleTargetHitCombo;
            if (aroundCaster)
            {
                skill = skill with { AmbushDamage = AmbushDamage(origin, skill), FromHiding = IsHidden(origin) };
            }

            if (mapInstance == null || !recipient.IsAlive || !ReferenceEquals(recipient.MapInstance, mapInstance)
                || !ReferenceEquals(recipient, origin) && CanAttack(origin, recipient))
            {
                await CancelAsync(origin, castId, CancelPacketType.CancelAutoAttack);
                return false;
            }

            var windUp = await CastAsync(origin, null, skill);
            if (windUp != WindUp.Ready)
            {
                await RefuseCastAsync(origin, castId, windUp, CancelPacketType.CancelAutoAttack);
                return false;
            }

            await TeleportRandomlyAsync(origin, skill);

            await mapInstance.SendPacketAsync(new SuPacket
            {
                VisualType = origin.VisualType,
                VisualId = origin.VisualId,
                TargetVisualType = recipient.VisualType,
                TargetId = recipient.VisualId,
                SkillVnum = skill.SkillVnum,
                SkillCooldown = skill.Cooldown,
                AttackAnimation = skill.AttackAnimation,
                SkillEffect = skill.Effect,
                TargetIsAlive = true,
                HpPercentage = recipient.MaxHp > 0 ? (byte)(recipient.Hp * 100 / recipient.MaxHp) : (byte)0,
                Damage = 0,
                HitMode = aroundCaster ? SuPacketHitMode.NoDamageFail : SuPacketHitMode.NoDamageSuccess,
                TargetCurrentHp = recipient.Hp,
                TargetMaxHp = recipient.MaxHp,
            });

            if (aroundCaster)
            {
                await RevealAsync(origin);
                await RevealHiddenAroundAsync(origin, skill);
                await summonService.SummonAlliesAsync(origin);
                skill = await SpendChargeAsync(origin, skill);
                var targets = targetResolver.ResolveArea(origin, mapInstance, origin.PositionX, origin.PositionY, skill);
                for (var i = 0; i < targets.Count; i++)
                {
                    await TryProcessHitAsync(origin, targets[i], skill, i == 0, HitPresentation.Area);
                }
            }
            else if (skill.IsCharge && origin is PlayerComponentBundle charger)
            {
                charger.ChargeBCards = skill.BCards;
                await SendChargeAsync(charger, ChargeValue(skill.BCards, charger.Level));
            }
            else
            {
                var recipients = skill.TargetType == SkillReach.SelfSkill && skill.HitType == TargetHitType.SingleAoeTargetHit
                    ? FriendliesAround(origin, mapInstance, skill.TargetRange)
                    : skill.SupportsTeam
                        ? Team(origin, mapInstance)
                        : new[] { recipient };
                foreach (var friendly in recipients)
                {
                    if (!ReferenceEquals(friendly, recipient))
                    {
                        await mapInstance.SendPacketAsync(new SuPacket
                        {
                            VisualType = origin.VisualType,
                            VisualId = origin.VisualId,
                            TargetVisualType = friendly.VisualType,
                            TargetId = friendly.VisualId,
                            SkillVnum = skill.SkillVnum,
                            SkillCooldown = skill.Cooldown,
                            AttackAnimation = skill.AttackAnimation,
                            SkillEffect = skill.Effect,
                            TargetIsAlive = true,
                            HpPercentage = friendly.MaxHp > 0 ? (byte)(friendly.Hp * 100 / friendly.MaxHp) : (byte)0,
                            HitMode = SuPacketHitMode.AttackedInAoe,
                            TargetCurrentHp = friendly.Hp,
                            TargetMaxHp = friendly.MaxHp,
                        });
                    }

                    await buffService.InflictCardsAsync(friendly, origin, skill.BCards);

                    if (friendly is MateComponentBundle)
                    {
                        await SendTargetStatAsync(friendly);
                    }
                }
            }

            await TeleportForwardAsync(origin, mapInstance, skill);
            await savedLocations.FinishAsync(origin, mapInstance, storedSkill, isReturn);
            await FinishCastAsync(origin, skill);
            return true;
        }

        // Type 30 subtype 2, "Teleports you within a radius of %s fields": the caster jumps that far the way it
        // faces, a diagonal cell counting as √2 fields, and lands on the farthest walkable cell of the line.
        private static async Task TeleportForwardAsync(IAliveEntity origin, MapInstance mapInstance, SkillInfo skill)
        {
            var radius = skill.BCards.FirstOrDefault(b => b.Effect() == BCardEffect.SpecialEffects2TeleportInRadius)?.FirstData ?? 0;
            var (stepX, stepY) = Facing.Step(origin.Direction);
            var cells = stepX != 0 && stepY != 0 ? (int)Math.Round(radius / Math.Sqrt(2)) : radius;
            for (var n = cells; n > 0; n--)
            {
                var x = (short)(origin.PositionX + stepX * n);
                var y = (short)(origin.PositionY + stepY * n);
                if (mapInstance.Map.IsWalkable(x, y))
                {
                    await origin.TeleportAsync(x, y);
                    return;
                }
            }
        }

        // Every blow of the next attack carries the charge, whether it lands or not.
        private static async Task<SkillInfo> SpendChargeAsync(IAliveEntity origin, SkillInfo skill)
        {
            if (skill.Kind == SkillKind.Debuff || origin is not PlayerComponentBundle { ChargeBCards: { } charge } player)
            {
                return skill;
            }

            player.ChargeBCards = null;
            await SendChargeAsync(player, 0);
            return skill with { ChargeBCards = charge };
        }

        // A trace shows a level 92 character holding a charge of 2724, far above any charge skill's
        // own bonus, so the live value may be worked out some other way.
        private static int ChargeValue(IReadOnlyList<BCardDto> cards, int level) => cards
            .Where(card => card.Type == BCardType.CardType.AttackPower)
            .Sum(card => BattleStatsProvider.ScaleByLevel(card, level));

        // A charge is drawn as card 0, its value given both as the charge and as the duration.
        private static Task SendChargeAsync(PlayerComponentBundle player, int value) =>
            player.MapInstance?.SendPacketAsync(new BfPacket
            {
                VisualType = player.VisualType,
                VisualId = player.VisualId,
                Buff = new BfPacket.BuffElementSubPacket { ChargeValue = value, BuffId = 0, Duration = value },
                BuffLevel = player.Level,
            }) ?? Task.CompletedTask;

        // The caster, the friendly players around it and the pets and partners those players have out.
        private static bool SameFaction(IAliveEntity a, IAliveEntity b) =>
            (a as MonsterComponentBundle?)?.Faction == (b as MonsterComponentBundle?)?.Faction
            && a.FightsForPlayers() == b.FightsForPlayers();

        private IReadOnlyList<IAliveEntity> Team(IAliveEntity origin, MapInstance mapInstance)
        {
            var team = new List<IAliveEntity> { origin };
            var leader = origin switch
            {
                PlayerComponentBundle player => player,
                MateComponentBundle mate => mate.Owner(sessionRegistry),
                _ => null,
            };
            if (leader is not { } owner)
            {
                return team;
            }

            bool Joins(IAliveEntity member) =>
                member.IsAlive && ReferenceEquals(member.MapInstance, mapInstance)
                && !(member.VisualType == origin.VisualType && member.VisualId == origin.VisualId);

            if (Joins(owner))
            {
                team.Add(owner);
            }

            team.AddRange(owner.Mates.Values.Select(m => m.Entity).OfType<IAliveEntity>().Where(Joins));
            return team;
        }

        private IReadOnlyList<IAliveEntity> FriendliesAround(IAliveEntity origin, MapInstance mapInstance, short range)
        {
            bool InRange(IAliveEntity entity) =>
                Math.Abs(entity.PositionX - origin.PositionX) <= range && Math.Abs(entity.PositionY - origin.PositionY) <= range;

            var friendlies = new List<IAliveEntity> { origin };
            if (origin is MonsterComponentBundle or NpcComponentBundle)
            {
                IEnumerable<IAliveEntity> side = origin is MonsterComponentBundle
                    ? mapInstance.EnumerateMonsters().Select(m => (IAliveEntity)m)
                    : mapInstance.EnumerateNpcs().Select(n => (IAliveEntity)n);
                friendlies.AddRange(side.Where(e => e.IsAlive && e.VisualId != origin.VisualId && InRange(e)
                    && SameFaction(origin, e)));
                return friendlies;
            }
            foreach (var session in sessionRegistry.GetClientSessionsByMapInstance(mapInstance.MapInstanceId))
            {
                if (!session.HasPlayerEntity) continue;
                var player = session.Character;
                var isCaster = player.VisualId == origin.VisualId && origin is PlayerComponentBundle;
                if (!isCaster && (!player.IsAlive || CanAttack(origin, player))) continue;
                if (!isCaster && InRange(player))
                {
                    friendlies.Add(player);
                }

                foreach (var mate in player.Mates.Values)
                {
                    if (mate.Entity is { IsAlive: true } entity && ReferenceEquals(entity.MapInstance, mapInstance) && InRange(entity))
                    {
                        friendlies.Add(entity);
                    }
                }
            }

            return friendlies;
        }

        private async Task TryProcessHitAsync(IAliveEntity origin, IAliveEntity target, SkillInfo skill, bool isPrimary,
            HitPresentation presentation)
        {
            try
            {
                await ProcessHitAsync(origin, target, skill, isPrimary, presentation);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, logLanguage[LogLanguageKey.HIT_PROCESSING_FAILED], origin.VisualId, target.VisualId);
                NosCoreMetrics.RecordFailure(FailureBoundary.Hit);
            }
        }

        // A hit from outside any map's work holds the target's map until its event is raised, as one
        // from the map's own work does, so the steps a hit runs follow the order the hits landed in.
        private async Task ProcessHitAsync(IAliveEntity origin, IAliveEntity target, SkillInfo skill, bool isPrimary,
            HitPresentation presentation)
        {
            if (MapExecutor.IsInsideAny || target.MapInstance is not { } map)
            {
                await ProcessHitOnMapAsync(origin, target, skill, isPrimary, presentation);
                return;
            }

            try
            {
                await map.Executor.RunAsync(() => ProcessHitOnMapAsync(origin, target, skill, isPrimary, presentation));
            }
            catch (ObjectDisposedException) when (map.Executor.IsClosed)
            {
            }
        }

        private async Task ProcessHitOnMapAsync(IAliveEntity origin, IAliveEntity target, SkillInfo skill, bool isPrimary,
            HitPresentation presentation)
        {
            var request = new HitRequest(
                Origin: origin,
                Target: target,
                Skill: skill,
                IsPrimaryTarget: isPrimary,
                Completion: new TaskCompletionSource<HitOutcome>(TaskCreationOptions.RunContinuationsAsynchronously),
                Cancellation: CancellationToken.None);

            var outcome = await hitQueue.EnqueueAsync(request);
            if (outcome.Status == HitStatus.Cancelled)
            {
                return;
            }

            // stat goes to the target before su: the client paints the damage number first and
            // re-reads its cached HP for the bar, so a stat arriving later leaves the bar frozen.
            TryInterruptWindUp(origin, target, skill, outcome);
            await SendTargetStatAsync(target);
            await BroadcastHitAsync(origin, target, skill, outcome, presentation);
            if (outcome.OnyxDamage > 0)
            {
                await onyxDragonService.StrikeAsync(origin, target, skill, outcome.OnyxDamage);
            }

            await BroadcastTargetInfoAsync(target);
            await gameEvents.RaiseAsync(new EntityDamagedEvent(origin, target, outcome.Damage, outcome.Killed, outcome.HpLeft, outcome.HpBefore));

            if (outcome.Killed)
            {
                if (target.MapInstance != null && target.VisualType == VisualType.Player)
                {
                    await target.MapInstance.SendPacketAsync(new DiePacket
                    {
                        VisualType = target.VisualType,
                        VisualId = target.VisualId,
                        TargetVisualType = origin.VisualType,
                        TargetId = origin.VisualId,
                    });
                }
                await gameEvents.RaiseAsync(new EntityDiedEvent(target, origin));
                return;
            }

            if (isPrimary && skill.CastId == 0 && skill.DamagePercent == 100 && outcome.Status == HitStatus.Landed
                && statsProvider.GetStats(origin) is { SecondBasicAttackChance: > 0 } stats
                && random.Next(0, 100) < stats.SecondBasicAttackChance)
            {
                await ProcessHitOnMapAsync(origin, target, skill with { DamagePercent = stats.SecondBasicAttackPercent }, true, presentation);
            }
        }

        // The target's own HP/MP bars read off `stat`, which goes to the target alone before the su
        // goes to the map, so the bar settles before the damage animates.
        private Task SendTargetStatAsync(IAliveEntity target)
        {
            switch (target)
            {
                case PlayerComponentBundle player:
                    return player.SendPacketAsync(player.GenerateStat());
                case MateComponentBundle mate when mate.Owner(sessionRegistry) is { } owner:
                    return owner.SendPacketAsync(mate.Mate.GeneratePst());
                default:
                    return Task.CompletedTask;
            }
        }

        // StPacket broadcast — the selected-target portrait at the top of every
        // client's screen reads off `st`. SuPacket's HpPercentage animates the damage
        // floater but doesn't reliably update the target portrait for monsters (the
        // bar stays at 100/100 until the player re-selects). Broadcasting `st` after
        // the hit keeps every spectator who has this target selected in sync.
        private static Task BroadcastTargetInfoAsync(IAliveEntity target)
        {
            if (target.MapInstance == null) return Task.CompletedTask;
            return target.MapInstance.SendPacketAsync(target.GenerateStatInfo());
        }

        private static Task BroadcastHitAsync(IAliveEntity origin, IAliveEntity target, SkillInfo skill, HitOutcome outcome,
            HitPresentation presentation)
        {
            if (target.MapInstance == null)
            {
                return Task.CompletedTask;
            }

            var packet = new SuPacket
            {
                VisualType = origin.VisualType,
                VisualId = origin.VisualId,
                TargetVisualType = target.VisualType,
                TargetId = target.VisualId,
                SkillVnum = skill.SkillVnum,
                SkillCooldown = skill.Cooldown,
                AttackAnimation = skill.AttackAnimation,
                SkillEffect = skill.Effect,
                PositionX = presentation.X,
                PositionY = presentation.Y,
                TargetIsAlive = target.IsAlive,
                HpPercentage = target.MaxHp > 0 ? (byte)(target.Hp * 100 / target.MaxHp) : (byte)0,
                Damage = (uint)outcome.Damage,
                HitMode = presentation.InArea ? InArea(outcome.HitMode) : outcome.HitMode,
                TargetCurrentHp = target.Hp,
                TargetMaxHp = target.MaxHp,
            };
            return target.MapInstance.SendPacketAsync(packet);
        }

        // A blow from a ground skill is drawn as caught in the area, so the client plays it at the
        // cast cell rather than as a strike from the caster.
        private static SuPacketHitMode InArea(SuPacketHitMode hitMode) => hitMode switch
        {
            SuPacketHitMode.SuccessAttack => SuPacketHitMode.AttackedInAoe,
            SuPacketHitMode.CriticalAttack => SuPacketHitMode.AttackedInAoeCrit,
            SuPacketHitMode.Miss => SuPacketHitMode.MissAoe,
            _ => hitMode,
        };

        // A dash names the cell its caster lands on. The caster is not moved, so that is where it stands.
        private static HitPresentation StrikeOn(IAliveEntity origin, SkillInfo skill) =>
            skill.IsDash ? new HitPresentation(origin.PositionX, origin.PositionY, false) : HitPresentation.Direct;

        // The cell su names, if any, and whether the blow is drawn as caught in an area.
        private readonly record struct HitPresentation(short X, short Y, bool InArea)
        {
            public static HitPresentation Direct => new(0, 0, false);

            public static HitPresentation Area => new(0, 0, true);
        }

        // The client sends the skill as soon as it is used and leaves the wind-up to the server:
        // ct starts the cast animation, and the hit resolves once the cast time has passed and
        // both sides can still fight.
        private SkillInfo? Resolve(IAliveEntity origin, HitArguments arguments) =>
            arguments.Skill is { } skill ? skillResolver.Describe(skill, arguments.PartnerSkillRank)
            : arguments.BasicAttack ? skillResolver.ResolveBasic(origin)
            : skillResolver.Resolve(origin, arguments.SkillId);

        private const short NoCastShown = -1;

        // A cast at a cell is always announced with ct_n, cast time or not. A player's cast at an
        // entity only needs ct when there is a wind-up to show; a monster, NPC or mate announces
        // every attack, a basic one with no cast animation or effect.
        private async Task<WindUp> CastAsync(IAliveEntity origin, IAliveEntity? target, SkillInfo skill)
        {
            var map = origin.MapInstance;
            if (map != null && (origin as MonsterComponentBundle?)?.SkillSound(skill.SkillVnum, atBlow: false) is { } castSound)
            {
                await map.SendPacketAsync(castSound);
            }

            if (target == null && map != null)
            {
                await map.SendPacketAsync(new CtNPacket
                {
                    VisualType = origin.VisualType,
                    VisualId = origin.VisualId,
                    TargetVisualType = origin.VisualType,
                    CastAnimationId = skill.CastAnimation,
                    CastEffect = skill.CastEffect,
                    SkillId = skill.SkillVnum
                });
            }

            if (target != null && map != null && (skill.CastTime > 0 || origin is INonPlayableEntity))
            {
                var basic = skill.SkillVnum == 0;
                await map.SendPacketAsync(new CtPacket
                {
                    VisualType = origin.VisualType,
                    VisualId = origin.VisualId,
                    TargetVisualType = target.VisualType,
                    TargetId = target.VisualId,
                    CastAnimationId = basic ? NoCastShown : skill.CastAnimation,
                    CastEffect = basic ? NoCastShown : skill.CastEffect,
                    SkillId = skill.SkillVnum
                });
            }

            if (skill.CastTime <= 0)
            {
                return WindUp.Ready;
            }

            var castTime = CastTimes.Of(origin, skill.CastTime);
            var caster = origin as PlayerComponentBundle?;
            if (caster is { } winding)
            {
                winding.CastEndsAt = clock.GetCurrentInstant().Plus(castTime);
                winding.MagicWindUp = DamageCalculator.KindOf(skill, winding.Class) == AttackKind.Magical;
                winding.WindUpInterrupted = false;
            }

            await castDelayService.WaitAsync(castTime);
            if (caster is { } wound)
            {
                var interrupted = wound.WindUpInterrupted;
                wound.MagicWindUp = false;
                wound.WindUpInterrupted = false;
                if (interrupted)
                {
                    return WindUp.Interrupted;
                }
            }

            if (!ReferenceEquals(origin.MapInstance, map) || IsStunned(origin)
                || !(target == null ? CanCast(origin) : CanAttack(origin, target) && ReferenceEquals(target.MapInstance, map)))
            {
                return WindUp.Refused;
            }

            if (map != null && (origin as MonsterComponentBundle?)?.SkillSound(skill.SkillVnum, atBlow: true) is { } blowSound)
            {
                await map.SendPacketAsync(blowSound);
            }

            return WindUp.Ready;
        }

        private static async Task RefuseCastAsync(IAliveEntity origin, long castId, WindUp windUp, CancelPacketType refusal)
        {
            if (windUp == WindUp.Interrupted && origin is PlayerComponentBundle player)
            {
                await player.SendPacketAsync(player.GenerateSayi(SayColorType.Red, Game18NConstString.SkillInterrupted));
                refusal = CancelPacketType.CancelCast;
            }

            await CancelAsync(origin, castId, refusal);
        }

        // Only a melee or ranged blow from a monster that does damage breaks a magic wind-up.
        private void TryInterruptWindUp(IAliveEntity origin, IAliveEntity target, SkillInfo skill, HitOutcome outcome)
        {
            if (target is PlayerComponentBundle { MagicWindUp: true, WindUpInterrupted: false } player
                && origin is MonsterComponentBundle
                && outcome is { Status: HitStatus.Landed, Damage: > 0 }
                && DamageCalculator.KindOf(skill, CharacterClassType.Adventurer) != AttackKind.Magical
                && !equipmentStats.Resolve(player).UninterruptedCasting
                && random.RollsPercent(HitInterruptsMagicCastChance))
            {
                player.WindUpInterrupted = true;
            }
        }

        private enum WindUp
        {
            Ready,
            Refused,
            Interrupted,
        }

        // After the hits, so a cast never lands on the adds it calls.
        // 126/11 on a partner's skill: the card goes on the partner and on its owner too.
        private Task ShareWithOwnerAsync(IAliveEntity origin, SkillInfo skill)
        {
            if (origin is not MateComponentBundle mate
                || mate.Owner(sessionRegistry) is not { } owner)
            {
                return Task.CompletedTask;
            }

            var shared = skill.BCards.Where(b => b.Effect() == BCardEffect.TriggerOnSelfAndOwnerChance).ToList();
            return shared.Count == 0 ? Task.CompletedTask : buffService.InflictCasterCardsAsync(owner, shared);
        }

        private async Task FinishCastAsync(IAliveEntity origin, SkillInfo skill)
        {
            await buffService.InflictCasterCardsAsync(origin, skill.BCards);
            await ShareWithOwnerAsync(origin, skill);
            await summonService.SummonAsync(origin, skill.BCards);
            await summonService.SetTrapsAsync(origin, skill.BCards);
            await summonService.PlantMinesAsync(origin, skill.BCards);
            if (origin is PlayerComponentBundle player)
            {
                await followUpSkills.OfferAsync(player, skill);
            }

            ScheduleCooldownReset(origin, skill);
            await DisappearAfterHittingAsync(origin);
        }

        // Type 46 subtype 1, "Teleport to a random place on the map": the caster lands on any walkable cell
        // as the cast goes off, so its skill already plays where it landed.
        private async Task TeleportRandomlyAsync(IAliveEntity origin, SkillInfo skill)
        {
            if (skill.BCards.All(b => b.Effect() != BCardEffect.SpecialBehaviourTeleportRandom)
                || origin.MapInstance?.Map.RandomWalkableCell(random, RandomTeleportAttempts) is not { } cell)
            {
                return;
            }

            await origin.TeleportAsync(cell.X, cell.Y);
        }

        // A monster marked to disappear after hitting is gone once its attack is over, shown dying
        // by its own hand. Nobody killed it, so nobody is rewarded for it.
        private async Task DisappearAfterHittingAsync(IAliveEntity origin)
        {
            if (origin is not MonsterComponentBundle { IsAlive: true, NpcMonster.DisappearAfterHitting: true } monster)
            {
                return;
            }

            await summonService.ReturnHpToSummonerAsync(monster);
            await monster.DieByOwnHandAsync(buffService, gameEvents);
        }

        // A capture's su names no skill, so the client starts the cooldown from this line instead.
        private async Task StartCooldownAsync(IAliveEntity origin, SkillInfo skill)
        {
            if (origin is not PlayerComponentBundle character) return;

            var cooldown = skillCastService.Cooldown(character, skill.Cooldown, skill.Type);
            await character.SendPacketAsync(new SkillResetPacket
            {
                CastId = StartCooldownMark,
                Unknown1 = (short)skill.CastId,
                Unknown2 = (short)(cooldown.TotalMilliseconds / 100)
            });
        }

        private void ScheduleCooldownReset(IAliveEntity origin, SkillInfo skill)
        {
            if (origin is not PlayerComponentBundle character) return;

            var readyAt = clock.GetCurrentInstant().Plus(skillCastService.Cooldown(character, skill.Cooldown, skill.Type));
            character.PendingResets[skill.CastId] = readyAt;
        }

        // NoAttack is a state-only gate (locked / sleeping / vehicled); the faction
        // rule below is what decides who's on whose side. Characters and NPCs are
        // allies — players can't kill a shop NPC via a crafted UseSkill packet, and
        // guards never friendly-fire a player — so any ally pairing bails first.
        // Monsters are opposing-faction to both and are free to hit either, apart from
        // a monster summoned to fight beside one of them, which takes its side. Area
        // targets go through this too, so PvP only needs deciding here.
        public static bool CanAttack(IAliveEntity origin, IAliveEntity target)
        {
            if (!CanCast(origin) || !target.IsAlive) return false;
            if (target.NoAttack) return false;
            if (origin is PlayerComponentBundle attacker && target is PlayerComponentBundle defender)
            {
                return Arena.AreOpponents(attacker, defender) || AreTalentArenaOpponents(attacker, defender)
                    || AreRainbowBattleOpponents(attacker, defender) || AreOpponentsOnPvpMap(attacker, defender) || AreAct4Opponents(attacker, defender);
            }
            if (AreAllies(origin, target)) return false;
            return !AreOnTheSameSide(origin, target);
        }

        // Only the two fighters in the ring hit each other, and only once their round has started.
        public static bool AreTalentArenaOpponents(PlayerComponentBundle attacker, PlayerComponentBundle defender)
        {
            return attacker.InTalentArenaRing && defender.InTalentArenaRing
                && attacker.TalentArenaTeam != defender.TalentArenaTeam
                && attacker.MapInstance?.MapInstanceType == MapInstanceType.TalentArenaMapInstance
                && defender.MapInstance?.MapInstanceId == attacker.MapInstance.MapInstanceId;
        }

        public static bool AreRainbowBattleOpponents(PlayerComponentBundle attacker, PlayerComponentBundle defender)
        {
            return attacker.RainbowBattleTeam is { } team && defender.RainbowBattleTeam is { } other && team != other
                && attacker.RainbowBattleThawsAt == null && defender.RainbowBattleThawsAt == null
                && attacker.MapInstance?.MapInstanceType == MapInstanceType.RainbowBattleInstance
                && defender.MapInstance?.MapInstanceId == attacker.MapInstance.MapInstanceId;
        }

        public static bool AreOpponentsOnPvpMap(PlayerComponentBundle attacker, PlayerComponentBundle defender)
        {
            return attacker.CharacterId != defender.CharacterId
                && attacker.MapInstance is { IsPvp: true } mapInstance
                && defender.MapInstance?.MapInstanceId == mapInstance.MapInstanceId
                && !attacker.Group.ContainsKey(new Tuple<VisualType, long>(VisualType.Player, defender.VisualId));
        }

        public static bool AreAct4Opponents(PlayerComponentBundle attacker, PlayerComponentBundle defender)
        {
            return attacker.MapInstance is { IsAct4: true } mapInstance
                && defender.MapInstance?.MapInstanceId == mapInstance.MapInstanceId
                && attacker.Faction != FactionType.Neutral && defender.Faction != FactionType.Neutral
                && attacker.Faction != defender.Faction;
        }

        // A mate that has lost all loyalty no longer fights for its owner.
        private static bool CanCast(IAliveEntity origin) =>
            origin.IsAlive && !origin.NoAttack && origin is not MateComponentBundle { Mate.Loyalty: <= 0 };

        // Type 82 subtypes 51 and 52, "cannot attack for %s sec.", last as long as their card.
        private bool IsStunned(IAliveEntity origin) => buffService.HasEffect(origin, BCardEffect.SpecialAttackNoAttack)
            || buffService.HasEffect(origin, BCardEffect.AngerSkillCannotAttack)
            || buffService.HasEffect(origin, BCardEffect.AngerSkillCannotAttackNegated);

        // Type 1 subtypes 2 to 4 each forbid one kind of attack.
        private bool IsKindDisabled(IAliveEntity origin, SkillInfo skill) =>
            DamageCalculator.KindOf(skill, origin is PlayerComponentBundle player ? player.Class : CharacterClassType.Adventurer) switch
            {
                AttackKind.Melee => buffService.HasEffect(origin, BCardEffect.SpecialAttackMeleeDisabled),
                AttackKind.Ranged => buffService.HasEffect(origin, BCardEffect.SpecialAttackRangedDisabled),
                _ => buffService.HasEffect(origin, BCardEffect.SpecialAttackMagicDisabled),
            };

        // Type 82 subtype 41 leaves monsters alone; subtype 42 holds for anyone. Type 18 subtype 4
        // makes every skill cast fail, magic included, whichever its sign.
        private bool IsLimitedToBasicAttacks(IAliveEntity origin, SkillInfo skill) =>
            skill.CastId != 0
            && ((origin is not MonsterComponentBundle && buffService.HasEffect(origin, BCardEffect.AngerSkillOnlyNormalAttacks))
                || buffService.HasEffect(origin, BCardEffect.AngerSkillOnlyNormalAttacksNegated)
                || buffService.HasEffect(origin, BCardEffect.CastingCastingSkillFailed)
                || buffService.HasEffect(origin, BCardEffect.CastingCastingSkillFailedNegated));

        // A monster of an Act 4 side, its base camp or a guardian, neither fights that side's players
        // and NosMates nor is fought by them.
        public static bool AreOnTheSameSide(IAliveEntity origin, IAliveEntity target) =>
            SidesWith(target, origin) || SidesWith(origin, target);

        private static bool SidesWith(IAliveEntity monster, IAliveEntity other) =>
            monster is MonsterComponentBundle { Faction: not FactionType.Neutral } sided
            && other switch
            {
                PlayerComponentBundle player => player.Faction == sided.Faction,
                MateComponentBundle mate => mate.Faction == sided.Faction,
                _ => false,
            };

        // Two monsters never hurt each other, and neither does a monster's area skill hurt the monster that cast it.
        private static bool AreAllies(IAliveEntity a, IAliveEntity b) => a.FightsForPlayers() == b.FightsForPlayers();

        // A dead target, a stunned caster or an attack aimed at the caster itself only ends the cast;
        // any other refusal also stops the auto attack.
        private CancelPacketType AttackRefusal(IAliveEntity origin, IAliveEntity target) =>
            IsStunned(origin) || !target.IsAlive || (target.VisualType == origin.VisualType && target.VisualId == origin.VisualId)
                ? CancelPacketType.CancelCast
                : CancelPacketType.CancelAutoAttack;

        // A skill handed in by the server itself (the falcon's strike) is not the player's cast.
        private async Task<bool> RefusesFollowUpAsync(IAliveEntity origin, HitArguments arguments)
        {
            if (origin is not PlayerComponentBundle player || arguments.Skill != null
                || !await followUpSkills.RefusesAsync(player, arguments.SkillId))
            {
                return false;
            }

            await CancelAsync(origin, arguments.SkillId, CancelPacketType.CancelAutoAttack);
            return true;
        }

        private static async Task RefuseDisabledKindAsync(IAliveEntity origin, long castId)
        {
            await CancelAsync(origin, castId, CancelPacketType.CancelCast);
            if (origin is PlayerComponentBundle character)
            {
                await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CannotSkillHere));
            }
        }

        private static async Task CancelAsync(IAliveEntity origin, long castId, CancelPacketType type)
        {
            if (origin is PlayerComponentBundle character)
            {
                await character.SendPacketAsync(new CancelPacket { Type = type, TargetId = castId });
            }
        }
    }
}
