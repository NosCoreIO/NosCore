//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.EngagementService;
using NosCore.GameObject.Messaging;
using NosCore.Algorithm.DignityService;
using NosCore.Core.I18N;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.Instances.Abstractions;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Packets.ClientPackets.Instance;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.GameObject.Services.BlackListService;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    public class TimeSpaceEntryService(IInventoryService inventoryService, IScriptedInstanceService scriptedInstanceService,
            IMapChangeService mapChangeService, ISessionRegistry sessionRegistry,
            ITimeSpaceRecordService timeSpaceRecordService, IDignityService dignityService, IItemCatalog itemCatalog,
            IGameLanguageLocalizer gameLanguageLocalizer, IGameEventDispatcher gameEvents,
            IBlacklistCacheService blacklistCache, IClock clock, IEngagementService engagements)
        : ITimeSpaceEntryService
    {
        // What the No of the join question sends back, so the window opens without asking again.
        private const long DeclinedToJoin = 0;

        public async Task ShowAsync(ClientSession session, ScriptedInstance entrance, bool offerToJoin = true)
        {
            if (!await scriptedInstanceService.LoadAsync(entrance))
            {
                return;
            }

            if (offerToJoin && PartyRuns(session.Character, entrance).FirstOrDefault() is { Run.AcceptsJoiners: true } partyRun)
            {
                await session.SendPacketAsync(new DlgiPacket
                {
                    YesPacket = new WreqPacket { Value = WreqPacketType.TeamTimeSpaceEntry, Param = partyRun.MemberId },
                    NoPacket = new WreqPacket { Value = WreqPacketType.DailyTeamTimeSpaceEntry, Param = DeclinedToJoin },
                    Question = Game18NConstString.WantJoinParty
                });
                return;
            }

            var loserMode = entrance.Definition is { } definition
                && session.Character.OffersLoserMode(definition.Id);
            var completed = entrance.TimeSpaceId is { } id
                && session.Character.CompletedTimeSpaces?.Contains(id) == true;
            var highScore = entrance.Definition is { } shown
                ? await timeSpaceRecordService.GetHighScoreAsync(shown.Id)
                : null;
            var title = entrance.Definition?.TitleKey is { } titleKey
                ? gameLanguageLocalizer[titleKey, session.Account.Language].Value
                : null;
            await session.SendPacketAsync(entrance.GenerateRbr(loserMode, completed,
                !session.Character.HasClearedRequiredTimeSpaces(entrance), highScore, title));
        }

        public async Task AskRecordChallengeAsync(ClientSession session, ScriptedInstance entrance)
        {
            if (!await scriptedInstanceService.LoadAsync(entrance) || entrance.Definition?.RecordCost is not { } cost)
            {
                return;
            }

            await session.SendPacketAsync(new QnaiPacket
            {
                YesPacket = new TreqPacket
                {
                    X = entrance.PositionX,
                    Y = entrance.PositionY,
                    StartPress = true,
                    RecordPress = true,
                    GoldAccepted = true
                },
                Question = Game18NConstString.GoldRequiredToChallengeRecord,
                ArgumentType = 4,
                Game18NArguments = { cost }
            });
        }

        public async Task EnterAsync(ClientSession session, ScriptedInstance entrance, bool loserMode = false,
            bool recordChallenge = false, Func<Task>? onEntering = null)
        {
            if (!await MayEnterAsync(session))
            {
                return;
            }

            var character = session.Character;
            if (!await scriptedInstanceService.LoadAsync(entrance))
            {
                await TellAsync(session, Game18NConstString.TimespaceDoesNotExist);
                return;
            }

            if (loserMode && !(entrance.Definition is { } offered && character.OffersLoserMode(offered.Id)))
            {
                return;
            }

            if (character.Level < entrance.EffectiveLevelMinimum
                || character.Level > entrance.EffectiveLevelMaximum)
            {
                await TellAsync(session, Game18NConstString.LevelDoesNotMatch);
                return;
            }

            if (!character.HasClearedRequiredTimeSpaces(entrance))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SomeTimeSpaceStonesNotDone));
                return;
            }

            if (entrance.Definition?.TeamSizeMaximum == 1 && character.Group.Count > 1)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CanNotContinueInGroup));
                return;
            }

            if (character.MissingRequiredItem(entrance) is { } missing)
            {
                await RefuseMissingItemAsync(session, missing);
                return;
            }

            var recordCost = 0L;
            if (recordChallenge)
            {
                if (loserMode || entrance.Definition?.RecordCost is not { } cost)
                {
                    return;
                }

                if (!await character.CanPayAsync(cost))
                {
                    return;
                }

                recordCost = cost;
            }

            var run = await scriptedInstanceService.InstantiateAsync(entrance);
            if (run == null || entrance.Definition is not { } definition)
            {
                await TellAsync(session, Game18NConstString.TimespaceDoesNotExist);
                return;
            }

            if (!await MayEnterAsync(session))
            {
                await scriptedInstanceService.DisposeIfEmptyAsync(run);
                return;
            }

            if (loserMode)
            {
                run.TurnOnLoserMode();
            }

            await character.SpendGoldAsync(recordCost);

            await character.TakeRequiredItemsAsync(inventoryService, entrance);
            if (onEntering != null)
            {
                await onEntering();
            }

            var firstRoom = run.Rooms[definition.Rooms[0].Key];
            var start = run.StartCell();
            await mapChangeService.ChangeMapInstanceAsync(session, firstRoom, start.X, start.Y);
            if (loserMode)
            {
                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.RewardLimitedObserverMode));
                await character.LoseDignityAsync(dignityService, gameEvents, dignityService.LoserModeCost);
            }
        }

        // Joining pays the entry like opening a run does, and lands in the run's first room.
        public async Task JoinAsync(ClientSession session, ScriptedInstance entrance, long memberId)
        {
            if (!await scriptedInstanceService.LoadAsync(entrance)
                || PartyRuns(session.Character, entrance).FirstOrDefault(r => r.MemberId == memberId).Run is not { } run)
            {
                return;
            }

            await EnterRunAsync(session, entrance, run);
        }

        public async Task InviteAsync(ClientSession session, string characterName)
        {
            var character = session.Character;
            if (TimeSpaceRun(character.MapInstance.MapInstanceId) is not { } inside)
            {
                await TellAsync(session, Game18NConstString.MissionDisappearedAccompanyImpossible);
                return;
            }

            if (inside.Entrance.Definition?.TeamSizeMaximum == 1)
            {
                await TellAsync(session, Game18NConstString.CompleteByYourself);
                return;
            }

            if (!inside.Run.AcceptsJoiners)
            {
                await TellAsync(session, Game18NConstString.CannotRequestAccompanyStartedMission);
                return;
            }

            if (inside.Entrance.Definition is { } definition && IsFull(definition, inside.Run))
            {
                await TellAsync(session, Game18NConstString.TimeSpaceAlreadyFull);
                return;
            }

            if (!sessionRegistry.TryGetCharacterNamed(characterName, session.Account.Language, out var target))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.PlayerIsNotLoggedIn));
                return;
            }

            if (target.CharacterId == character.CharacterId || !engagements.Allows(target, Undertaking.BeInvitedToTimeSpace))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.PlayerCanNotBeInvited));
                return;
            }

            if (await blacklistCache.IsBlacklistedEitherWayAsync(character.CharacterId, target.CharacterId))
            {
                await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.AlreadyBlacklisted));
                return;
            }

            if (!await character.TryStartInviteAsync(InviteType.TimeSpace, target.CharacterId, clock))
            {
                return;
            }

            character.TimeSpaceInviteRooms[target.CharacterId] = character.MapInstance.MapInstanceId;
            await target.SendPacketAsync(new Dlgi2Packet
            {
                YesPacket = new WreqPacket { Value = WreqPacketType.TeamTimeSpaceEntry, Param = character.CharacterId },
                NoPacket = new WreqPacket { Value = WreqPacketType.DailyTeamTimeSpaceEntry, Param = character.CharacterId },
                Question = Game18NConstString.AcceptRequestAccompany,
                ArgumentType = 1,
                Game18NArguments = { character.Name }
            });
            await TellAsync(session, Game18NConstString.CompanyRequested);
        }

        public async Task<bool> AnswerInviteAsync(ClientSession session, long inviterId, bool accepted)
        {
            var character = session.Character;
            if (!sessionRegistry.TryGetCharacter(s => s.CharacterId == inviterId, out var inviter)
                || !inviter.TimeSpaceInviteRooms.TryRemove(character.CharacterId, out var room))
            {
                return false;
            }

            if (!accepted)
            {
                await inviter.SendPacketAsync(inviter.GenerateSayi2(SayColorType.Yellow, Game18NConstString.DeclinedAccompanied,
                    1, character.Name));
                return true;
            }

            if (!await MayEnterAsync(session))
            {
                return true;
            }

            if (character.IsInCombat(clock.GetCurrentInstant()))
            {
                await TellAsync(session, Game18NConstString.CantEnterInCombat);
                return true;
            }

            if (TimeSpaceRun(room) is not { } inside)
            {
                await TellAsync(session, Game18NConstString.MissionDisappearedAccompanyImpossible);
                return true;
            }

            await EnterRunAsync(session, inside.Entrance, inside.Run);
            return true;
        }

        private (ScriptedInstance Entrance, ScriptedInstanceRun Run)? TimeSpaceRun(Guid room) =>
            scriptedInstanceService.GetRun(room) is { Host: TimeSpaceRunHost host, EndState: null } run ? (host.Entrance, run) : null;

        private static bool IsFull(ScriptedInstanceDefinition definition, ScriptedInstanceRun run) =>
            definition.TeamSizeMaximum > 0 && run.Players().Count() >= definition.TeamSizeMaximum;

        private async Task EnterRunAsync(ClientSession session, ScriptedInstance entrance, ScriptedInstanceRun run)
        {
            if (!await MayEnterAsync(session))
            {
                return;
            }

            var character = session.Character;
            if (entrance.Definition is not { Rooms: [var first, ..] } definition)
            {
                return;
            }

            if (!run.AcceptsJoiners)
            {
                await TellAsync(session, Game18NConstString.MissionAlreadyStarted2);
                return;
            }

            if (character.Level < entrance.EffectiveLevelMinimum
                || character.Level > entrance.EffectiveLevelMaximum)
            {
                await TellAsync(session, Game18NConstString.LevelDoesNotMatch);
                return;
            }

            if (character.MissingRequiredItem(entrance) is { } missing)
            {
                await RefuseMissingItemAsync(session, missing);
                return;
            }

            if (IsFull(definition, run))
            {
                await TellAsync(session, Game18NConstString.TimeSpaceAlreadyFull);
                return;
            }

            await character.TakeRequiredItemsAsync(inventoryService, entrance);
            var start = run.StartCell();
            await mapChangeService.ChangeMapInstanceAsync(session, run.Rooms[first.Key], start.X, start.Y);
        }

        // The unfinished runs of the same time-space that members of the party are inside, by member.
        private IEnumerable<(long MemberId, ScriptedInstanceRun Run)> PartyRuns(PlayerComponentBundle character, ScriptedInstance entrance)
        {
            if (character.Group.Count <= 1 || entrance.Definition is not { TeamSizeMaximum: not 1 } definition)
            {
                yield break;
            }

            foreach (var memberId in character.Group.Keys
                         .Where(k => k.Item1 == VisualType.Player && k.Item2 != character.VisualId).Select(k => k.Item2))
            {
                if (sessionRegistry.TryGetCharacter(c => c.VisualId == memberId, out var member)
                    && member.MapInstance is { } room
                    && scriptedInstanceService.GetRun(room.MapInstanceId) is { Host: TimeSpaceRunHost host, EndState: null } run
                    && host.Entrance.Definition?.Id == definition.Id && !run.IsVisitedBy(member))
                {
                    yield return (memberId, run);
                }
            }
        }

        public Task EnterWithStoneAsync(ClientSession session, InventoryItemInstance stone)
        {
            var character = session.Character;
            var item = stone.ItemInstance.Item;
            return EnterAsync(session, new ScriptedInstance
            {
                MapId = character.MapId,
                PositionX = character.PositionX,
                PositionY = character.PositionY,
                Type = ScriptedInstanceType.TimeSpace,
                Script = $"timespace-{item.EffectValue:00}",
                StoneVNum = item.VNum
            });
        }

        private async Task<bool> MayEnterAsync(ClientSession session)
        {
            if (!session.TryGetCharacter(out var player))
            {
                return false;
            }

            var refusal = engagements.RefusalFor(player, Undertaking.EnterTimeSpace);
            if (refusal?.Line is { } line)
            {
                await TellAsync(session, line);
            }

            return refusal == null;
        }

        private async Task RefuseMissingItemAsync(ClientSession session, InstanceGift missing)
        {
            var character = session.Character;
            if (missing.VNum != itemCatalog.GetMaterialVNum(MaterialType.SeedOfPower))
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.FollowingItemRequired, 2, (int)missing.VNum));
                return;
            }

            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughSeedOfPower));
            await session.SendPacketAsync(character.GenerateSayi(SayColorType.Default, Game18NConstString.SeedsOfPowerNeededForMission,
                4, (long)missing.Amount));
            await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.CouldNotExecuteEnergyField));
        }

        private static Task TellAsync(ClientSession session, Game18NConstString message)
        {
            return session.SendPacketAsync(session.Character.GenerateSayi(SayColorType.Yellow, message));
        }
    }
}
