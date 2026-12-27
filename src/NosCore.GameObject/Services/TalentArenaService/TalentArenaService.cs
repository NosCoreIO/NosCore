//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Time;
using NosCore.Algorithm.LevelRequirementService;
using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.LobbyService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Arena;
using NosCore.Packets.ServerPackets.UI;
using NodaTime;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations.Event;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.EngagementService;
using NosCore.GameObject.Services.EventService;
using System.Globalization;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NosCore.Core;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;

namespace NosCore.GameObject.Services.TalentArenaService
{
    // In the Arena of Talents players register alone and are put into teams of three of similar
    // level; in the Arena of Masters a party of three registers together. Two teams of the same
    // arena then fight a match in their own copy of the ring, which runs from its script.
    public class TalentArenaService(
        IScriptedInstanceService scriptedInstanceService,
        ISessionRegistry sessionRegistry,
        IRandomProvider random,
        IChannelHub channelHub, Channel channel,
        ILogger<TalentArenaService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, TimeProvider time,
        ISignUpService signUps, IEngagementService engagements, IClock clock,
        IOptions<WorldConfiguration> worldConfiguration, ITalentArenaMatchProvider matchProvider, ITalentArenaMatchCatalog matches,
        ILevelRequirementService levelRequirementService) : ITalentArenaService, ISingletonService
    {
        public const string Script = "talent-arena";

        public static readonly TimeSpan OpenLength = TimeSpan.FromHours(4);
        public static readonly TimeSpan MastersOpenLength = TimeSpan.FromHours(7);
        public static readonly TimeSpan SearchTime = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan Tick = TimeSpan.FromSeconds(1);

        private readonly SemaphoreSlim _lock = new(1, 1);
        private readonly ConcurrentDictionary<long, ArenaKind> _launching = new();
        private IInstanceScript? _script;
        private int _nextTeam;
        private ActivityLobby<Registrant, Pairing>? _talents;
        private ActivityLobby<Registrant, Pairing>? _masters;

        public bool IsOpen => Lobby(ArenaKind.Talents).IsOpen;

        public bool IsMastersOpen => Lobby(ArenaKind.Masters).IsOpen;

        public bool TryStart() => TryOpen(ArenaKind.Talents);

        public bool TryStartMasters() => TryOpen(ArenaKind.Masters);

        // Each arena is a lobby of its own that stays open for its opening time and matches its entrants every tick.
        private ActivityLobby<Registrant, Pairing> Lobby(ArenaKind kind) => kind == ArenaKind.Masters
            ? LazyInitializer.EnsureInitialized(ref _masters, () => new ActivityLobby<Registrant, Pairing>(new Activity(this, kind), time, signUps))
            : LazyInitializer.EnsureInitialized(ref _talents, () => new ActivityLobby<Registrant, Pairing>(new Activity(this, kind), time, signUps));

        // Waiting for a match of either arena, or being taken into one.
        private bool IsRegistered(long characterId) =>
            _launching.ContainsKey(characterId) || Lobby(ArenaKind.Talents).IsSignedUp(characterId) || Lobby(ArenaKind.Masters).IsSignedUp(characterId);

        private bool TryOpen(ArenaKind kind)
        {
            if (!Lobby(kind).TryStart(false))
            {
                return false;
            }

            _ = Task.Run(() => AnnounceOpeningAsync(kind));
            return true;
        }

        private async Task AnnounceOpeningAsync(ArenaKind kind)
        {
            try
            {
                var channels = await channelHub.GetCommunicationChannels();
                if (channels.FirstOrDefault(c => c.Host == channel.Host && c.Port == channel.Port) is not { } here)
                {
                    return;
                }

                await sessionRegistry.BroadcastPacketAsync(I18NPackets.Msgi2(MessageType.Default, kind == ArenaKind.Masters ? Game18NConstString.MasterArenaOpening : Game18NConstString.TalentArenaOpening,
                    1, channels.NumberOf(here).ToString()));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, logLanguage[LogLanguageKey.TALENT_ARENA_FAILED]);
            }
        }

        private static TimeSpan OpenLengthOf(ArenaKind kind) => kind == ArenaKind.Masters ? MastersOpenLength : OpenLength;

        public async Task RegisterAsync(ClientSession session, IAliveEntity? npc)
        {
            var player = session.Character;
            if (!IsOpen)
            {
                await player.SendPacketAsync(npc != null && NextOpening() is { } next
                    ? npc.GenerateSayi2(SayColorType.BubbleOnly, Game18NConstString.TalentArenaOpen, 2,
                        next.ToString("HH:mm", CultureInfo.InvariantCulture),
                        next.PlusTicks(OpenLength.Ticks).ToString("HH:mm", CultureInfo.InvariantCulture))
                    : I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotAuthorised));
                return;
            }

