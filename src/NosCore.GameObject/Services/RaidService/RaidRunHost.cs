//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Event;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static NosCore.GameObject.Services.RaidService.RaidPackets;

namespace NosCore.GameObject.Services.RaidService
{
    // One raid under way: the team's lives, each member's falls and revival, the HUD, and what the win gives.
    public sealed class RaidRunHost(Group team, ScriptedInstance raid, ISessionRegistry sessionRegistry,
        IRaidTeamService raidTeams, IRaidTeamBroadcastService teamBroadcast, IMapChangeService mapChangeService,
        IRaidHelpService raidHelpService, IItemDeliveryService itemDelivery, IItemGenerationService itemProvider,
        IClock clock, Wolverine.IMessageBus messageBus, IGameEventDispatcher gameEvents, IRaidWinService raidWins) : IInstanceRunHost
    {
        private static readonly Duration BossRush = Duration.FromMinutes(5);
        // Raid helpers are only paid when this many winners were of the recommended level.
        private const int RecommendedWinnersForHelpers = 3;
        private const int RevivesPerRun = 2;
        private const int RankedPlayers = 3;
        private static readonly Duration ReviveDelay = Duration.FromSeconds(20);
        private static readonly Duration FallenLeaveDelay = Duration.FromSeconds(3);

        private readonly HashSet<long> _arrived = [];
        private readonly Dictionary<long, int> _falls = [];
        // Members above the level range at the start, who bring the team no life, cost it none and win no box. Levelling
        // up inside does not make a member one.
        private readonly HashSet<long> _helpers = [];
        private readonly Dictionary<long, Instant> _revivesAt = [];
        private readonly Dictionary<long, Instant> _leavesAt = [];
        private short _lives;
        private int _disconnections;

        public IReadOnlyDictionary<long, int> Falls => _falls;

        // The lives are the team's size when the raid started, less one for each fall and each lost connection since.
        private int LivesLeft => _lives - _falls.Where(f => !_helpers.Contains(f.Key)).Sum(f => f.Value) - _disconnections;

        public string Name => $"raid {raid.ScriptedInstanceId}";

        public RoomMarker RoomMarker => RoomMarker.Room;

        public bool RanksDamage => true;

        public bool StartsOnFirstEntry => false;

        // Counted from the win, which the clear delay below holds back about two seconds from the boss's fall.
        public TimeSpan ReturnDelay => TimeSpan.FromSeconds(28);

        public TimeSpan OutOfLivesReturnDelay => TimeSpan.FromSeconds(4);

        public bool AnnouncesLeverPulls => false;

        public TimeSpan ClearDelay => TimeSpan.FromMilliseconds(1500);

        public bool AnswersOnTheTick => true;

        public void Begin(IReadOnlyCollection<ClientSession> members)
        {
            _helpers.UnionWith(members.WherePlayer(p => RaidRules.IsAboveLevel(p, raid)).Characters().Select(p => p.CharacterId));
            _lives = (short)(members.Count - _helpers.Count);
        }

        public Task LeftAsync(ScriptedInstanceRun run) => ShowCountersAsync(run, _ => true);

        // A lost connection takes one of the team's lives, as a fall does; leaving on purpose takes none.
        public async Task DisconnectedAsync(ScriptedInstanceRun run, long characterId)
        {
            if (_helpers.Contains(characterId))
            {
                return;
            }

            _disconnections++;

            // A third fall already took its life, and only takes the member out.
            if (LivesLeft < 0 && _falls.GetValueOrDefault(characterId) <= RevivesPerRun)
            {
                await run.RunOutOfLivesAsync();
                return;
            }

            await ShowCountersAsync(run, _ => true);
        }

        public async Task EndedAsync(ScriptedInstanceRun run, EndStateType state)
        {
            if (state == EndStateType.LivesExhausted)
            {
                await teamBroadcast.BroadcastAsync(team, new RaidbfPacket { Type = RaidBannerType.MemberOut, Unknown = HudValue(raid) });
            }

            if (state != EndStateType.Success)
            {
                return;
            }

            await run.Players().PayBeforeTheyLeaveAsync(members =>
                RewardAsync(run, members.Select(Winning).OfType<Winner>().ToList()));
        }

        private async Task RewardAsync(ScriptedInstanceRun run, IReadOnlyList<Winner> winners)
        {
            var banner = new RaidbfPacket { Type = RaidBannerType.BossDefeated, Unknown = HudValue(raid) };
            foreach (var winner in winners)
            {
                await winner.Session.SendPacketAsync(banner);
            }

            if (team.IsHardcore && run.BossVNum is { } boss && team.LeaderId is { } leaderId
                && sessionRegistry.TryGetCharacter(leaderId, out var leader))
            {
                await sessionRegistry.BroadcastPacketAsync(I18NPackets.Msgi2(MessageType.Default, Game18NConstString.STeamHasCompletedTheHardcore,
                    14, leader.Name, boss));
            }

            // One member's failed payment costs neither the other members nor their families anything.
            var helped = new HashSet<long>();
            var payingHelpers = PayHelpersAsync(winners, helped);
            await Task.WhenAny(payingHelpers);
            var familyWinners = winners
                .Select(w => w.FamilyId is { } familyId ? new RaidWinner(familyId, w.CharacterId, helped.Contains(w.CharacterId)) : null)
                .OfType<RaidWinner>()
                .ToList();
            var paying = winners.Select(w => w.Session).ForEveryPlayerAtOnceAsync(async (member, player) =>
            {
                if (raid.Definition is { } limited)
                {
                    await raidWins.CountWinAsync(member, limited);
                }

                player.HasWonRaid = true;
                await gameEvents.RaiseAsync(new RaidMemberWonEvent(player, raid, _helpers.Contains(player.CharacterId)));
                if (raid.Definition is { } definition)
                {
                    await gameEvents.RaiseAsync(new ScriptedInstanceSucceededEvent(player, raid.Type, definition.Id));
                }
            });

            await Task.WhenAny(paying);
            if (Ranking(run, winners) is { } ranking)
            {
                foreach (var member in winners)
                {
                    await member.Session.SendPacketAsync(ranking);
                }
            }

            if (raid.Definition is { } won)
            {
                await messageBus.PublishAsync(new RaidWonEvent(familyWinners, won.Id, team.IsHardcore,
                    _falls.Count == 0,
                    run.BossFacedAt is { } facedAt && run.WonAt - facedAt <= BossRush));
            }

            await Task.WhenAll(payingHelpers, paying);
        }

        // Once the raid is over, each member leaves the team as they are sent back, and their HUD is cleared then.
        public async Task ReturnAsync(ClientSession session)
        {
            if (team.RaidRun is not { EndState: not null } run || !await raidTeams.ReleaseAsync(session, team))
            {
                await mapChangeService.BringHomeAsync(session);
                return;
            }

            await session.SendPacketsAsync(
            [
                TeamState(raid, Leader, NoLeader),
                new EventPacket { Type = EventPacketType.ClearTimeSpaceUI }
            ]);
            await mapChangeService.BringHomeAsync(session);
            if (team.Count > 0 && !run.Players().WherePlayer(p => team.IsMember(p.CharacterId)).Any())
            {
                await raidTeams.DissolveAsync(team, null);
            }
        }

        public Task MoveAsync(ClientSession session, MapInstance from, MapInstance room, short x, short y) =>
            mapChangeService.ChangeMapInstanceFromAsync(session, from.MapInstanceId, room.MapInstanceId, x, y);

        // Each member is brought back where they fell twice; a third fall takes them out of the team. A fall the
        // team has no life left for loses the raid.
        public async Task PlayerDownAsync(ScriptedInstanceRun run, PlayerComponentBundle player)
        {
            var falls = _falls.GetValueOrDefault(player.CharacterId) + 1;
            _falls[player.CharacterId] = falls;
            await teamBroadcast.TellAsync(team, null, Game18NConstString.TeammateDied, player.Name);
            await teamBroadcast.RefreshAsync(team);
            if (LivesLeft < 0)
            {
                _leavesAt[player.CharacterId] = clock.GetCurrentInstant().Plus(FallenLeaveDelay);
                run.RunOutOfLives();
                return;
            }

            await ShowCountersAsync(run, _ => true);

            if (falls <= RevivesPerRun)
            {
                _revivesAt[player.CharacterId] = clock.GetCurrentInstant().Plus(ReviveDelay);
                await player.SendPacketAsync(I18NPackets.Infoi(LivesLeft == 0 && !_helpers.Contains(player.CharacterId)
                    ? Game18NConstString.MessageRevivedInTwentySecondWithNoMoreDeathsDuringRaid
                    : falls < RevivesPerRun
                        ? Game18NConstString.MessageRevivedInTwentySecondWithAnotherDeathAvailable
                        : Game18NConstString.MessageRevivedInTwentySecondWithNoMoreDeathsAvailable));
                return;
            }

            if (sessionRegistry.GetSessionByCharacterId(player.CharacterId) is not { HasPlayerEntity: true } session)
            {
                return;
            }

            run.StoodUp(player.CharacterId);
            await raidTeams.RemoveAsync(session, team, Game18NConstString.PlayerHasLeftTeam, true);
            await session.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.FinishedLives));
        }

        private async Task ReviveDueAsync(ScriptedInstanceRun run)
        {
            var now = clock.GetCurrentInstant();
            foreach (var (characterId, _) in _revivesAt.Where(s => s.Value <= now).ToList())
            {
                // A member the team is taking through a door is in neither room for a moment: the next tick finds them.
                if (run.Players().WherePlayer(p => p.CharacterId == characterId).FirstOrDefault() is not { } session)
                {
                    if (!team.IsMember(characterId))
                    {
                        _revivesAt.Remove(characterId);
                    }

                    continue;
                }

                _revivesAt.Remove(characterId);
                run.StoodUp(characterId);
                await session.Character.ReviveAsync(fully: true);
            }
        }

        // Whoever fell with no life left goes about a second before the rest of the team.
        private async Task SendFallenOutAsync(ScriptedInstanceRun run)
        {
            var now = clock.GetCurrentInstant();
            foreach (var (characterId, _) in _leavesAt.Where(l => l.Value <= now).ToList())
            {
                _leavesAt.Remove(characterId);
                if (run.Players().WherePlayer(p => p.CharacterId == characterId).FirstOrDefault() is { } session)
                {
                    await MessageAsync(session, Game18NConstString.DiedAndLeftTeam);
                    await ReturnAsync(session);
                }
            }
        }

        // Every member's HP and MP, to the members inside, about once a second until they are sent back. A member
        // down when the boss falls still stands up in time for the loot.
        public async Task HudTickAsync(ScriptedInstanceRun run)
        {
            if (run.EndState is null or EndStateType.Success)
            {
                await ReviveDueAsync(run);
            }

            await SendFallenOutAsync(run);

            var inside = run.Players().WherePlayer(p => team.IsMember(p.CharacterId)).ToList();
            if (inside.Count == 0)
            {
                return;
            }

            var stats = teamBroadcast.MemberStats(team).ToList();
            await inside.ForEachPlayerAsync((session, _) => session.SendPacketsAsync(stats));
        }

        // The start banner and the team's HUD reach each member once, on their first room; the counters on every room.
        public async Task ArrivedAsync(ScriptedInstanceRun run, ClientSession session, int room)
        {
            var first = _arrived.Add(session.Character.CharacterId);
            if (first)
            {
                await session.SendPacketAsync(new RaidbfPacket { Type = RaidBannerType.Started, Unknown = HudValue(raid) });
            }

            await session.SendPacketAsync(Counters(run, room));
            if (!first)
            {
                return;
            }

            var packets = new List<IPacket>();
            if (raid.Definition?.IsAct6 != true)
            {
                packets.Add(TeamState(raid, InTeam, 0));
            }

            packets.Add(teamBroadcast.TeamWindow(team));
            packets.Add(TeamState(raid, Inside, 0));
            packets.Add(HudShownState(raid));
            packets.AddRange(teamBroadcast.MemberStats(team));
            await session.SendPacketsAsync(packets);
        }

        public Task LockerChangedAsync(ScriptedInstanceRun run, int room) => ShowCountersAsync(run, r => r == room);

        public async Task GoalCountedAsync(ScriptedInstanceRun run, int room)
        {
            await run.Players().ForEachPlayerAsync((session, _) =>
                RoomOf(run, session) == room ? MessageAsync(session, Game18NConstString.NewGoal) : Task.CompletedTask);
        }

        private async Task ShowCountersAsync(ScriptedInstanceRun run, Func<int, bool> inRoom)
        {
            await run.Players().ForEachPlayerAsync((session, _) => RoomOf(run, session) is { } room && inRoom(room)
                ? session.SendPacketAsync(Counters(run, room))
                : Task.CompletedTask);
        }

        private RaidmbfPacket Counters(ScriptedInstanceRun run, int room)
        {
            var (goal, left) = run.LockerOf(room);
            var (levers, leversLeft) = run.LeversOf(room);
            return new RaidmbfPacket
            {
                MonsterGoal = goal,
                MonstersLeft = left,
                SecondGoal = levers,
                SecondGoalLeft = leversLeft,
                LivesLeft = (short)Math.Max(0, LivesLeft),
                Lives = _lives,
                Unknown = HudValue(raid)
            };
        }

        private static int? RoomOf(ScriptedInstanceRun run, ClientSession session) =>
            run.Rooms.Where(r => r.Value == session.Character.MapInstance.MapInstanceId)
                .Select(r => (int?)r.Key)
                .FirstOrDefault();

        // The winners above the recommended level who helped in this raid for the first time today.
        private async Task PayHelpersAsync(IReadOnlyCollection<Winner> winners, HashSet<long> helped)
        {
            if (raid.Definition is not { } definition)
            {
                return;
            }

            var recommended = winners.Count(w => !w.IsHelper);
            await winners.Where(w => w.IsHelper).Select(w => w.Session).ForEachPlayerAsync(async (_, helper) =>
            {
                if (!raidHelpService.TryRecord(helper, definition.Id))
                {
                    return;
                }

                helped.Add(helper.CharacterId);
                if (recommended < RecommendedWinnersForHelpers)
                {
                    return;
                }

                foreach (var gift in definition.HelperItems)
                {
                    await itemDelivery.GiveAsync(helper, itemProvider.Create(gift.VNum, gift.Amount));
                }
            });
        }

        // The players who did the most damage to the boss whose death won the raid, highest first. Only players
        // still in the raid are shown; null when none of them hit the boss.
        private static HcscorePacket? Ranking(ScriptedInstanceRun run, IReadOnlyCollection<Winner> winners)
        {
            if (run.WinningKillDamage is not { } damage)
            {
                return null;
            }

            var ranked = damage.Ranking()
                .Select(hits => winners.FirstOrDefault(w => w.CharacterId == hits.CharacterId)?.Session.TryGetCharacter(out var player) == true
                    ? new HcscoreSubPacket
                    {
                        Morph = Morph(player),
                        Class = player.Class,
                        Name = player.Name,
                        Gender = player.Gender,
                        Score = (int)Math.Min(int.MaxValue, hits.Score),
                        DamagePercent = damage.PercentOf(hits)
                    }
                    : null)
                .OfType<HcscoreSubPacket>()
                .Take(RankedPlayers)
                .ToList<HcscoreSubPacket?>();
            return ranked.Count == 0 ? null : new HcscorePacket { Ranking = ranked };
        }

        private Winner? Winning(ClientSession session) => session.TryGetCharacter(out var player)
            ? new Winner(session, player.CharacterId, player.Family?.FamilyId, _helpers.Contains(player.CharacterId))
            : null;

        // A winner as they were when the boss fell: anyone can leave while the others are paid.
        private sealed record Winner(ClientSession Session, long CharacterId, long? FamilyId, bool IsHelper);
    }
}
