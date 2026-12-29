//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Arena;
using NosCore.Packets.ServerPackets.Map;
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
        IMateBlessingService mateBlessingService, IPartnerSkillCatalog partnerSkillCatalog, IRandomProvider random,
        ICardCatalog cardCatalog, IPenaltyService penaltyService) : IInstanceRunHost
    {
        private readonly List<TalentArenaFighter> _fighters = zenas.Select(s => new TalentArenaFighter(s, ArenaTeamType.Zenas))
            .Concat(erenia.Select(s => new TalentArenaFighter(s, ArenaTeamType.Erenia))).ToList();
        private readonly Dictionary<ArenaTeamType, int> _wins = new() { [ArenaTeamType.Zenas] = 0, [ArenaTeamType.Erenia] = 0 };
        private readonly Dictionary<ArenaTeamType, int> _calls = new() { [ArenaTeamType.Zenas] = 0, [ArenaTeamType.Erenia] = 0 };
        private readonly Dictionary<long, (Guid MapInstanceId, short X, short Y)> _spectators = new();
        private readonly FallPlayback _falls = new(clock);
        private readonly Dictionary<ArenaTeamType, CardDto?> _combinations = [];
        private TalentArenaOrder? _order;
        private TimeSpan _roundEndsAt;

        private TalentArenaOrder Order => _order ??= new TalentArenaOrder(_fighters, Side);

        public string Name => "talent arena";

        public ArenaKind Kind => kind;

        public bool StartsOnFirstEntry => false;

        // Fighters start even: nothing cast before the match comes in with them, and the team's
        // pets and partners go home.
        public async Task EnterAsync(ScriptedInstanceRun run)
        {
            var ring = run.Rooms[definition.Rooms[0].Key];
            var present = _fighters.Select(f => Session(f.CharacterId)).OfType<ClientSession>().Characters()
                .Where(p => p.MapInstance?.MapInstanceType == MapInstanceType.ArenaInstance)
                .ToDictionary(p => p.CharacterId, p => p.Name);
            foreach (var fighter in _fighters)
            {
                if (present.TryGetValue(fighter.CharacterId, out var name))
                {
                    fighter.Name = name;
                }
                else
                {
                    fighter.TryFire(FighterTrigger.Leave);
                }
            }

            var entering = _fighters.Where(f => f.State != FighterState.Left).ToList();
            foreach (var team in entering.GroupBy(f => f.Team))
            {
                var combination = TalentArenaTeams.CombinationOf(team.Select(f => Session(f.CharacterId)).OfType<ClientSession>().Characters().Select(p => p.Class).ToList());
                _combinations[team.Key] = combination == CardTrigger.None ? null : cardCatalog.GetTriggeredCard(combination);
            }

            await entering.Select(f => Session(f.CharacterId)).OfType<ClientSession>().ForEachPlayerAsync(async (session, player) =>
            {
                var fighter = entering.First(f => f.CharacterId == player.CharacterId);
                if (kind == ArenaKind.Masters)
                {
                    player.MasterTicket = Math.Max(0, player.MasterTicket - 1);
                }
                else
                {
                    player.RefillTalentEntriesIfDue(clock.GetCurrentInstant());
                    player.TalentEntriesLeft = Math.Max(0, player.TalentEntriesLeft - 1);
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
                        mate.TryGoHome();
                    }

                    player.Hp = player.MaxHp;
                    player.Mp = player.MaxMp;
                    player.TalentArenaTeam = fighter.Team;
                    player.InTalentArenaRing = false;
                    return team.Count > 0;
                });
                var entry = Side(fighter.Team).Entry;
                await session.SendPacketAsync(new TeamArenaClosePacket());
                var line = _fighters.Where(f => f.Team == fighter.Team).ToList().IndexOf(fighter);
                await mapChangeService.ChangeMapInstanceAsync(session, ring, entry.X, (short)(entry.Y + line * 2));
                if (sentHome)
                {
                    await session.SendPacketsAsync(player.GenerateMateRoster(partnerSkillCatalog));
                    await petSkillBarService.RefreshAsync(player);
                    await mateBlessingService.BlessAsync(player);
                }

                // The ring closes when whoever came first leaves again, and then nobody else gets in.
                if (player.MapInstanceId != ring)
                {
                    if (kind == ArenaKind.Masters)
                    {
                        player.MasterTicket++;
                    }
                    else
                    {
                        player.TalentEntriesLeft++;
                    }

                    return;
                }

                await CombineAsync(fighter, player);
                await session.SendPacketAsync(Scores(TaWindowMode.Open));
                await session.SendPacketAsync(Lists(fighter.Team, TaWindowMode.Open));
                await session.SendPacketAsync(new TaSvPacket { IsHidden = false });
                await session.SendPacketAsync(new TaStPacket { Type = TaStType.Watch });
                await session.SendPacketsAsync(Order.Tiles());
                await session.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, fighter.Team == ArenaTeamType.Zenas ? Game18NConstString.Zenas : Game18NConstString.Erenia));
            });
        }

        // The card runs out before a long match does, so it is put back for as long as the fighter is in the match.
        private async Task CombineAsync(TalentArenaFighter fighter, PlayerComponentBundle player)
        {
            if (_combinations.GetValueOrDefault(fighter.Team) is { } card && !buffService.HasBuff(player, card.CardId))
            {
                await buffService.ApplyAsync(player, card, cardCatalog.GetCardBCards(card.CardId), player);
            }
        }

        public bool Fights(string name, RegionType reader) => _fighters.Any(f => f.State != FighterState.Left
            && Session(f.CharacterId)?.Character.Name is { } fighter
            && (string.Equals(fighter, name, StringComparison.OrdinalIgnoreCase) || fighter.IsShownAs(name, reader)));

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
            await session.SendPacketsAsync(Order.Tiles());
            await session.SendPacketAsync(new TaFcPacket { Side = ArenaSideType.Own, CharacterId = Fighting(ArenaTeamType.Zenas) });
            await session.SendPacketAsync(new TaFcPacket { Side = ArenaSideType.Opponent, CharacterId = Fighting(ArenaTeamType.Erenia) });
        }

        private long Fighting(ArenaTeamType team) =>
            _fighters.Find(f => f.Team == team && f.State == FighterState.Fighting)?.CharacterId ?? 0;

        public BoutSide Side(ArenaTeamType team) => definition.Sides[team == ArenaTeamType.Zenas ? 0 : 1];

        public bool CallFighters(ScriptedInstanceRun run, MapInstance room)
        {
            if (!Order.IsSettled)
            {
                var tiles = Order.Settle(random);
                run.Queue(() => AnnounceOrderAsync(run, tiles));
            }

            var zenas = Next(ArenaTeamType.Zenas);
            var erenia = Next(ArenaTeamType.Erenia);
            if (zenas == null || erenia == null)
            {
                return false;
            }

            var called = new[] { zenas, erenia }.Where(f => f.TryFire(FighterTrigger.Fight)).ToList();
            foreach (var session in called.Select(f => Session(f.CharacterId)).OfType<ClientSession>())
            {
                session.Character.InTalentArenaRing = false;
            }

            run.Queue(() => StartBoutAsync(room, called));
            return true;
        }

        public void OpenBout(ScriptedInstanceRun run, MapInstance room)
        {
            foreach (var fighter in _fighters.Where(f => f.State == FighterState.Fighting))
            {
                if (Session(fighter.CharacterId) is { } session)
                {
                    session.Character.InTalentArenaRing = true;
                }
            }
        }

        public int FightersStanding(ScriptedInstanceRun run, MapInstance room) => _fighters.Count(f => f.State == FighterState.Fighting);

        public void EndBout(ScriptedInstanceRun run, MapInstance room)
        {
            foreach (var fighter in _fighters.Where(f => f.State == FighterState.Fighting).ToList())
            {
                fighter.TryFire(FighterTrigger.Fall);
                run.Queue(() => BenchAsync(run, fighter, null));
            }
        }

        public async Task CountdownAsync(ScriptedInstanceRun run, MapInstance room, TimeSpan length)
        {
            _roundEndsAt = run.Elapsed + length;
            await room.SendPacketAsync(Scores(TaWindowMode.Clock, (int)length.TotalSeconds));
            if (!Order.IsSettled)
            {
                await AskForOrderAsync(run, (int)length.TotalMinutes);
            }
        }

        private static async Task AskForOrderAsync(ScriptedInstanceRun run, int minutes)
        {
            await run.Players().ForEachPlayerAsync(async (session, player) =>
            {
                if (minutes > 0)
                {
                    await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.AnotherMinuteToStartTheBattle, 4, minutes));
                    await session.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.AnotherMinuteToStartTheBattle, 4, minutes));
                }

                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ChoseSequenceOfPartecipantsOrItWillBeRandom));
                await session.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.ChoseSequenceOfPartecipantsOrItWillBeRandom));
            });
        }

        private async Task AnnounceOrderAsync(ScriptedInstanceRun run, IReadOnlyList<GroundEffectPacket> tiles)
        {
            await run.Players().ForEachPlayerAsync(async (session, player) =>
            {
                await session.SendPacketsAsync(tiles);
                if (_fighters.Find(f => f.CharacterId == player.CharacterId) is { Order: { } order })
                {
                    await session.SendPacketAsync(new TaPnPacket { Position = (byte)(order + 1) });
                }
            });
        }

        private async Task UpdateOrderAsync(ScriptedInstanceRun run)
        {
            var changed = Order.Update(f => !f.IsOut && Session(f.CharacterId)?.Character is { } player
                && run.Rooms.Values.Contains(player.MapInstanceId) ? (player.PositionX, player.PositionY) : null);
            if (changed.Count == 0)
            {
                return;
            }

            await run.Players().ForEachPlayerAsync((session, _) => session.SendPacketsAsync(changed));
            await SendListsAsync(run);
        }

        public async Task PlayerDownAsync(ScriptedInstanceRun run, PlayerComponentBundle player)
        {
            var fighter = _fighters.Find(f => f.CharacterId == player.CharacterId);
            if (fighter is { IsOnCall: true })
            {
                await EndCallAsync(run, fighter);
                return;
            }

            if (fighter is not { State: FighterState.Fighting })
            {
                await StandUpAsync(run, player);
                return;
            }

            var winner = GiveWinAgainst(fighter);
            fighter.TryFire(FighterTrigger.Fall);
            await BenchAsync(run, fighter, winner);
        }

        public async Task TickAsync(ScriptedInstanceRun run)
        {
            await _falls.ShowStandingUpAsync(run);
            foreach (var fighter in _fighters.Where(f => f.State != FighterState.Left))
            {
                if (Session(fighter.CharacterId) is { } session && run.Rooms.Values.Contains(session.Character.MapInstanceId))
                {
                    if (!fighter.IsOut)
                    {
                        await CombineAsync(fighter, session.Character);
                    }

                    continue;
                }

                if (fighter.State == FighterState.Fighting)
                {
                    GiveWinAgainst(fighter);
                }

                if (Session(fighter.CharacterId)?.Character is { TalentArenaTeam: not null } leaver)
                {
                    Surrender(leaver);
                }

                fighter.TryFire(FighterTrigger.Leave);
                await TellTeamAsync(run, fighter);
            }

            if (!Order.IsSettled)
            {
                await UpdateOrderAsync(run);
            }

            foreach (var called in _fighters.Where(f => f.IsOnCall).ToList())
            {
                await AdvanceCallAsync(run, called);
            }

            if (_fighters.Any(f => f.State == FighterState.Fighting))
            {
                await run.BroadcastAsync(Bars());
            }
        }

        private Task TellTeamAsync(ScriptedInstanceRun run, TalentArenaFighter gone) =>
            run.Players().ForEachPlayerAsync((session, player) => player.TalentArenaTeam == gone.Team
                ? session.SendPacketAsync(I18NPackets.Msgi2(MessageType.Default, Game18NConstString.LeftArenaTeam, 1, gone.Name))
                : Task.CompletedTask);

        public async Task CallAsync(ScriptedInstanceRun run, PlayerComponentBundle player, byte calledIndex)
        {
            var caller = _fighters.Find(f => f.CharacterId == player.CharacterId);
            if (caller == null || !player.InTalentArenaRing)
            {
                return;
            }

            var target = TalentArenaRules.CallTarget(_fighters, caller.CharacterId, calledIndex, _calls[caller.Team]);
            var called = _fighters.Find(f => f.CharacterId == target);
            if (called == null || Session(called.CharacterId) is not { } session
                || !run.Rooms.Values.Contains(session.Character.MapInstanceId)
                || !called.TryCall(run.Elapsed + TalentArenaRules.CallDelay))
            {
                return;
            }

            _calls[caller.Team]++;
            await run.BroadcastAsync(player.GenerateEff(TalentArenaRules.CallEffect));
            await SendListsAsync(run);
            await session.SendPacketAsync(Called((int)TalentArenaRules.CallDelay.TotalSeconds));
        }

        private async Task AdvanceCallAsync(ScriptedInstanceRun run, TalentArenaFighter called)
        {
            var caller = _fighters.Find(f => f.Team == called.Team && f.State == FighterState.Fighting);
            if (caller == null || Session(called.CharacterId) is not { } session
                || !run.Rooms.Values.Contains(session.Character.MapInstanceId))
            {
                await EndCallAsync(run, called);
                return;
            }

            if (called.State == FighterState.Helping)
            {
                if (run.Elapsed >= called.CallMovesOnAt)
                {
                    await EndCallAsync(run, called);
                }

                return;
            }

            var secondsLeft = (int)Math.Ceiling((called.CallMovesOnAt - run.Elapsed).TotalSeconds);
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

            called.TryArrive(run.Elapsed + TalentArenaRules.CallLength);
            var player = session.Character;
            player.InTalentArenaRing = true;
            await player.TeleportAsync(callerPlayer.PositionX, callerPlayer.PositionY);
            await run.BroadcastAsync(new TaTPacket { CharacterId = called.CharacterId, Seconds = (int)TalentArenaRules.CallLength.TotalSeconds });
            await session.SendPacketAsync(new TaStPacket { Type = TaStType.Nothing });
        }

        private async Task EndCallAsync(ScriptedInstanceRun run, TalentArenaFighter called)
        {
            called.TryFire(FighterTrigger.EndCall);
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
            await run.Players().ForEachPlayerAsync((_, player) =>
                player.SendPacketAsync(Lists(player.TalentArenaTeam ?? ArenaTeamType.Zenas, TaWindowMode.Update)));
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
            var result = TalentArenaRules.Result(_fighters.Select(f => (f.Team, f.IsOut)).ToList()) ?? ArenaResultType.Draw;
            await run.Players().PayBeforeTheyLeaveAsync(players => players.ForEachPlayerAsync(async (session, player) =>
            {
                if (_fighters.Find(f => f.CharacterId == player.CharacterId && f.State != FighterState.Left) is not { } fighter)
                {
                    if (_spectators.ContainsKey(player.CharacterId))
                    {
                        await session.SendPacketAsync(Outcome(ArenaTeamType.Zenas, result));
                    }

                    return;
                }

                player.InTalentArenaRing = false;
                await session.SendPacketAsync(Scores(TaWindowMode.Update));
                await session.SendPacketAsync(Lists(fighter.Team, TaWindowMode.Update));
                await session.SendPacketAsync(Outcome(fighter.Team, result));
                if (kind == ArenaKind.Masters)
                {
                    var points = 0;
                    var now = clock.GetCurrentInstant();
                    player.Update((ref ArenaRecordComponent record) => points = TalentArenaRules.RecordMasters(ref record, fighter.Team, result, now));
                    if (points > 0)
                    {
                        await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.PointsEarned, 4, points));
                    }

                    return;
                }

                var won = TalentArenaRules.Won(fighter.Team, result);
                player.Update((ref ArenaRecordComponent record) => TalentArenaRules.Record(ref record, fighter.Team, result));
                foreach (var gift in won ? definition.GiftItems : definition.ConsolationItems)
                {
                    await RewardAsync(player, gift.VNum, gift.Amount);
                }

                await player.GainReputationAsync(penaltyService, won ? definition.Reputation : definition.ConsolationReputation);
            }));
        }

        private TaFPacket Outcome(ArenaTeamType team, ArenaResultType result) => new()
        {
            Result = result,
            TeamType = team,
            Won = _wins[team],
            LivesLeft = Lives(team),
            CallsLeft = CallsLeft(team),
            OpponentWon = _wins[TalentArenaRules.Opponent(team)],
            OpponentLivesLeft = Lives(TalentArenaRules.Opponent(team)),
            OpponentCallsLeft = CallsLeft(TalentArenaRules.Opponent(team)),
        };

        // Counted as the fighter goes: a player who disconnects is saved right after, and one who comes back
        // may already be fighting another match when this one ends.
        internal bool CountsAsSurrender(PlayerComponentBundle player)
        {
            if (kind != ArenaKind.Talents)
            {
                return false;
            }

            // A lethal hit reaches the map before the run handles the fall. Read the state once,
            // as that fall can already have moved the fighter to Defeated. A helper only goes back to the bench.
            var alive = player.IsAlive;
            return _fighters.Find(f => f.CharacterId == player.CharacterId)?.State switch
            {
                FighterState.Fighting => alive,
                FighterState.Waiting or FighterState.Called or FighterState.Helping => true,
                _ => false
            };
        }

        public void Surrender(PlayerComponentBundle player)
        {
            if (CountsAsSurrender(player))
            {
                player.TalentSurrender++;
            }

            player.TalentArenaTeam = null;
            player.InTalentArenaRing = false;
        }

        public async Task PlayerLeftAsync(ScriptedInstanceRun run, long characterId)
        {
            if (_falls.Interrupt(characterId) && Session(characterId) is { IsClosing: false } session)
            {
                await session.SendPacketAsync(session.Character.GenerateRevive());
            }
        }

        public Task ReturnAsync(ClientSession session) => _falls.TakeHomeAsync(session, () => TakeBackAsync(session));

        private async Task TakeBackAsync(ClientSession session)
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
            await mapChangeService.ChangeMapInstanceAsync(session, fighter.Seat.ReturnMapInstanceId, fighter.Seat.ReturnX, fighter.Seat.ReturnY);
        }

        // A fighter knocked out or gone gives the bout to the other side; one still standing when
        // time runs out gives it to nobody.
        private TalentArenaFighter? GiveWinAgainst(TalentArenaFighter fighter)
        {
            var winner = _fighters.Find(f => f.State == FighterState.Fighting && f.Team != fighter.Team);
            if (winner != null)
            {
                _wins[winner.Team]++;
            }

            return winner;
        }

        private async Task StartBoutAsync(MapInstance room, List<TalentArenaFighter> called)
        {
            foreach (var fighter in called)
            {
                if (Session(fighter.CharacterId) is { } session)
                {
                    var ring = Side(fighter.Team).Ring;
                    await session.Character.TeleportAsync(ring.X, ring.Y);
                }
            }

            await SessionsOn(room.MapInstanceId).ForEachPlayerAsync(async (session, player) =>
            {
                var team = player.TalentArenaTeam ?? ArenaTeamType.Zenas;
                var own = Next(team);
                var opponent = Next(TalentArenaRules.Opponent(team));
                await session.SendPacketAsync(Lists(team, TaWindowMode.Update));
                await session.SendPacketAsync(new TaFcPacket { Side = ArenaSideType.Own, CharacterId = own?.CharacterId ?? 0 });
                await session.SendPacketAsync(new TaFcPacket { Side = ArenaSideType.Opponent, CharacterId = opponent?.CharacterId ?? 0 });
                if (!_spectators.ContainsKey(player.CharacterId))
                {
                    await session.SendPacketAsync(new TaStPacket
                    {
                        Type = own?.CharacterId == player.CharacterId ? TaStType.Call : TaStType.Watch,
                    });
                }
                await session.SendPacketAsync(Scores(TaWindowMode.Update));
                await session.SendPacketAsync(new TaSPacket());
            });
        }

        private async Task BenchAsync(ScriptedInstanceRun run, TalentArenaFighter fighter, TalentArenaFighter? winner)
        {
            await run.Players().ForEachPlayerAsync((_, player) => _spectators.ContainsKey(player.CharacterId)
                ? player.SendPacketAsync(new TawDPacket { CharacterId = fighter.CharacterId })
                : Task.CompletedTask);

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

        private async Task StandUpAsync(ScriptedInstanceRun run, PlayerComponentBundle player)
        {
            player.InTalentArenaRing = false;
            run.StoodUp(player.CharacterId);
            if (!player.IsAlive)
            {
                _falls.Start(player);
            }

            await player.OnMapAsync(() =>
            {
                player.StandUp(player.MaxHp, player.MaxMp);
                return Task.CompletedTask;
            });
            await player.SendPacketAsync(player.GenerateStat());
        }

        private TalentArenaFighter? Next(ArenaTeamType team) =>
            _fighters.Where(f => f.Team == team && !f.IsOut).OrderBy(f => f.Order).FirstOrDefault();

        private int Lives(ArenaTeamType team) => _fighters.Count(f => f.Team == team && !f.IsOut);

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
                        IsAlive = !f.IsOut,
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

        // Own team first, each in fighting order, three slots per team. The opponents' order stays hidden while it
        // can still change.
        private IEnumerable<TalentArenaFighter?> Slots(ArenaTeamType team) =>
            new[] { team, TalentArenaRules.Opponent(team) }.SelectMany(t => Enumerable.Range(0, TalentArenaTeams.TeamSize)
                .Select(order => t == team || Order.IsSettled ? _fighters.Find(f => f.Team == t && f.Order == order) : null));

        private ClientSession? Session(long characterId) =>
            sessionRegistry.GetSessionByCharacterId(characterId) is { HasPlayerEntity: true } session ? session : null;

        private IEnumerable<ClientSession> SessionsOn(Guid mapInstanceId) =>
            sessionRegistry.GetClientSessionsByMapInstance(mapInstanceId).Where(s => s.HasPlayerEntity);

        private Task RewardAsync(PlayerComponentBundle player, short vnum, short amount) =>
            itemDelivery.GiveAsync(player, itemGenerationService.Create(vnum, amount),
                player.GenerateSayi(SayColorType.Green, Game18NConstString.RewardFromArenaTalents, 2, vnum.ToString(), amount));
    }
}