            if (player.MapInstance?.MapInstanceType != MapInstanceType.ArenaInstance)
            {
                await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.RegisterAtArena));
                return;
            }

            await _lock.WaitAsync();
            try
            {
                if (engagements.RefusalFor(player, Undertaking.RegisterForArenaOfTalents) is { } refusal)
                {
                    if (refusal.Line is { } line)
                    {
                        await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, line));
                    }

                    return;
                }

                player.RefillTalentEntriesIfDue(clock.GetCurrentInstant());
                if (player.TalentEntriesLeft < 1)
                {
                    await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.RegisterDailyLimit, 4, TalentArenaEntries.PerDay));
                    return;
                }

                if (!Lobby(ArenaKind.Talents).TrySignUp(player.CharacterId, new Registrant(player.CharacterId, player.MapInstanceId, player.PositionX, player.PositionY)
                    {
                        Team = Interlocked.Increment(ref _nextTeam),
                        SecondsLeft = (int)SearchTime.TotalSeconds,
                    }))
                {
                    return;
                }

                await player.SendPacketAsync(Search(ArenaKind.Talents, BsInfoMode.Open, (short)SearchTime.TotalSeconds, BsInfoText.SearchTeammates));
                await player.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.MayParticipateArenaOfTalent, 4, player.TalentEntriesLeft));
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task RegisterMastersAsync(ClientSession session)
        {
            var player = session.Character;
            if (!IsMastersOpen)
            {
                await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ArenaOfMasterOver));
                return;
            }

            if (player.MapInstance?.MapInstanceType != MapInstanceType.ArenaInstance)
            {
                await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.RegisterAtArena));
                return;
            }

            if (player.Group.Count != TalentArenaTeams.TeamSize)
            {
                await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ThreeMemberInGroupRequired));
                return;
            }

            var team = Interlocked.Increment(ref _nextTeam);
            var now = clock.GetCurrentInstant();
            var ticketsShort = false;
            var party = new List<Registrant>();
            await player.Group.Keys.Where(k => k.Item1 == VisualType.Player)
                .Select(k => Session(k.Item2)).OfType<ClientSession>()
                .WherePlayer(m => m.MapInstanceId == player.MapInstanceId)
                .ForEachPlayerAsync(async (_, member) =>
                {
                    await member.StartMasterArenaSeasonIfDueAsync(now);
                    ticketsShort |= member.MasterTicket < 1;
                    party.Add(new Registrant(member.CharacterId, member.MapInstanceId, member.PositionX, member.PositionY)
                    {
                        Kind = ArenaKind.Masters,
                        Team = team,
                        SecondsLeft = (int)SearchTime.TotalSeconds,
                    });
                });
            if (party.Count != TalentArenaTeams.TeamSize)
            {
                await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.AllParticipantMustStayOnMap));
                return;
            }

            if (ticketsShort)
            {
                await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.OneParticipantsNumberofEntriesIsTooLowForTheArenaofMasters));
                return;
            }

            await _lock.WaitAsync();
            try
            {
                var refusals = party.Select(m => Session(m.CharacterId)).OfType<ClientSession>().Characters()
                    .Select(member => engagements.RefusalFor(member, Undertaking.RegisterForArenaOfMasters));
                if (refusals.FirstOrDefault(r => r != null) is { } refusal)
                {
                    await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default,
                        refusal.Line ?? Game18NConstString.AmongTheUsersThereArePlayersWhoAreAlreadyRegistered));
                    return;
                }

                var lobby = Lobby(ArenaKind.Masters);
                var signedUp = party.TakeWhile(m => lobby.TrySignUp(m.CharacterId, m)).ToList();
                if (signedUp.Count < party.Count)
                {
                    signedUp.ForEach(m => lobby.TryWithdraw(m.CharacterId));
                    return;
                }

                foreach (var member in party)
                {
                    await SendAsync(member, Search(ArenaKind.Masters, BsInfoMode.Open, (short)SearchTime.TotalSeconds,
                        BsInfoText.SearchOpposingTeam));
                }
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task CancelAsync(ClientSession session, bool confirmed)
        {
            await _lock.WaitAsync();
            try
            {
                if (Find(session.Character.CharacterId) is not { } registrant)
                {
                    return;
                }

                if (registrant.Kind == ArenaKind.Masters)
                {
                    await WithdrawPartyAsync(registrant);
                    return;
                }

                var teammates = TeamOf(registrant).Where(r => r != registrant).ToList();
                if (teammates.Count > 0 && !confirmed)
                {
                    await session.SendPacketAsync(new QnaiPacket
                    {
                        YesPacket = new BscPacket { Type = BscPacketType.TalentArena, Option = 1 },
                        Question = Game18NConstString.IfLeavingTeamPlayerWillReceivePunishment,
                    });
                    return;
                }

                Withdraw(registrant);
                await session.SendPacketAsync(Search(ArenaKind.Talents, BsInfoMode.Close, 0, BsInfoText.WaitForEntry));
                foreach (var teammate in teammates)
                {
                    teammate.Next = BsInfoText.SearchTeammatesAgain;
                    if (Session(teammate.CharacterId) is { } other)
                    {
                        await other.SendPacketAsync(I18NPackets.Msgi2(MessageType.Default, Game18NConstString.LeftArenaTeam,
                            1, session.Character.Name));
                    }
                }
            }
            finally
            {
                _lock.Release();
            }
        }

        public Task WatchAsync(ClientSession session, string? fighterName) => WatchAsync(session, fighterName, null);

        public Task WatchAsync(ClientSession session, ArenaKind kind) => WatchAsync(session, null, kind);

        private async Task WatchAsync(ClientSession session, string? fighterName, ArenaKind? kind)
        {
            var player = session.Character;
            if (player.MapInstance?.MapInstanceType != MapInstanceType.ArenaInstance)
            {
                return;
            }

            await _lock.WaitAsync();
            try
            {
                if (IsRegistered(player.CharacterId))
                {
                    await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CanNotWatchWhileRegistered));
                    return;
                }
            }
            finally
            {
                _lock.Release();
            }

            var running = matches.Running(kind);
            var (run, match) = fighterName == null
                ? running.Count == 0 ? default : running[random.Next(0, running.Count)]
                : running.FirstOrDefault(r => r.Match.Fights(fighterName, session.Account.Language));
            if (run == null)
            {
                await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, fighterName == null ? Game18NConstString.NoBattleCurrently
                    : Game18NConstString.OpponentNotInBattle));
                return;
            }

            await run.RunHostAsync(() => match.WatchAsync(run, session));
        }

        public Task CallAsync(ClientSession session, byte calledIndex) =>
            scriptedInstanceService.GetRun(session.Character.MapInstanceId) is { Host: TalentArenaMatch match } run
                ? run.RunHostAsync(() => match.CallAsync(run, session.Character, calledIndex))
                : Task.CompletedTask;

        private sealed class Activity(TalentArenaService service, ArenaKind kind) : ILobbyActivity<Registrant, Pairing>
        {
            public TimeSpan SignUpTime => OpenLengthOf(kind);

            public Engagement SignedUpAs => Engagement.WaitingForArenaMatch;

            public bool IsLaunching(long characterId) => service._launching.ContainsKey(characterId);

            public TimeSpan? MatchEvery => Tick;

            public Task<bool> PrepareAsync() => service.PrepareAsync();

            public Task AnnounceAsync(Game18NConstString delay, int amount) => Task.CompletedTask;

            public Task<bool> OpenAsync(DateTimeOffset closesAt) => Task.FromResult(true);

            public Task<IReadOnlyList<Pairing>> MatchAsync(IReadOnlyCollection<Registrant> entrants) => service.MatchmakeAsync(kind);

            public async Task<bool> LaunchAsync(Pairing pairing)
            {
                // One match failing to start must not strand the pairings after it, already told to wait for entry.
                try
                {
                    await service.CreateMatchAsync(kind, pairing.Zenas, pairing.Erenia);
                }
                catch (Exception exception)
                {
                    service.Failed(exception);
                }
                finally
                {
                    service.Launched(pairing);
                }

                return true;
            }

            public Task ClosedAsync(IReadOnlyCollection<Registrant> leftOver) => service.CloseRegistrationAsync(leftOver);

            public void Failed(Exception exception) => service.Failed(exception);

            public void Ended() => service.Ended(kind);
        }

        private void Failed(Exception exception) => logger.LogError(exception, logLanguage[LogLanguageKey.TALENT_ARENA_FAILED]);

        private async Task<bool> PrepareAsync()
        {
            _script ??= await scriptedInstanceService.LoadScriptAsync(Script);
            return _script != null;
        }

        private async Task<IReadOnlyList<Pairing>> MatchmakeAsync(ArenaKind kind)
        {
            await _lock.WaitAsync();
            try
            {
                var lobby = Lobby(kind);
                // A player still disconnecting keeps their session until it is saved, and must not be teamed meanwhile.
                foreach (var gone in lobby.Entrants.Where(r => Session(r.CharacterId) is not { IsClosing: false } s
                             || !s.PlayerIs(p => p.MapInstance?.MapInstanceType == MapInstanceType.ArenaInstance)).ToList())
                {
                    if (!lobby.IsSignedUp(gone.CharacterId))
                    {
                        continue;
                    }

                    if (gone.Kind == ArenaKind.Masters)
                    {
                        await WithdrawPartyAsync(gone);
                        continue;
                    }

                    Withdraw(gone);
                    foreach (var teammate in TeamOf(gone))
                    {
                        teammate.Next = BsInfoText.SearchTeammatesAgain;
                    }
                }

                foreach (var registrant in lobby.Entrants)
                {
                    if (registrant.Next is { } next)
                    {
                        registrant.Next = null;
                        registrant.SecondsLeft = (int)SearchTime.TotalSeconds;
                        await SendAsync(registrant, Search(registrant.Kind, BsInfoMode.Update, (short)SearchTime.TotalSeconds, next));
                        continue;
                    }

                    if (--registrant.SecondsLeft > 0)
                    {
                        continue;
                    }

                    var size = TeamOf(registrant).Count;
                    await SendAsync(registrant, Search(registrant.Kind, BsInfoMode.Update, null,
                        size == TalentArenaTeams.TeamSize ? BsInfoText.NoOpposingTeamFound : BsInfoText.NoTeammatesFound));
                    registrant.Next = size == TalentArenaTeams.TeamSize ? BsInfoText.SearchOpposingTeam
                        : size == 1 ? BsInfoText.SearchTeammates : BsInfoText.SearchTeammatesAgain;
                }

                if (kind == ArenaKind.Talents)
                {
                    await FormTeamsAsync();
                }

                return await PairTeamsAsync(kind);
            }
            finally
            {
                _lock.Release();
            }
        }

        private async Task FormTeamsAsync()
        {
            foreach (var registrant in Lobby(ArenaKind.Talents).Entrants)
            {
                var team = TeamOf(registrant);
                if (team.Count >= TalentArenaTeams.TeamSize)
                {
                    continue;
                }

                var other = Lobby(ArenaKind.Talents).Entrants.Where(r => r.Team != registrant.Team).Select(TeamOf)
                    .FirstOrDefault(o => TalentArenaTeams.CanTeamUp(Entrants(team), Entrants(o), levelRequirementService.TalentArenaLevelGap));
                if (other == null)
                {
                    continue;
                }

                foreach (var joiner in other)
                {
                    joiner.Team = registrant.Team;
                }

                var merged = TeamOf(registrant);
                foreach (var member in merged)
                {
                    member.Next = merged.Count == TalentArenaTeams.TeamSize ? BsInfoText.SearchOpposingTeam
                        : BsInfoText.SearchTeammatesAgain;
                    await SendAsync(member, Search(ArenaKind.Talents, BsInfoMode.Update, null, BsInfoText.TeammatesFound));
                }
            }
        }

        private async Task<IReadOnlyList<Pairing>> PairTeamsAsync(ArenaKind kind)
        {
            var pairings = new List<Pairing>();
            var teams = Lobby(kind).Entrants.Where(r => r.Next == null).GroupBy(r => r.Team).Select(g => g.ToList())
                .Where(t => t.Count == TalentArenaTeams.TeamSize).ToList();
            while (teams.Count >= 2)
            {
                var zenas = teams[0];
                var erenia = teams.Skip(1).FirstOrDefault(t => TalentArenaTeams.AreRivals(Entrants(zenas), Entrants(t), levelRequirementService.TalentArenaLevelGap));
                teams.RemoveAt(0);
                if (erenia == null)
                {
                    continue;
                }

                teams.Remove(erenia);
                foreach (var registrant in zenas.Concat(erenia))
                {
                    _launching[registrant.CharacterId] = kind;
                    Withdraw(registrant);
                    await SendAsync(registrant, Search(registrant.Kind, BsInfoMode.Update, null, BsInfoText.OpposingTeamFound));
                    await SendAsync(registrant, Search(registrant.Kind, BsInfoMode.Close, 0, BsInfoText.WaitForEntry));
                }

                pairings.Add(new Pairing(zenas, erenia));
            }

            return pairings;
        }

        // A run that failed mid-launch leaves its remaining pairings unlaunched; free those fighters.
        private void Ended(ArenaKind kind)
        {
            foreach (var (characterId, _) in _launching.Where(l => l.Value == kind))
            {
                _launching.TryRemove(characterId, out _);
            }
        }

        private void Launched(Pairing pairing)
        {
            foreach (var registrant in pairing.Zenas.Concat(pairing.Erenia))
            {
                _launching.TryRemove(registrant.CharacterId, out _);
            }
        }

        private async Task CreateMatchAsync(ArenaKind kind, List<Registrant> zenas, List<Registrant> erenia)
        {
            _script ??= await scriptedInstanceService.LoadScriptAsync(Script);
            if (_script is not { Definition.Sides.Count: 2 } script)
            {
                return;
            }

            var match = matchProvider.For(script.Definition, kind, Seats(zenas), Seats(erenia));
            var run = await scriptedInstanceService.InstantiateAsync(script, MapInstanceType.TalentArenaMapInstance, match);
            if (run == null)
            {
                return;
            }

            matches.Add(run, match);
            try
            {
                await match.EnterAsync(run);
            }
            finally
            {
                if (!await scriptedInstanceService.DisposeIfEmptyAsync(run))
                {
                    await run.StartAsync();
                }
            }
        }

        private async Task CloseRegistrationAsync(IReadOnlyCollection<Registrant> leftOver)
        {
            await _lock.WaitAsync();
            try
            {
                foreach (var registrant in leftOver)
                {
                    Withdraw(registrant);
                    await SendAsync(registrant, Search(registrant.Kind, BsInfoMode.Close, 0, BsInfoText.WaitForEntry));
                }
            }
            finally
            {
                _lock.Release();
            }
        }

        // A party registers and leaves the Arena of Masters together.
        private async Task WithdrawPartyAsync(Registrant leaving)
        {
            foreach (var member in TeamOf(leaving))
            {
                Withdraw(member);
                await SendAsync(member, Search(ArenaKind.Masters, BsInfoMode.Close, 0, BsInfoText.WaitForEntry));
                if (member != leaving)
                {
                    await SendAsync(member, I18NPackets.Msgi(MessageType.Default, Game18NConstString.ParticipantCancelledRegistration));
                }
            }
        }

        private ClientSession? Session(long characterId) => sessionRegistry.GetSessionByCharacterId(characterId);

        private async Task SendAsync(Registrant registrant, IPacket packet)
        {
            if (Session(registrant.CharacterId) is { } session)
            {
                await session.SendPacketAsync(packet);
            }
        }

        private Registrant? Find(long characterId) =>
            Lobby(ArenaKind.Talents).TryGet(characterId, out var talents) ? talents
            : Lobby(ArenaKind.Masters).TryGet(characterId, out var masters) ? masters
            : null;

        private static List<TalentArenaSeat> Seats(IEnumerable<Registrant> team) =>
            team.Select(r => new TalentArenaSeat(r.CharacterId, r.ReturnMapInstanceId, r.ReturnX, r.ReturnY)).ToList();

        private void Withdraw(Registrant registrant) => Lobby(registrant.Kind).TryWithdraw(registrant.CharacterId);

        private List<Registrant> TeamOf(Registrant registrant) =>
            Lobby(registrant.Kind).Entrants.Where(r => r.Team == registrant.Team).ToList();

        private List<TalentArenaEntrant> Entrants(IEnumerable<Registrant> team) =>
            team.Select(r => new TalentArenaEntrant(r.CharacterId, sessionRegistry.TryGetCharacter(r.CharacterId, out var player) ? player.Level : (byte)0)).ToList();

        private static BSInfoPacket Search(ArenaKind kind, BsInfoMode mode, short? seconds, BsInfoText text) => new()
        {
            Mode = mode,
            Title = kind == ArenaKind.Masters ? BscPacketType.ArenaOfMasters : BscPacketType.TalentArena,
            Time = seconds,
            Text = text,
        };

        private LocalDateTime? NextOpening()
        {
            var now = clock.GetCurrentInstant();
            var next = worldConfiguration.Value.Events
                .Where(e => e.Type == EventType.TalentArena)
                .Select(e => EventSchedule.Start(e, now, TimeSpan.Zero, ServerCalendar.Local))
                .Min();
            return next is { } opening ? ServerCalendar.Local.At(opening) : null;
        }

        private sealed record Pairing(List<Registrant> Zenas, List<Registrant> Erenia);

        private sealed record Registrant(long CharacterId, Guid ReturnMapInstanceId, short ReturnX, short ReturnY)
        {
            public ArenaKind Kind { get; init; }

            public int Team { get; set; }

            public int SecondsLeft { get; set; }

            public BsInfoText? Next { get; set; }
        }
    }
}
