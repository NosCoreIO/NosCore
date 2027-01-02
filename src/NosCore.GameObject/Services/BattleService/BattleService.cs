//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using NodaTime;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MovementService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.UI;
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
        IStanceService stances,
        IMeditationService meditation,
        ICardOfferService cardOffers,
        IOnyxDragonService onyxDragonService,
        ISavedLocationService savedLocations,
        IBattleStatsProvider statsProvider,
        EquipmentService.IEquipmentStatsService equipmentStats,
        IRandomProvider random,
        SpecialistGaugeService.ISpecialistGaugeService specialistGauges,
        ISunWolfService sunWolves,
        ISummonedStrikeService summonedStrikes,
        IExplosionService explosions,
        ICastTermsService castTerms,
        ILogger<BattleService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IBattleService, ISingletonService
    {
        private const long StartCooldownMark = -10;
        private const int RandomTeleportAttempts = 100;

        // Measured over the official captures: the share of damaging hits that broke a magic cast.
        // It falls when the caster far outlevels the monster, which this flat rate does not model.
        private const int HitInterruptsMagicCastChance = 25;

        public async Task<bool> Hit(IAliveEntity origin, IAliveEntity target, HitArguments arguments)
        {
            if (await RefusesSkillAsync(origin, arguments))
            {
                return false;
            }

            if (origin is PlayerComponentBundle or MateComponentBundle && Hostility.CanCast(origin) && !IsStunned(origin)
                && Resolve(origin, arguments) is { SkillVnum: not 0 } supportSkill
                && (supportSkill.TargetType is not SkillReach.TargetedSkill and not SkillReach.GroundSkill || supportSkill.SupportsItsTarget))
            {
                if (IsSkillLocked(origin, supportSkill))
                {
                    await CancelAsync(origin, arguments.SkillId, CancelPacketType.CancelCast);
                    return false;
                }

                if (StrikesAroundItsPlayer(supportSkill) && IsKindDisabled(origin, supportSkill))
                {
                    await RefuseDisabledKindAsync(origin, supportSkill);
                    return false;
                }

                return await CastOnSelfOrAllyAsync(origin, target, supportSkill, arguments);
            }

            if (origin is MonsterComponentBundle or NpcComponentBundle && Hostility.CanCast(origin) && !IsStunned(origin)
                && Resolve(origin, arguments) is { SupportsItsSide: true } ownSkill)
            {
                return await CastOnSelfOrAllyAsync(origin, target, ownSkill, arguments);
            }

            if (!Hostility.CanAttack(origin, target) || IsStunned(origin))
            {
                await CancelAsync(origin, arguments.SkillId, AttackRefusal(origin, target));
                return false;
            }

            var skill = Resolve(origin, arguments);
            if (skill == null || IsSkillLocked(origin, skill))
            {
                await CancelAsync(origin, arguments.SkillId, CancelPacketType.CancelAutoAttack);
                return false;
            }

            if (IsKindDisabled(origin, skill))
            {
                await RefuseDisabledKindAsync(origin, skill);
                return false;
            }

            if (origin is PlayerComponentBundle player)
            {
                skill = skillComboService.Advance(player, skill) ?? skill;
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

            skill = skill with { AmbushDamage = AmbushDamage(origin, skill), FromHiding = buffService.IsHidden(origin) };
            var castMap = origin.MapInstance;
            (short X, short Y)? landing = null;
            WindUp windUp;
            if (origin is MonsterComponentBundle { Jumps: { } jumps } jumper && jumps.Contains(skill.SkillVnum))
            {
                landing = (target.PositionX, target.PositionY);
                windUp = await CastInTheAirAsync(jumper, target, skill, landing.Value);
            }
            else
            {
                windUp = await CastAsync(origin, target, skill);
            }

            if (windUp == WindUp.TargetGone)
            {
                await ShowOnItselfAsync(origin, skill, SuPacketHitMode.OutOfRange);
                ScheduleCooldownReset(origin, skill);
                return true;
            }

            if (windUp != WindUp.Ready)
            {
                await RefuseCastAsync(origin, arguments.SkillId, skill, windUp,
                    castMap.EcsWorld.IsAlive(target.Entity) ? AttackRefusal(origin, target) : CancelPacketType.CancelAutoAttack);
                return false;
            }

            Land(origin, arguments);
            await TeleportRandomlyAsync(origin, skill);
            if (landing is { } cell)
            {
                await ((MonsterComponentBundle)origin).TeleportAsync(cell.X, cell.Y);
            }

            skill = await specialistGauges.PrepareStrikeAsync(origin, skill);
            await buffService.RevealAttackerAsync(origin);
            await RevealHiddenAroundAsync(origin, skill);
            await summonService.SummonAlliesAsync(origin);
            skill = await StoredDamage.SpendAsync(buffService, origin, await SkillCharge.SpendAsync(origin, skill));
            if (origin is MonsterComponentBundle && skill.StrikesAroundItsCaster && origin.MapInstance is { } ownMap)
            {
                await StrikeAroundAsync(origin, ownMap, skill);
                return true;
            }

            if (skill.SkillVnum == 0 && await summonService.SummonInsteadOfStrikingAsync(origin))
            {
                await ShowOnItselfAsync(origin, skill);
                await FinishCastAsync(origin, skill);
                return true;
            }

            var targets = targetResolver.Resolve(origin, target, skill);
            if (skill.HitsSeveral && arguments.ListedTargets is { Count: > 0 } listed)
            {
                targets = targets
                    .Concat(listed.Where(t => Hostility.CanAttack(origin, t) && ReferenceEquals(t.MapInstance, origin.MapInstance)))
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

            // Found before the blow lands: a pet it fells is off the map at once.
            var bystanders = targets.Count == 1 && !skill.HitsSeveral ? SurroundingTargets(origin, target, skill) : [];

            // Primary target is always first; we pass IsPrimaryTarget so the queue /
            // packet layer can treat the main hit specially (big animation, SkillEffect).
            await StrikeAllAsync(origin, targets, skill, HitPresentation.StrikeOn(origin, skill), HitPresentation.Area);

            foreach (var bystander in bystanders)
            {
                await TryProcessHitAsync(origin, bystander, skill, false, HitPresentation.Area);
            }

            if (origin is PlayerComponentBundle caster && skill.BCards.Any(b => b.Effect() == BCardEffect.FalconSkillFalconFollowing))
            {
                caster.SendFalconAfter(target);
            }

            await PullTogetherAsync(origin, target, skill);
            await FinishCastAsync(origin, skill, target);
            await summonService.SummonClonesAsync(origin, target, skill.SkillVnum, skill.BCards);
            return true;
        }

        // Type 119 subtype 4: the enemies around the target end up on its cell.
        private async Task PullTogetherAsync(IAliveEntity origin, IAliveEntity target, SkillInfo skill)
        {
            var range = skill.BCards
                .Where(b => b.Effect() is BCardEffect.HeatPointsPullEnemiesOnHighHeating or BCardEffect.HeatPointsPullEnemies)
                .Select(b => b.FirstData).DefaultIfEmpty(0).Max();
            if (range <= 0 || target.MapInstance is not { } map)
            {
                return;
            }

            var pulled = targetResolver.ResolveArea(origin, map, target.PositionX, target.PositionY, skill with { TargetRange = (short)range });
            foreach (var enemy in pulled.Where(e => e.VisualId != target.VisualId || e.VisualType != target.VisualType))
            {
                await SkillMovement.PullToAsync(random, enemy, target.PositionX, target.PositionY,
                    statsProvider.GetStats(enemy).ForcedMovementResistance);
            }
        }

        // Type 43 subtype 4 on the skill or on the caster counts only while the caster is still hidden.
        private int AmbushDamage(IAliveEntity origin, SkillInfo skill)
        {
            if (!buffService.IsHidden(origin))
            {
                return 0;
            }

            return statsProvider.GetStats(origin).AmbushDamage + skill.BCards
                .Where(card => card.Effect() == BCardEffect.LightAndShadowAdditionalDamageWhenHidden)
                .Sum(card => BattleStatsProvider.ScaleByLevel(card, origin.Level));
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

            foreach (var enemy in targetResolver.ResolveAround(origin, map, range).Where(buffService.IsHidden))
            {
                await buffService.RevealAsync(enemy);
            }
        }

        // Type 29 subtype 3: a lucky single-target hit also lands on everyone around the target.
        private IReadOnlyList<IAliveEntity> SurroundingTargets(IAliveEntity origin, IAliveEntity target, SkillInfo skill)
        {
            var stats = statsProvider.GetStats(origin);
            if (stats.SurroundingDamageChance <= 0 || stats.SurroundingDamageRadius <= 0 || target.MapInstance is not { } map
                || random.Next(0, 100) >= stats.SurroundingDamageChance)
            {
                return [];
            }

            return Around(origin, target, map, skill with { TargetRange = (byte)stats.SurroundingDamageRadius });
        }

        private List<IAliveEntity> Around(IAliveEntity origin, IAliveEntity target, MapInstance map, SkillInfo skill) =>
            targetResolver.ResolveArea(origin, map, target.PositionX, target.PositionY, skill)
                .Where(e => !(e.VisualType == target.VisualType && e.VisualId == target.VisualId))
                .Where(e => !(e.VisualType == origin.VisualType && e.VisualId == origin.VisualId))
                .ToList();

        public async Task<bool> HitArea(IAliveEntity origin, short mapX, short mapY, HitArguments arguments)
        {
            if (await RefusesSkillAsync(origin, arguments))
            {
                return false;
            }

            var mapInstance = origin.MapInstance;
            var skill = Hostility.CanCast(origin) && !IsStunned(origin) && mapInstance != null ? Resolve(origin, arguments) : null;
            if (skill != null && IsKindDisabled(origin, skill))
            {
                await RefuseDisabledKindAsync(origin, skill);
                return false;
            }

            if (mapInstance == null || skill == null || IsSkillLocked(origin, skill) || !(skill.HitsSeveral || skill.TargetType == SkillReach.GroundSkill) || captureService.IsCaptureSkill(skill))
            {
                await CancelAsync(origin, arguments.SkillId, CancelPacketType.CancelAutoAttack);
                return false;
            }

            skill = skill with { AmbushDamage = AmbushDamage(origin, skill), FromHiding = buffService.IsHidden(origin) };
            var windUp = await CastAsync(origin, null, skill);
            if (windUp != WindUp.Ready)
            {
                await RefuseCastAsync(origin, arguments.SkillId, skill, windUp, CancelPacketType.CancelAutoAttack);
                return false;
            }

            skill = await specialistGauges.PrepareStrikeAsync(origin, skill);
            await buffService.RevealAttackerAsync(origin);
            await RevealHiddenAroundAsync(origin, skill);
            skill = await StoredDamage.SpendAsync(buffService, origin, await SkillCharge.SpendAsync(origin, skill));
            await summonService.DropMeteoritesAsync(origin, skill.SkillVnum, skill.BCards, mapX, mapY);
            await summonService.SetTrapsAsync(origin, skill.BCards, mapX, mapY);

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
            await StrikeAllAsync(origin, targets, skill, presentation, presentation);

            await FinishCastAsync(origin, skill);
            return true;
        }

        // A falling meteorite: no cast time, it marks itself, then every enemy around it takes the blow.
        public async Task<bool> StrikeAroundItselfAsync(IAliveEntity origin, HitArguments arguments)
        {
            if (origin.MapInstance is not { } mapInstance || !Hostility.CanCast(origin) || Resolve(origin, arguments) is not { } skill)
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
            await ShowOnItselfAsync(origin, skill);
            var area = skill.AreaAroundCaster;
            IReadOnlyList<IAliveEntity> targets = area > 0
                ? targetResolver.ResolveArea(origin, mapInstance, origin.PositionX, origin.PositionY, skill with { TargetRange = area })
                : [];
            for (var i = 0; i < targets.Count; i++)
            {
                await TryProcessHitAsync(origin, targets[i], skill, i == 0, HitPresentation.Area);
            }

            await FinishCastAsync(origin, skill);
        }

        private static Task ShowOnItselfAsync(IAliveEntity origin, SkillInfo skill, SuPacketHitMode hitMode = SuPacketHitMode.NoDamageFail) =>
            origin.MapInstance.SendPacketAsync(new SuPacket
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
                HpPercentage = BarPercentages.StruckHp(origin.Hp, origin.MaxHp, true),
                Damage = 0,
                HitMode = hitMode,
                TargetCurrentHp = origin.Hp,
                TargetMaxHp = origin.MaxHp,
            });

        private static bool StrikesAroundItsPlayer(SkillInfo skill) =>
            skill.TargetType == SkillReach.SelfSkill && skill.HitType == TargetHitType.SingleTargetHitCombo;

        // A skill aimed at the caster or a friendly player: a buff for them, a buff for everyone
        // around, or a blow to every enemy around the caster, by its hit type.
        private static void Land(IAliveEntity origin, HitArguments arguments)
        {
            if (arguments.LandingCell is { } cell)
            {
                origin.PlaceAt(cell.X, cell.Y);
            }
        }

        private async Task<bool> CastOnSelfOrAllyAsync(IAliveEntity origin, IAliveEntity target, SkillInfo skill, HitArguments arguments)
        {
            var castId = arguments.SkillId;
            var mapInstance = origin.MapInstance;
            var storedSkill = skill;
            var isReturn = savedLocations.IsReturn(origin, skill);
            if (isReturn)
            {
                skill = savedLocations.PrepareReturn(skill);
            }

            var recipient = skill.TargetType == SkillReach.AllySkill || skill.SupportsItsTarget && origin is PlayerComponentBundle or MateComponentBundle
                ? target
                : origin;
            var aroundCaster = StrikesAroundItsPlayer(skill);
            if (aroundCaster)
            {
                skill = skill with { AmbushDamage = AmbushDamage(origin, skill), FromHiding = buffService.IsHidden(origin) };
            }

            bool CanReceive() => recipient.IsAlive && ReferenceEquals(recipient.MapInstance, mapInstance)
                && (ReferenceEquals(recipient, origin)
                    || targetResolver.CanSupport(origin, recipient));

            if (mapInstance == null || !CanReceive())
            {
                await CancelAsync(origin, castId, CancelPacketType.CancelAutoAttack);
                return false;
            }

            if (await summonService.LightBombAsync(origin, skill) is { } blast)
            {
                await StrikeAroundItselfAsync(blast.Bomb, new HitArguments { Skill = blast.Strike });
                ScheduleCooldownReset(origin, skill);
                return true;
            }

            var windUp = await CastAsync(origin, null, skill);
            if (windUp != WindUp.Ready || !CanReceive())
            {
                await RefuseCastAsync(origin, castId, skill, windUp, CancelPacketType.CancelAutoAttack);
                return false;
            }

            Land(origin, arguments);
            skill = await specialistGauges.PrepareStrikeAsync(origin, skill, recipient);
            await TeleportRandomlyAsync(origin, skill);

            var line = HitPresentation.StrikeOn(origin, skill);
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
                PositionX = line.X,
                PositionY = line.Y,
                TargetIsAlive = true,
                HpPercentage = BarPercentages.StruckHp(recipient.Hp, recipient.MaxHp, true),
                Damage = 0,
                HitMode = ReferenceEquals(recipient, origin) && skill.Kind != SkillKind.Support ? SuPacketHitMode.NoDamageFail : SuPacketHitMode.NoDamageSuccess,
                TargetCurrentHp = recipient.Hp,
                TargetMaxHp = recipient.MaxHp,
            });
            if (skill.HoldsPose)
            {
                await mapInstance.SendPacketAsync(new GuriPacket
                {
                    Type = GuriPacketType.CharacterAnimation,
                    Argument = (uint)origin.VisualType,
                    EntityId = origin.VisualId,
                    Value = (uint)skill.AttackAnimation,
                    SecondValue = 1,
                });
            }

            if (aroundCaster)
            {
                await buffService.RevealAttackerAsync(origin);
                await RevealHiddenAroundAsync(origin, skill);
                await summonService.SummonAlliesAsync(origin);
                skill = await StoredDamage.SpendAsync(buffService, origin, await SkillCharge.SpendAsync(origin, skill));
                var targets = targetResolver.ResolveArea(origin, mapInstance, origin.PositionX, origin.PositionY, skill);
                await StrikeAllAsync(origin, targets, skill, HitPresentation.Area, HitPresentation.Area);
            }
            else if (skill.IsCharge && origin is PlayerComponentBundle charger)
            {
                charger.ChargeBCards = skill.BCards;
                await SkillCharge.SendAsync(charger, SkillCharge.Value(skill.BCards, charger.Level));
            }
            else
            {
                foreach (var friendly in targetResolver.ResolveSupported(origin, recipient, mapInstance, skill))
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
                            HpPercentage = BarPercentages.StruckHp(friendly.Hp, friendly.MaxHp, true),
                            HitMode = SuPacketHitMode.AttackedInAoe,
                            TargetCurrentHp = friendly.Hp,
                            TargetMaxHp = friendly.MaxHp,
                        });
                    }

                    await buffService.InflictCardsAsync(friendly, origin, skill.BCards);
                    await buffService.ChangeBarsBySkillAsync(friendly, origin, skill.BCards, onCaster: false);

                    if (friendly is MateComponentBundle)
                    {
                        await HitPackets.SendTargetStatAsync(friendly, sessionRegistry);
                    }
                }

                await buffService.ChangeBarsBySkillAsync(origin, origin, skill.BCards, onCaster: true);
            }

            await TeleportForwardAsync(origin, mapInstance, skill);
            await savedLocations.FinishAsync(origin, mapInstance, storedSkill, isReturn);
            await summonService.SetTrapsAsync(origin, skill.BCards, origin.PositionX, origin.PositionY);
            await FinishCastAsync(origin, skill);
            return true;
        }

        // Type 30 subtype 2, "Teleports you within a radius of %s fields", and type 83 subtype 3, "Quickly teleport %s
        // fields forwards": the caster jumps that far the way it faces, a diagonal cell counting as √2 fields, and
        // lands on the farthest walkable cell of the line.
        private static async Task TeleportForwardAsync(IAliveEntity origin, MapInstance mapInstance, SkillInfo skill)
        {
            var radius = skill.BCards.FirstOrDefault(b => b.Effect() is BCardEffect.SpecialEffects2TeleportInRadius
                or BCardEffect.MeteoriteTeleportTeleportForward)?.FirstData ?? 0;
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

        private async Task StrikeAllAsync(IAliveEntity origin, IReadOnlyList<IAliveEntity> targets, SkillInfo skill,
            HitPresentation main, HitPresentation others)
        {
            var hits = new List<SummonedBlow>(targets.Count);
            for (var i = 0; i < targets.Count; i++)
            {
                if (await TryProcessHitAsync(origin, targets[i], skill, i == 0, i == 0 ? main : others) is
                    { Status: HitStatus.Landed, Killed: false } landed)
                {
                    hits.Add(new SummonedBlow(targets[i], landed.Damage));
                }
            }

            await summonedStrikes.CallHeroAsync(origin, skill, hits);
        }

        private async Task<HitOutcome?> TryProcessHitAsync(IAliveEntity origin, IAliveEntity target, SkillInfo skill, bool isPrimary,
            HitPresentation presentation)
        {
            try
            {
                return await ProcessHitAsync(origin, target, skill, isPrimary, presentation);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, logLanguage[LogLanguageKey.HIT_PROCESSING_FAILED], origin.VisualId, target.VisualId);
                NosCoreMetrics.RecordFailure(FailureBoundary.Hit);
                return null;
            }
        }

        // A hit from outside any map's work holds the target's map until its event is raised, as one
        // from the map's own work does, so the steps a hit runs follow the order the hits landed in.
        private async Task<HitOutcome?> ProcessHitAsync(IAliveEntity origin, IAliveEntity target, SkillInfo skill, bool isPrimary,
            HitPresentation presentation)
        {
            if (MapExecutor.IsInsideAny || target.MapInstance is not { } map)
            {
                return await ProcessHitOnMapAsync(origin, target, skill, isPrimary, presentation);
            }

            try
            {
                return await map.Executor.RunAsync(() => ProcessHitOnMapAsync(origin, target, skill, isPrimary, presentation));
            }
            catch (ObjectDisposedException) when (map.Executor.IsClosed)
            {
                return null;
            }
        }

        private async Task<HitOutcome> ProcessHitOnMapAsync(IAliveEntity origin, IAliveEntity target, SkillInfo skill, bool isPrimary,
            HitPresentation presentation)
        {
            var request = new HitRequest(
                Origin: origin,
                Target: target,
                Skill: skill,
                IsPrimaryTarget: isPrimary,
                Completion: new TaskCompletionSource<HitOutcome>(TaskCreationOptions.RunContinuationsAsynchronously),
                Cancellation: CancellationToken.None);

            // Before the blow, which can push someone out of the radius.
            var explosion = isPrimary ? explosions.Prepare(origin, target, skill) : null;
            var outcome = await hitQueue.EnqueueAsync(request);
            if (outcome.Status == HitStatus.Cancelled)
            {
                return outcome;
            }

            if (explosion != null && outcome.Status == HitStatus.Landed)
            {
                await explosions.ExplodeAsync(explosion);
            }

            if (isPrimary && outcome.Status == HitStatus.Missed && origin is PlayerComponentBundle striker)
            {
                skillComboService.Break(striker);
                skill = skill.FirstOfStreak ?? skill;
            }

            StoredDamage.Store(origin, skill, outcome.Damage);
            ForgiveCooldown(origin, target, skill, outcome);

            // stat goes to the target before su: the client paints the damage number first and
            // re-reads its cached HP for the bar, so a stat arriving later leaves the bar frozen.
            TryInterruptWindUp(origin, target, skill, outcome);
            await HitPackets.SendTargetStatAsync(target, sessionRegistry);
            await HitPackets.BroadcastHitAsync(origin, target, skill, outcome, presentation);
            await TakeFromBarsAsync(origin, target, skill, outcome);
            if (isPrimary)
            {
                await SkillMovement.ChargeAsync(skill.BCards, origin, target);
            }

            if (outcome.OnyxDamage > 0)
            {
                await onyxDragonService.StrikeAsync(origin, target, skill, outcome.OnyxDamage);
            }

            await HitPackets.BroadcastTargetInfoAsync(target);
            await gameEvents.RaiseAsync(new EntityDamagedEvent(origin, target, outcome.Damage, outcome.Killed, outcome.HpLeft, outcome.HpBefore));
            await SplashFromSetsAsync(origin, target, skill, outcome);
            await summonedStrikes.StrikeWithDragonsAsync(origin, target, skill, outcome);

            if (outcome.Killed)
            {
                if (target.MapInstance != null && outcome.FellEarly)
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
                return outcome;
            }

            if (isPrimary && skill.CastId == 0 && skill.DamagePercent == 100 && outcome.Status == HitStatus.Landed
                && statsProvider.GetStats(origin) is { SecondBasicAttackChance: > 0 } stats
                && random.Next(0, 100) < stats.SecondBasicAttackChance)
            {
                await ProcessHitOnMapAsync(origin, target, skill with { DamagePercent = stats.SecondBasicAttackPercent }, true, presentation);
            }

            return outcome;
        }

        // What a skill's own lines take besides its blow follows the blow, out of what that left, and spares whoever blocked it.
        private Task TakeFromBarsAsync(IAliveEntity origin, IAliveEntity target, SkillInfo skill, HitOutcome outcome) =>
            outcome is { Status: HitStatus.Landed, Killed: false, HitMode: not SuPacketHitMode.Miss }
                ? buffService.ChangeBarsBySkillAsync(target, origin,
                    [.. skill.BCards.Where(b => BCardVitals.TryGet(b.Effect(), out var vital) && !vital.Gain)], onCaster: false)
                : Task.CompletedTask;

        // Type 60 subtype 3 on the target: a skill that hits it may be ready again at once.
        private void ForgiveCooldown(IAliveEntity origin, IAliveEntity target, SkillInfo skill, HitOutcome outcome)
        {
            if (origin is not PlayerComponentBundle caster || skill.CastId == 0 || skill.FixedDamage != null || outcome.Status != HitStatus.Landed
                || skillCastService.FindLearned(caster, skill.CastId) is not { } learned)
            {
                return;
            }

            var chance = buffService.GetActiveBuffs(target).SelectMany(buff => buff.BCards)
                .Where(card => card.Effect() == BCardEffect.InflictSkillCooldownResetOnHitChance).Sum(card => card.FirstData);
            learned.IsCooldownForgiven |= chance > 0 && random.RollsPercent(chance);
        }

        // A set's splash: the target gets the set's card, and everyone around it a share of the damage. A blow of
        // fixed damage, such as the splash itself, sets off no other.
        private async Task SplashFromSetsAsync(IAliveEntity origin, IAliveEntity target, SkillInfo skill, HitOutcome outcome)
        {
            if (outcome.Status != HitStatus.Landed || outcome.Damage <= 0 || skill.FixedDamage != null || target.MapInstance is not { } map)
            {
                return;
            }

            foreach (var set in equipmentStats.Resolve(origin).Sets ?? [])
            {
                if (set.SplashChance == 0 || random.Next(0, 100) >= set.SplashChance)
                {
                    continue;
                }

                if (!outcome.Killed && set.SplashCardId is { } cardId)
                {
                    await buffService.InflictCardsAsync(target, origin, [new BCardDto
                    {
                        Type = BCardEffect.BuffChanceCausing.Type(),
                        SubType = BCardEffect.BuffChanceCausing.SubType(),
                        FirstData = 100,
                        SecondData = cardId,
                    }]);
                }

                var splash = skill with
                {
                    TargetRange = set.SplashRadius,
                    FixedDamage = outcome.Damage * set.SplashPercent / 100,
                    BCards = [],
                    ChargeBCards = null,
                };
                foreach (var victim in Around(origin, target, map, splash))
                {
                    await ProcessHitOnMapAsync(origin, victim, splash, false, HitPresentation.Area);
                }
            }
        }

        // The client sends the skill as soon as it is used and leaves the wind-up to the server:
        // ct starts the cast animation, and the hit resolves once the cast time has passed and
        // both sides can still fight.
        private SkillInfo? Resolve(IAliveEntity origin, HitArguments arguments)
        {
            var resolved = arguments.Skill is { } skill ? skillResolver.Describe(skill, arguments.PartnerSkillRank)
                : arguments.BasicAttack ? skillResolver.ResolveBasic(origin)
                : skillResolver.Resolve(origin, arguments.SkillId);
            return resolved == null ? null
                : resolved with
                {
                    TargetRange = castTerms.Area(origin, resolved.Kind, resolved.TargetRange),
                    Cooldown = CooldownOf(origin, resolved, arguments),
                    BCards = buffService.CountingLines(origin, resolved.BCards)
                };
        }

        private short CooldownOf(IAliveEntity origin, SkillInfo skill, HitArguments arguments)
        {
            var cooldown = arguments.Cooldown
                ?? (origin is PlayerComponentBundle player ? skillCastService.Cooldown(player, skill.SkillVnum, skill.Cooldown, skill.Type, skill.CastId) : null);
            return cooldown is { } left ? (short)(left.TotalMilliseconds / 100) : skill.Cooldown;
        }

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

            var caster = origin as PlayerComponentBundle?;
            var kind = DamageCalculator.KindOf(skill, caster?.Class ?? CharacterClassType.Adventurer);
            var castTime = Duration.FromMilliseconds(castTerms.CastTimeMs(origin, skill.CastTime, kind));
            if (caster is { } winding)
            {
                winding.CastEndsAt = clock.GetCurrentInstant().Plus(castTime);
                winding.MagicWindUp = kind == AttackKind.Magical;
                winding.WindUpInterrupted = false;
            }

            if (castTime > Duration.Zero)
            {
                await castDelayService.WaitAsync(castTime);
            }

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

            if (origin is not PlayerComponentBundle && map?.EcsWorld.IsAlive(origin.Entity) == false)
            {
                return WindUp.Refused;
            }

            if (!ReferenceEquals(origin.MapInstance, map) || IsStunned(origin) || !Hostility.CanCast(origin))
            {
                return WindUp.Refused;
            }

            // A monster in the air comes down where it was going, whatever became of whom it leapt at.
            if (origin is MonsterComponentBundle { Leap: not null })
            {
                target = null;
            }

            // Whoever left the map during the cast can't be read any more, so this comes before any look at the target.
            if (target != null && (map?.EcsWorld.IsAlive(target.Entity) == false || !target.IsAlive || !ReferenceEquals(target.MapInstance, map)))
            {
                return WindUp.TargetGone;
            }

            if (target != null && !Hostility.CanAttack(origin, target))
            {
                return WindUp.Refused;
            }

            if (map != null && (origin as MonsterComponentBundle?)?.SkillSound(skill.SkillVnum, atBlow: true) is { } blowSound)
            {
                await map.SendPacketAsync(blowSound);
            }

            return WindUp.Ready;
        }

        private static async Task RefuseCastAsync(IAliveEntity origin, long castId, SkillInfo skill, WindUp windUp, CancelPacketType refusal)
        {
            if (windUp == WindUp.Interrupted && origin is PlayerComponentBundle player)
            {
                await player.SendPacketAsync(player.GenerateSayi(SayColorType.Red, Game18NConstString.SkillInterrupted));
                await CancelAsync(origin, skill.SkillVnum, CancelPacketType.CancelCast);
                return;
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
            TargetGone,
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

        private async Task FinishCastAsync(IAliveEntity origin, SkillInfo skill, IAliveEntity? target = null)
        {
            await buffService.InflictCasterCardsAsync(origin, skill.BCards);
            await ShareWithOwnerAsync(origin, skill);
            await summonService.SummonAsync(origin, skill.BCards);
            await summonService.TransformMonstersAsync(origin, skill);
            await summonService.PlantMinesAsync(origin, skill.BCards);
            await summonService.PlantBombAsync(origin, skill.BCards);
            if (origin is PlayerComponentBundle player)
            {
                await followUpSkills.OfferAsync(player, skill);
                await meditation.FollowCastAsync(player, skill);
                await cardOffers.FollowCastAsync(player, skill);
                await sunWolves.FollowCastAsync(player, skill, target);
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

        private async Task<WindUp> CastInTheAirAsync(MonsterComponentBundle monster, IAliveEntity target, SkillInfo skill, (short X, short Y) landing)
        {
            var map = monster.MapInstance;
            monster.Leap = new Leap(skill.SkillVnum, target.VisualType, target.VisualId, landing);
            try
            {
                return await CastAsync(monster, target, skill);
            }
            finally
            {
                if (map.EcsWorld.IsAlive(monster.Entity))
                {
                    monster.Leap = null;
                }
            }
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

            await character.SendPacketAsync(new SkillResetPacket
            {
                CastId = StartCooldownMark,
                Unknown1 = (short)skill.CastId,
                Unknown2 = skill.Cooldown
            });
        }

        private void ScheduleCooldownReset(IAliveEntity origin, SkillInfo skill)
        {
            if (origin is not PlayerComponentBundle character) return;

            character.PendingResets[skill.CastId] = clock.GetCurrentInstant().Plus(Duration.FromMilliseconds(skill.Cooldown * 100));
        }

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
        private bool IsSkillLocked(IAliveEntity origin, SkillInfo skill) =>
            skill.CastId != 0
            && ((origin is not MonsterComponentBundle && buffService.HasEffect(origin, BCardEffect.AngerSkillOnlyNormalAttacks))
                || buffService.HasEffect(origin, BCardEffect.AngerSkillOnlyNormalAttacksNegated)
                || buffService.HasEffect(origin, BCardEffect.CastingCastingSkillFailed)
                || buffService.HasEffect(origin, BCardEffect.CastingCastingSkillFailedNegated)
                || skill.BCards.Any(b => b.Effect() switch
                {
                    BCardEffect.HeatAndGravityGainGravity => buffService.HasEffect(origin, BCardEffect.SquadAndGravityGravitationSkillsDisabled),
                    BCardEffect.HeatAndGravityGainAntiGravity => buffService.HasEffect(origin, BCardEffect.SquadAndGravityAntiGravitationSkillsDisabled),
                    _ => false,
                }));

        // A dead target, a stunned caster or an attack aimed at the caster itself only ends the cast;
        // any other refusal also stops the auto attack.
        private CancelPacketType AttackRefusal(IAliveEntity origin, IAliveEntity target) =>
            IsStunned(origin) || !target.IsAlive || (target.VisualType == origin.VisualType && target.VisualId == origin.VisualId)
                ? CancelPacketType.CancelCast
                : CancelPacketType.CancelAutoAttack;

        // A skill handed in by the server itself (the falcon's strike) is not the player's cast.
        private async Task<bool> RefusesSkillAsync(IAliveEntity origin, HitArguments arguments)
        {
            if (origin is not PlayerComponentBundle player || arguments.Skill != null
                || !(stances.Refuses(player, arguments.SkillId) || cardOffers.Refuses(player, arguments.SkillId) || await followUpSkills.RefusesAsync(player, arguments.SkillId)))
            {
                return false;
            }

            await CancelAsync(origin, arguments.SkillId, CancelPacketType.CancelAutoAttack);
            return true;
        }

        private static async Task RefuseDisabledKindAsync(IAliveEntity origin, SkillInfo skill)
        {
            await CancelAsync(origin, skill.SkillVnum, CancelPacketType.CancelCast);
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
