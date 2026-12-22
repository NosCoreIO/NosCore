//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Arena;
using NosCore.Packets.ServerPackets.UI;
using NodaTime;
using NosCore.GameObject.Services.EventService;
using System.Globalization;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.TalentArenaService
{
    // One match: who fights for each side, in what order, and the score. The script decides
    // when bouts start and end; this carries them out and draws the arena windows.
    public sealed class TalentArenaMatch(ScriptedInstanceDefinition definition, ArenaKind kind,
        IReadOnlyList<TalentArenaSeat> zenas, IReadOnlyList<TalentArenaSeat> erenia,
        ISessionRegistry sessionRegistry, IMapChangeService mapChangeService, IBuffService buffService, IClock clock,
        IItemDeliveryService itemDelivery, IItemGenerationService itemGenerationService, ITalentArenaMatchCatalog catalog,
        IPartnerSpecialistService partnerSpecialistService, IPetSkillBarService petSkillBarService,
        IMateBlessingService mateBlessingService, IPartnerSkillCatalog partnerSkillCatalog) : IInstanceRunHost
    {
        private readonly List<Fighter> _fighters = zenas.Select((s, i) => new Fighter(s, ArenaTeamType.Zenas, (byte)i))
            .Concat(erenia.Select((s, i) => new Fighter(s, ArenaTeamType.Erenia, (byte)i))).ToList();
        private readonly Dictionary<ArenaTeamType, int> _wins = new() { [ArenaTeamType.Zenas] = 0, [ArenaTeamType.Erenia] = 0 };
        private readonly Dictionary<ArenaTeamType, int> _calls = new() { [ArenaTeamType.Zenas] = 0, [ArenaTeamType.Erenia] = 0 };
        private readonly Dictionary<long, (Guid MapInstanceId, short X, short Y)> _spectators = new();
        private TimeSpan _roundEndsAt;

        public string Name => "talent arena";

        public ArenaKind Kind => kind;

        public bool StartsOnFirstEntry => false;

        // Fighters start even: nothing cast before the match comes in with them, and the team's
        // pets and partners go home.
        public async Task EnterAsync(ScriptedInstanceRun run)
        {
            var ring = run.Rooms[definition.Rooms[0].Key];
            foreach (var fighter in _fighters)
            {
                if (Session(fighter.CharacterId) is not { } session)
                {
                    fighter.Defeated = true;
                    fighter.Left = true;
                    continue;
                }

                var player = session.Character;
                if (kind == ArenaKind.Masters)
                {
                    player.MasterTicket = Math.Max(0, player.MasterTicket - 1);
                }

                await buffService.ClearAsync(player);
                if (!player.IsAlive)
                {
                    await player.ReviveAsync(fully: true);
                }

                var sentHome = await player.OnMapAsync(async () =>
                {
                    var team = player.Mates.Values.Where(m => m.IsTeamMember).ToList();
                    foreach (var mate in team)
                    {
                        await partnerSpecialistService.UntransformAsync(player, mate);
                        mate.IsTeamMember = false;
                    }

                    player.Hp = player.MaxHp;
                    player.Mp = player.MaxMp;
                    player.TalentArenaTeam = fighter.Team;
                    player.InTalentArenaRing = false;
                    return team.Count > 0;
                });
                var entry = Side(fighter.Team).Entry;
                await session.SendPacketAsync(new TeamArenaClosePacket());
                await mapChangeService.ChangeMapInstanceAsync(session, ring, entry.X, (short)(entry.Y + fighter.Order * 2));
                if (sentHome)
                {
                    await session.SendPacketsAsync(player.GenerateMateRoster(partnerSkillCatalog));
                    await petSkillBarService.RefreshAsync(player);
                    await mateBlessingService.BlessAsync(player);
                }

                await session.SendPacketAsync(Scores(TaWindowMode.Open));
                await session.SendPacketAsync(Lists(fighter.Team, TaWindowMode.Open));
                await session.SendPacketAsync(new TaSvPacket { IsHidden = false });
                await session.SendPacketAsync(new TaStPacket { Type = TaStType.Watch });
                await session.SendPacketAsync(new TaPnPacket { Position = (byte)(fighter.Order + 1) });
                await session.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, fighter.Team == ArenaTeamType.Zenas ? Game18NConstString.Zenas : Game18NConstString.Erenia));
            }
        }

        public bool Fights(string name) => _fighters.Any(f => !f.Left
            && string.Equals(Session(f.CharacterId)?.Character.Name, name, StringComparison.OrdinalIgnoreCase));

        // Spectators watch from the stands, seeing the match from Zenas' side.
        public async Task WatchAsync(ScriptedInstanceRun run, ClientSession session)
        {
            var player = session.Character;
            _spectators[player.CharacterId] = (player.MapInstanceId, player.PositionX, player.PositionY);
            var ring = run.Rooms[definition.Rooms[0].Key];
            await mapChangeService.ChangeMapInstanceAsync(session, ring, definition.StartX, definition.StartY);
            await session.SendPacketAsync(Scores(TaWindowMode.Open));
            var secondsLeft = (int)Math.Ceiling((_roundEndsAt - run.Elapsed).TotalSeconds);
            if (secondsLeft > 0)
            {
                await session.SendPacketAsync(Scores(TaWindowMode.Clock, secondsLeft));
            }

            await session.SendPacketAsync(Lists(ArenaTeamType.Zenas, TaWindowMode.Open));
            await session.SendPacketAsync(new TawSvPacket { IsHidden = false });
            await session.SendPacketAsync(new TaFcPacket { Side = ArenaSideType.Own, CharacterId = Fighting(ArenaTeamType.Zenas) });
            await session.SendPacketAsync(new TaFcPacket { Side = ArenaSideType.Opponent, CharacterId = Fighting(ArenaTeamType.Erenia) });
        }

        private long Fighting(ArenaTeamType team) =>
            _fighters.Find(f => f.Team == team && f.InRing && !f.Defeated)?.CharacterId ?? 0;

        public BoutSide Side(ArenaTeamType team) => definition.Sides[team == ArenaTeamType.Zenas ? 0 : 1];

        public bool CallFighters(ScriptedInstanceRun run, MapInstance room)
        {
            var zenas = Next(ArenaTeamType.Zenas);
            var erenia = Next(ArenaTeamType.Erenia);
            if (zenas == null || erenia == null)
            {
                return false;
            }

            var called = new[] { zenas, erenia }.Where(f => !f.InRing).ToList();
            foreach (var fighter in called)
            {
                fighter.InRing = true;
                fighter.Call = null;
            }

            run.Queue(() => StartBoutAsync(room, called));
            return true;
        }

        public void OpenBout(ScriptedInstanceRun run, MapInstance room)
        {
            foreach (var fighter in _fighters.Where(f => f.InRing && !f.Defeated))
            {
                if (Session(fighter.CharacterId) is { } session)
                {
                    session.Character.InTalentArenaRing = true;
                }
            }
        }

        public int FightersStanding(ScriptedInstanceRun run, MapInstance room) => _fighters.Count(f => f.InRing && !f.Defeated);

        public void EndBout(ScriptedInstanceRun run, MapInstance room)
        {
            foreach (var fighter in _fighters.Where(f => f.InRing && !f.Defeated).ToList())
            {
                Fall(fighter, givesWin: false);
                run.Queue(() => BenchAsync(run, fighter, null));
            }
        }

        public Task CountdownAsync(ScriptedInstanceRun run, MapInstance room, TimeSpan length)
        {
            _roundEndsAt = run.Elapsed + length;
            return room.SendPacketAsync(Scores(TaWindowMode.Clock, (int)length.TotalSeconds));
        }

        public async Task PlayerDownAsync(ScriptedInstanceRun run, PlayerComponentBundle player)
        {
            var fighter = _fighters.Find(f => f.CharacterId == player.CharacterId);
            if (fighter is { Call: not null })
            {
                await EndCallAsync(run, fighter);
                return;
            }

            if (fighter is not { InRing: true, Defeated: false })
            {
                await StandUpAsync(run, player);
                return;
            }

            var winner = Fall(fighter, givesWin: true);
            await BenchAsync(run, fighter, winner);
        }

        public async Task TickAsync(ScriptedInstanceRun run)
        {
            foreach (var fighter in _fighters.Where(f => !f.Defeated && !f.Left))
            {
                if (Session(fighter.CharacterId) is { } session && run.Rooms.Values.Contains(session.Character.MapInstanceId))
                {
                    continue;
                }

                fighter.Left = true;
                if (fighter.InRing)
                {
                    Fall(fighter, givesWin: true);
                }

                fighter.Defeated = true;
            }

            foreach (var called in _fighters.Where(f => f.Call != null).ToList())
            {
                if (called.Call is { } call)
                {
                    await AdvanceCallAsync(run, called, call);
                }
            }

            if (_fighters.Any(f => f.InRing && !f.Defeated))
            {
                await run.BroadcastAsync(Bars());
            }
        }

        public async Task CallAsync(ScriptedInstanceRun run, PlayerComponentBundle player, byte calledIndex)
        {
            var caller = _fighters.Find(f => f.CharacterId == player.CharacterId);
            if (caller == null || !player.InTalentArenaRing)
            {
                return;
            }

            var target = TalentArenaRules.CallTarget(_fighters.Select(f => new TalentArenaFighter(f.CharacterId, f.Team, f.Order, f.InRing,
                f.Defeated, f.Call != null)).ToList(), caller.CharacterId, calledIndex, _calls[caller.Team]);
            var called = _fighters.Find(f => f.CharacterId == target);
            if (called == null || Session(called.CharacterId) is not { } session
                || !run.Rooms.Values.Contains(session.Character.MapInstanceId))
            {
                return;
            }

            _calls[caller.Team]++;
            called.Call = new Call(run.Elapsed + TalentArenaRules.CallDelay);
            await run.BroadcastAsync(player.GenerateEff(TalentArenaRules.CallEffect));
            await SendListsAsync(run);
            await session.SendPacketAsync(Called((int)TalentArenaRules.CallDelay.TotalSeconds));
        }

        private async Task AdvanceCallAsync(ScriptedInstanceRun run, Fighter called, Call call)
        {
            var caller = _fighters.Find(f => f.Team == called.Team && f.InRing && !f.Defeated);
            if (caller == null || Session(called.CharacterId) is not { } session
                || !run.Rooms.Values.Contains(session.Character.MapInstanceId))
            {
                await EndCallAsync(run, called);
                return;
            }

            if (call.EndsAt is { } endsAt)
            {
                if (run.Elapsed >= endsAt)
                {
                    await EndCallAsync(run, called);
                }

                return;
            }

            var secondsLeft = (int)Math.Ceiling((call.ArrivesAt - run.Elapsed).TotalSeconds);
            if (secondsLeft > 0)
            {
                await session.SendPacketAsync(Called(secondsLeft));
                return;
            }

            if (Session(caller.CharacterId)?.Character is not { } callerPlayer)
            {
                await EndCallAsync(run, called);
                return;
            }

            call.EndsAt = run.Elapsed + TalentArenaRules.CallLength;
            var player = session.Character;
            player.InTalentArenaRing = true;
            await player.TeleportAsync(callerPlayer.PositionX, callerPlayer.PositionY);
            await run.BroadcastAsync(new TaTPacket { CharacterId = called.CharacterId, Seconds = (int)TalentArenaRules.CallLength.TotalSeconds });
            await session.SendPacketAsync(new TaStPacket { Type = TaStType.Nothing });
        }

        private async Task EndCallAsync(ScriptedInstanceRun run, Fighter called)
        {
            called.Call = null;
            if (Session(called.CharacterId) is not { } session || !run.Rooms.Values.Contains(session.Character.MapInstanceId))
            {
                return;
            }

            var player = session.Character;
            player.InTalentArenaRing = false;
            if (run.IsDown(player.CharacterId))
            {
                await StandUpAsync(run, player);
            }

            var bench = Side(called.Team).Bench;
            await player.TeleportAsync(bench.X, bench.Y);
            await session.SendPacketAsync(new TaStPacket { Type = TaStType.Watch });
        }

        private async Task SendListsAsync(ScriptedInstanceRun run)
        {
            foreach (var session in run.Players())
            {
                await session.SendPacketAsync(Lists(session.Character.TalentArenaTeam ?? ArenaTeamType.Zenas, TaWindowMode.Update));
            }
        }

        private static MsgiPacket Called(int seconds) =>
            I18NPackets.Msgi(MessageType.Default, Game18NConstString.CalledByAnotherParticipant, 4, seconds);

        public Task ClosedAsync(ScriptedInstanceRun run)
        {
            catalog.Remove(run);
            return Task.CompletedTask;
        }

        public async Task EndedAsync(ScriptedInstanceRun run, EndStateType state)
        {
            catalog.Remove(run);
            var result = TalentArenaRules.Result(_fighters.Select(f => (f.Team, f.Defeated)).ToList()) ?? ArenaResultType.Draw;
            foreach (var fighter in _fighters.Where(f => !f.Left))
            {
                if (Session(fighter.CharacterId) is not { } session || !run.Rooms.Values.Contains(session.Character.MapInstanceId))
                {
                    continue;
                }

                session.Character.InTalentArenaRing = false;
                await session.SendPacketAsync(Scores(TaWindowMode.Update));
                await session.SendPacketAsync(Lists(fighter.Team, TaWindowMode.Update));
                await session.SendPacketAsync(new TaFPacket
                {
                    Result = result,
                    TeamType = fighter.Team,
                    Won = _wins[fighter.Team],
                    LivesLeft = Lives(fighter.Team),
                    CallsLeft = CallsLeft(fighter.Team),
                    OpponentWon = _wins[TalentArenaRules.Opponent(fighter.Team)],
                    OpponentLivesLeft = Lives(TalentArenaRules.Opponent(fighter.Team)),
                    OpponentCallsLeft = CallsLeft(TalentArenaRules.Opponent(fighter.Team)),
                });
                if (kind == ArenaKind.Masters)
                {
                    var points = 0;
                    var now = clock.GetCurrentInstant();
                    session.Character.Update((ref ArenaRecordComponent record) => points = TalentArenaRules.RecordMasters(ref record, fighter.Team, result, now));
                    if (points > 0)
                    {
                        await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.PointsEarned, 4, points));
                    }

                    continue;
                }

                var won = TalentArenaRules.Won(fighter.Team, result);
                session.Character.Update((ref ArenaRecordComponent record) => TalentArenaRules.Record(ref record, fighter.Team, result));
                foreach (var gift in won ? definition.GiftItems : definition.ConsolationItems)
                {
                    await RewardAsync(session.Character, gift.VNum, gift.Amount);
                }
            }

            foreach (var fighter in _fighters.Where(f => f.Left))
            {
                if (Session(fighter.CharacterId) is { } session)
                {
                    if (kind == ArenaKind.Talents)
                    {
                        session.Character.TalentSurrender++;
                    }

                    session.Character.TalentArenaTeam = null;
                    session.Character.InTalentArenaRing = false;
                }
            }
        }

        public async Task ReturnAsync(ClientSession session)
        {
            var player = session.Character;
            player.TalentArenaTeam = null;
            player.InTalentArenaRing = false;
            if (!player.IsAlive)
            {
                await player.ReviveAsync(fully: true);
            }

            if (_spectators.Remove(player.CharacterId, out var stand))
            {
                await session.SendPacketAsync(Scores(TaWindowMode.Close));
                await session.SendPacketAsync(Lists(ArenaTeamType.Zenas, TaWindowMode.Close));
                await session.SendPacketAsync(new TawSvPacket { IsHidden = true });
                await session.SendPacketAsync(new TeamArenaClosePacket());
                await mapChangeService.ChangeMapInstanceAsync(session, stand.MapInstanceId, stand.X, stand.Y);
                return;
            }

            if (_fighters.Find(f => f.CharacterId == player.CharacterId) is not { } fighter)
            {
                await mapChangeService.ChangeMapAsync(session, player.MapId, player.MapX, player.MapY);
                return;
            }

            await buffService.ClearAsync(player);
            await session.SendPacketAsync(Scores(TaWindowMode.Close));
            await session.SendPacketAsync(Lists(fighter.Team, TaWindowMode.Close));
            await session.SendPacketAsync(new TaSvPacket { IsHidden = true });
            await session.SendPacketAsync(new TeamArenaClosePacket());
            await mapChangeService.ChangeMapInstanceAsync(session, fighter.ReturnMapInstanceId, fighter.ReturnX, fighter.ReturnY);
        }

        // A fighter knocked out or gone gives the bout to the other side; one still standing when
        // time runs out gives it to nobody.
        private Fighter? Fall(Fighter fighter, bool givesWin)
        {
            var winner = givesWin ? _fighters.Find(f => f.InRing && !f.Defeated && f.Team != fighter.Team) : null;
            fighter.Defeated = true;
            fighter.InRing = false;
            if (winner != null)
            {
                _wins[winner.Team]++;
            }

            return winner;
        }

        private async Task StartBoutAsync(MapInstance room, List<Fighter> called)
        {
            foreach (var fighter in called)
            {
                if (Session(fighter.CharacterId) is { } session)
                {
                    var ring = Side(fighter.Team).Ring;
                    await session.Character.TeleportAsync(ring.X, ring.Y);
                }
            }

            foreach (var session in SessionsOn(room.MapInstanceId))
            {
                var team = session.Character.TalentArenaTeam ?? ArenaTeamType.Zenas;
                var own = Next(team);
                var opponent = Next(TalentArenaRules.Opponent(team));
                await session.SendPacketAsync(Lists(team, TaWindowMode.Update));
                await session.SendPacketAsync(new TaFcPacket { Side = ArenaSideType.Own, CharacterId = own?.CharacterId ?? 0 });
                await session.SendPacketAsync(new TaFcPacket { Side = ArenaSideType.Opponent, CharacterId = opponent?.CharacterId ?? 0 });
                if (!_spectators.ContainsKey(session.Character.CharacterId))
                {
                    await session.SendPacketAsync(new TaStPacket
                    {
                        Type = own?.CharacterId == session.Character.CharacterId ? TaStType.Call : TaStType.Watch,
                    });
                }
                await session.SendPacketAsync(Scores(TaWindowMode.Update));
                await session.SendPacketAsync(new TaSPacket());
            }
        }

        private async Task BenchAsync(ScriptedInstanceRun run, Fighter fighter, Fighter? winner)
        {
            foreach (var spectator in run.Players().Where(s => _spectators.ContainsKey(s.Character.CharacterId)))
            {
                await spectator.SendPacketAsync(new TawDPacket { CharacterId = fighter.CharacterId });
            }

            if (Session(fighter.CharacterId) is not { } session || !run.Rooms.Values.Contains(session.Character.MapInstanceId))
            {
                return;
            }

            var player = session.Character;
            await StandUpAsync(run, player);
            var bench = Side(fighter.Team).Bench;
            await player.TeleportAsync(bench.X, bench.Y);
            if (winner != null && Session(winner.CharacterId) is { } winnerSession)
            {
                await run.BroadcastAsync(I18NPackets.Msgi2(MessageType.Default, Game18NConstString.PlayerHasDefeteadPlayerX,
                    2, winnerSession.Character.Name, player.Name));
            }
        }

        private static async Task StandUpAsync(ScriptedInstanceRun run, PlayerComponentBundle player)
        {
            player.InTalentArenaRing = false;
            await player.ReviveAsync(fully: true);
            run.StoodUp(player.CharacterId);
        }

        private Fighter? Next(ArenaTeamType team) =>
            _fighters.Where(f => f.Team == team && !f.Defeated).OrderBy(f => f.Order).FirstOrDefault();

        private int Lives(ArenaTeamType team) => _fighters.Count(f => f.Team == team && !f.Defeated);

        public TaMPacket Scores(TaWindowMode mode, int seconds = 0) => new()
        {
            Type = mode,
            ZenasScore = _wins[ArenaTeamType.Zenas],
            EreniaScore = _wins[ArenaTeamType.Erenia],
            TimeRemaining = seconds,
            IsArenaOfMasters = kind == ArenaKind.Masters,
        };

        private int CallsLeft(ArenaTeamType team) => TalentArenaRules.CallsPerTeam - _calls[team];

        public TaPPacket Lists(ArenaTeamType team, TaWindowMode mode) => new()
        {
            Type = mode,
            TeamType = team,
            CallsLeft = CallsLeft(team),
            OpponentCallsLeft = CallsLeft(TalentArenaRules.Opponent(team)),
            Fighters = Slots(team).Select(f => f == null || Session(f.CharacterId)?.Character is not { } p
                    ? new TaPSubPacket()
                    : new TaPSubPacket
                    {
                        IsAlive = !f.Defeated,
                        CharacterId = f.CharacterId,
                        Class = p.Class,
                        Gender = p.Gender,
                        Morph = 0,
                    })
                .ToList<TaPSubPacket?>(),
        };

        private TaPsPacket Bars() => new()
        {
            Fighters = Slots(ArenaTeamType.Zenas).Select(f => f == null || Session(f.CharacterId)?.Character is not { } p
                    ? new TaPsSubPacket()
                    : new TaPsSubPacket
                    {
                        CharacterId = f.CharacterId,
                        HpPercent = p.MaxHp == 0 ? 0 : (int)(p.Hp * 100L / p.MaxHp),
                        MpPercent = p.MaxMp == 0 ? 0 : (int)(p.Mp * 100L / p.MaxMp),
                    })
                .ToList<TaPsSubPacket?>(),
        };

        // Own team first, each in fighting order, three slots per team.
        private IEnumerable<Fighter?> Slots(ArenaTeamType team) =>
            new[] { team, TalentArenaRules.Opponent(team) }.SelectMany(t => Enumerable.Range(0, TalentArenaTeams.TeamSize)
                .Select(order => _fighters.Find(f => f.Team == t && f.Order == order)));

        private ClientSession? Session(long characterId) => sessionRegistry.GetSessionByCharacterId(characterId);

        private IEnumerable<ClientSession> SessionsOn(Guid mapInstanceId) =>
            sessionRegistry.GetClientSessionsByMapInstance(mapInstanceId).Where(s => s.HasPlayerEntity);

        private Task RewardAsync(PlayerComponentBundle player, short vnum, short amount) =>
            itemDelivery.DeliverAsync(player, itemGenerationService.Create(vnum, amount), ItemOverflow.Refuse,
                player.GenerateSayi(SayColorType.Green, Game18NConstString.RewardFromArenaTalents, 2, vnum.ToString(), amount));

        private sealed class Fighter(TalentArenaSeat seat, ArenaTeamType team, byte order)
        {
            public long CharacterId { get; } = seat.CharacterId;

            public Guid ReturnMapInstanceId { get; } = seat.ReturnMapInstanceId;

            public short ReturnX { get; } = seat.ReturnX;

            public short ReturnY { get; } = seat.ReturnY;

            public ArenaTeamType Team { get; } = team;

            public byte Order { get; } = order;

            public bool InRing { get; set; }

            public bool Defeated { get; set; }

            public bool Left { get; set; }

            // Set while a teammate's call brings this fighter into the ring.
            public Call? Call { get; set; }
        }

        private sealed class Call(TimeSpan arrivesAt)
        {
            public TimeSpan ArrivesAt { get; } = arrivesAt;

            public TimeSpan? EndsAt { get; set; }
        }
    }
}
