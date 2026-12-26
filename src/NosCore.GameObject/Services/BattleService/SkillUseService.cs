//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.FishingService;
using NosCore.GameObject.Services.MovementService;
using NosCore.GameObject.Services.RainbowBattleService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Networking.SessionGroup.ChannelMatcher;
using NosCore.Networking;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System;

namespace NosCore.GameObject.Services.BattleService
{
    public interface ISkillUseService
    {
        Task UseAsync(ClientSession clientSession, UseSkillPacket packet);

        // A skill cast at a map cell. The cell has to be within the skill's range of the caster;
        // who is hit there is the battle service's call.
        Task UseAtAsync(ClientSession clientSession, UseAoeSkillPacket packet);
    }

    // Rejects casts the character may not make right now (vehicled, dead, bad target, out of
    // reach, cooldown, mana), resolves the target and hands off to IBattleService, which holds
    // all the damage math.
    public class SkillUseService(
        ILogger<SkillUseService> logger,
        ILogLanguageLocalizer<LogLanguageKey> logLanguage,
        IBattleService battleService,
        ISessionRegistry sessionRegistry,
        ISkillCastService skillCastService,
        IHeuristic distanceCalculator,
        IWalkService walkService,
        IBuffService buffService,
        IRainbowBattleFieldService rainbowBattleField,
        IFishingService fishing)
        : ISkillUseService
    {
        // Has the client put the name of the item whose vnum follows into the line.
        private const byte ItemNameArgument = 2;

        private const uint NotEnoughMpSound = 1323;

        public async Task UseAsync(ClientSession clientSession, UseSkillPacket packet)
        {
            if (clientSession.Character.IsVehicled)
            {
                await CancelAsync(clientSession, packet.CastId, CancelPacketType.CancelCast);
                return;
            }

            if (await RefusedHereAsync(clientSession, packet.CastId))
            {
                return;
            }

            if (clientSession.Character.IsSitting)
            {
                await clientSession.Character.RestAsync();
            }

            clientSession.Character.CancelDelay();
            var listed = clientSession.Character.ListedTargets;
            clientSession.Character.ListedTargets = null;

            var target = ResolveTarget(packet, clientSession);
            if (target == null)
            {
                // The client holds the character still until its cast is answered.
                await CancelAsync(clientSession, packet.CastId, CancelPacketType.CancelAutoAttack);
                return;
            }

            if (await rainbowBattleField.TakeOverAttackAsync(clientSession.Character, target))
            {
                return;
            }

            // Reach, cooldown (SkillDto.Cooldown * 100ms since LastUse) and MP gate. Mana and
            // cooldown are only spent once BattleService accepts the cast.
            // The reported cell only sticks when the cast goes through, so refused casts can't
            // be used to step the character around.
            var character = clientSession.Character;
            var (previousX, previousY) = (character.PositionX, character.PositionY);
            var learned = skillCastService.FindLearned(character, packet.CastId)?.Skill;
            var dashes = learned?.Type == SkillInfo.DashType;
            var moved = !dashes && AcceptReportedPosition(character, packet);

            // A party teleport may have moved the character on during the wind-up; that cell stays.
            void StepBack()
            {
                if (moved && (character.PositionX, character.PositionY) == (packet.MapX, packet.MapY))
                {
                    character.PlaceAt(previousX, previousY);
                }
            }

            if (learned != null && await fishing.RefusesAsync(character, learned))
            {
                StepBack();
                await CancelAsync(clientSession, packet.CastId, CancelPacketType.CancelAutoAttack);
                return;
            }

            if (!TryConsumeSkill(clientSession, packet.CastId, target, out var consumed, out var refusal))
            {
                StepBack();
                await RefuseAsync(clientSession, packet.CastId, refusal, learned);
                return;
            }

            var accepted = await fishing.CastAsync(character, learned, () => battleService.Hit(character, target, new HitArguments
            {
                SkillId = packet.CastId,
                ListedTargets = ListedTargetsInReach(clientSession, packet.CastId, target, listed),
                LandingCell = dashes ? LandingCell(character, learned, packet) : null,
            }));

            // A cast BattleService refuses spends neither mana nor cooldown, so the player can
            // retry straight away.
            if (accepted)
            {
                if (consumed != null)
                {
                    await consumed();
                }
                if (moved)
                {
                    await character.MapInstance.SendPacketAsync(character.GenerateMove(),
                        new EveryoneBut(clientSession.ConnectedChannel.Id));
                }
            }
            else
            {
                StepBack();
            }
        }

        // The cell a dash reports is the one it ends on. It has to be one the skill reaches from where
        // the caster stands, or the caster stays put.
        private (short X, short Y)? LandingCell(PlayerComponentBundle character, SkillDto? skill, UseSkillPacket packet)
        {
            if (skill == null || packet is not { MapX: { } x, MapY: { } y })
            {
                return null;
            }

            var map = character.MapInstance.Map;
            var distance = (int)distanceCalculator.GetDistance((character.PositionX, character.PositionY), (x, y));
            var (range, _) = skill.ReachWith(character.UpgradesOf(skill));
            return SkillReach.IsCellInReach(range, distance, rangeBonus: SkillReach.RangeBonus(buffService, character))
                && map.IsWalkable(x, y) && map.HasLineOfSight(character.PositionX, character.PositionY, x, y)
                    ? (x, y)
                    : null;
        }

        // The reported cell is only taken when the character could have walked there since its
        // last accepted move; anything further would let a client cast from wherever it likes.
        private bool AcceptReportedPosition(PlayerComponentBundle character, UseSkillPacket packet)
        {
            if (packet is not { MapX: { } x, MapY: { } y }
                || (x == character.PositionX && y == character.PositionY)
                || !walkService.TryStep(character, x, y))
            {
                return false;
            }

            character.PlaceAt(x, y);
            return true;
        }

        // Verifies reach, MP, reagent and cooldown WHEN the character owns the skill. For casts the
        // character doesn't have in their learned dict (e.g. transformation-only skills,
        // test fixtures without skill population) we defer rejection to BattleService
        // so the packet path stays permissive and SkillResolver produces a single
        // consistent "unknown skill" response.
        private bool TryConsumeSkill(ClientSession session, long castId, IAliveEntity target, out Func<Task>? commit,
            out SkillCastRefusal refusal)
        {
            commit = null;
            refusal = SkillCastRefusal.None;
            var character = session.Character;
            var skill = skillCastService.FindLearned(character, castId);
            if (skill?.Skill == null)
            {
                return true;
            }
            var distance = (int)distanceCalculator.GetDistance((character.PositionX, character.PositionY), (target.PositionX, target.PositionY));
            // A skill cast on oneself still names whatever the client has selected, however far that stands.
            var onSelf = skill.Skill.TargetType == SkillReach.SelfSkill
                || (target.VisualType == VisualType.Player && target.VisualId == character.VisualId);
            var (range, targetRange) = skill.Skill.ReachWith(character.UpgradesOf(skill.Skill));
            if (!onSelf && !SkillReach.IsInReach(skill.Skill.TargetType, range,
                    SkillReach.AreaOf(buffService, character, skill.Skill.Kind, targetRange), distance, SkillReach.SizeOf(target),
                    SkillReach.RangeBonus(buffService, character)))
            {
                return false;
            }

            // The client walks closer instead of casting while the line to its target is blocked.
            if (!onSelf && !character.MapInstance.Map.HasLineOfSight(character.PositionX, character.PositionY,
                    target.PositionX, target.PositionY))
            {
                return false;
            }

            refusal = skillCastService.Check(character, skill, out var mpCost);
            if (refusal != SkillCastRefusal.None)
            {
                return false;
            }

            var cooldown = skillCastService.Cooldown(character, skill.Skill.Cooldown, skill.Skill.Type, skill.Skill.CastId);
            commit = () => skillCastService.SpendAsync(character, skill, mpCost, cooldown);
            return true;
        }

        private List<IAliveEntity>? ListedTargetsInReach(ClientSession session, long castId, IAliveEntity target,
            IReadOnlyList<(VisualType VisualType, long VisualId)>? listed)
        {
            var character = session.Character;
            if (listed == null || skillCastService.FindLearned(character, castId)?.Skill is not { } skill)
            {
                return null;
            }

            var rangeBonus = SkillReach.RangeBonus(buffService, character);
            var (range, targetRange) = skill.ReachWith(character.UpgradesOf(skill));
            var splashes = SkillInfo.IsSplashAroundTarget(skill.TargetType, (TargetHitType)skill.HitType);
            var splashRange = SkillReach.AreaOf(buffService, character, skill.Kind, targetRange);
            return listed
                .Select(t => FindTarget(t.VisualType, t.VisualId, session))
                .OfType<IAliveEntity>()
                .Where(t => SkillReach.IsTargetInReach(range,
                    (int)distanceCalculator.GetDistance((character.PositionX, character.PositionY), (t.PositionX, t.PositionY)),
                    SkillReach.SizeOf(t), rangeBonus))
                .Where(t => !splashes || SkillReach.IsInSplash(splashRange,
                    (int)distanceCalculator.GetDistance((target.PositionX, target.PositionY), (t.PositionX, t.PositionY)),
                    SkillReach.SizeOf(t)))
                .ToList();
        }

        private IAliveEntity? FindTarget(VisualType visualType, long visualId, ClientSession clientSession) => visualType switch
        {
            VisualType.Player => sessionRegistry.TryGetCharacter(s => s.VisualId == visualId, out var player) ? player : null,
            VisualType.Npc => clientSession.Character.MapInstance.FindNpc(s => s.VisualId == visualId)
                ?? sessionRegistry.FindMate(clientSession.Character.MapInstance, visualId),
            VisualType.Monster => clientSession.Character.MapInstance.FindMonster(s => s.VisualId == visualId),
            _ => null,
        };

        // Split out of UseAsync so each branch reads cleanly and unknown visual
        // types get logged once and at the correct severity.
        private IAliveEntity? ResolveTarget(UseSkillPacket packet, ClientSession clientSession)
        {
            if (packet.TargetVisualType is not (VisualType.Player or VisualType.Npc or VisualType.Monster))
            {
                logger.LogWarning(logLanguage[LogLanguageKey.VISUALTYPE_UNKNOWN], packet.TargetVisualType);
                return null;
            }

            var candidate = FindTarget(packet.TargetVisualType, packet.TargetId, clientSession);
            if (candidate == null)
            {
                logger.LogWarning(logLanguage[LogLanguageKey.VISUALENTITY_DOES_NOT_EXIST], packet.TargetId);
                return null;
            }
            return candidate;
        }

        public async Task UseAtAsync(ClientSession clientSession, UseAoeSkillPacket packet)
        {
            var character = clientSession.Character;
            if (character.IsVehicled || character.MapInstance == null)
            {
                await CancelAsync(clientSession, packet.CastId, CancelPacketType.CancelCast);
                return;
            }

            if (await RefusedHereAsync(clientSession, packet.CastId))
            {
                return;
            }

            if (character.IsSitting)
            {
                await character.RestAsync();
            }

            var skill = skillCastService.FindLearned(character, packet.CastId);
            var distance = (int)distanceCalculator.GetDistance((character.PositionX, character.PositionY), (packet.MapX, packet.MapY));
            if (skill?.Skill is not { } learned || !SkillReach.IsCellInReach(learned.ReachWith(character.UpgradesOf(learned)).Range, distance,
                    rangeBonus: SkillReach.RangeBonus(buffService, character)))
            {
                await CancelAsync(clientSession, packet.CastId, CancelPacketType.CancelAutoAttack);
                return;
            }

            var refusal = skillCastService.Check(character, skill, out var mpCost);
            if (refusal != SkillCastRefusal.None)
            {
                await RefuseAsync(clientSession, packet.CastId, refusal, learned);
                return;
            }

            var cooldown = skillCastService.Cooldown(character, learned.Cooldown, learned.Type, learned.CastId);
            if (await battleService.HitArea(character, packet.MapX, packet.MapY, new HitArguments { SkillId = packet.CastId }))
            {
                await skillCastService.SpendAsync(character, skill, mpCost, cooldown);
            }
        }

        // A refusal with a line of its own ends the cast by the skill's vnum, a silent one by its cast id.
        private static async Task RefuseAsync(ClientSession session, long castId, SkillCastRefusal refusal, SkillDto? skill)
        {
            var character = session.Character;
            switch (refusal)
            {
                case SkillCastRefusal.NotEnoughMp when skill != null:
                    await CancelAsync(session, skill.SkillVNum, CancelPacketType.CancelCast);
                    await NotEnoughMpAsync(character);
                    return;
                case SkillCastRefusal.MissingItem when skill != null:
                    await CancelAsync(session, skill.SkillVNum, CancelPacketType.CancelCast);
                    await MissingItemAsync(character, skill.ItemVNum);
                    return;
                case SkillCastRefusal.NoAmmo when skill != null:
                    await NoAmmoAsync(character);
                    await CancelAsync(session, skill.SkillVNum, CancelPacketType.CancelCast);
                    return;
            }

            await CancelAsync(session, castId, refusal is SkillCastRefusal.OnCooldown or SkillCastRefusal.HolyEnergyNotFull
                ? CancelPacketType.CancelCast
                : CancelPacketType.CancelAutoAttack);
        }

        private static async Task NotEnoughMpAsync(PlayerComponentBundle character)
        {
            await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotEnoughMpForSpell));
            await character.SendPacketAsync(character.GenerateSound(NotEnoughMpSound));
        }

        private static Task MissingItemAsync(PlayerComponentBundle character, short itemVNum)
        {
            return character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.MissingItemForSkill,
                ItemNameArgument, itemVNum.ToString()));
        }

        private static Task NoAmmoAsync(PlayerComponentBundle character)
        {
            return character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NoAmmo));
        }

        private static async Task<bool> RefusedHereAsync(ClientSession session, long castId)
        {
            if (session.Character.MapInstance?.Kind.AllowsSkills != false)
            {
                return false;
            }

            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CanNotBeUsedHere));
            await CancelAsync(session, castId, CancelPacketType.CancelCast);
            return true;
        }

        private static Task CancelAsync(ClientSession session, long castId, CancelPacketType type)
        {
            return session.SendPacketAsync(new CancelPacket { Type = type, TargetId = castId });
        }
    }
}
