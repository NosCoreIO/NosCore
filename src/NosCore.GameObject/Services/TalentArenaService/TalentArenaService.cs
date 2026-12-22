//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.LobbyService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Arena;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NodaTime;
using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations.Event;
using NosCore.GameObject.Ecs.Interfaces;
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
using NosCore.Core.Observability;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;

namespace NosCore.GameObject.Services.TalentArenaService
{
    // In the Arena of Talents players register alone and are put into teams of three of similar
    // level; in the Arena of Masters a party of three registers together. Two teams of the same
    // arena then fight a match in their own copy of the ring, which runs from its script.
    public class TalentArenaService(
        IScriptedInstanceService scriptedInstanceService,
        IMapChangeService mapChangeService,
        ISessionRegistry sessionRegistry,
        IItemGenerationService itemGenerationService,
        IRandomProvider random,
        IChannelHub channelHub, Channel channel,
        ILogger<TalentArenaService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, TimeProvider time, IClock clock,
        IOptions<WorldConfiguration> worldConfiguration, IItemDeliveryService itemDelivery, IBuffService buffService,
        IPartnerSpecialistService partnerSpecialistService, IPetSkillBarService petSkillBarService,
        IMateBlessingService mateBlessingService, IPartnerSkillCatalog partnerSkillCatalog) : ITalentArenaService, ISingletonService
    {
        public const string Script = "talent-arena";

        public static readonly TimeSpan OpenLength = TimeSpan.FromHours(4);
        public static readonly TimeSpan MastersOpenLength = TimeSpan.FromHours(7);
        public const int MasterPointsPerWin = 1;
        public static readonly TimeSpan SearchTime = TimeSpan.FromMinutes(5);
        public const int CallsPerTeam = 5;
        public static readonly TimeSpan CallDelay = TimeSpan.FromSeconds(3);
        public static readonly TimeSpan CallLength = TimeSpan.FromSeconds(30);
        private const int CallEffect = 4432;
        private static readonly TimeSpan Tick = TimeSpan.FromSeconds(1);

        private readonly SemaphoreSlim _lock = new(1, 1);
        private readonly ConcurrentDictionary<ScriptedInstanceRun, byte> _matches = new();
        private readonly ConcurrentDictionary<long, ArenaKind> _launching = new();
        private IInstanceScript? _script;
        private int _nextTeam;
        private ActivityLobby<Registrant, Pairing>? _talents;
        private ActivityLobby<Registrant, Pairing>? _masters;

        public bool IsOpen => Lobby(ArenaKind.Talents).IsOpen;

        private Instant Now => clock.GetCurrentInstant();

        public bool IsMastersOpen => Lobby(ArenaKind.Masters).IsOpen;

        public bool TryStart() => TryOpen(ArenaKind.Talents);

        public bool TryStartMasters() => TryOpen(ArenaKind.Masters);

        // Each arena is a lobby of its own that stays open for its opening time and matches its entrants every tick.
        private ActivityLobby<Registrant, Pairing> Lobby(ArenaKind kind) => kind == ArenaKind.Masters
            ? LazyInitializer.EnsureInitialized(ref _masters, () => new ActivityLobby<Registrant, Pairing>(new Activity(this, kind), time))
            : LazyInitializer.EnsureInitialized(ref _talents, () => new ActivityLobby<Registrant, Pairing>(new Activity(this, kind), time));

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

            if (player.Group.Count > 1)
            {
                await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.TeamMembersCantUseArena));
                return;
            }

            await _lock.WaitAsync();
            try
            {
                if (player.TalentArenaTeam != null || IsRegistered(player.CharacterId))
                {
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

            var members = player.Group.Keys.Where(k => k.Item1 == VisualType.Player)
                .Select(k => Session(k.Item2)).ToList();
            if (members.Any(m => m == null || m.Character.MapInstanceId != player.MapInstanceId))
            {
                await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.AllParticipantMustStayOnMap));
                return;
            }

            var party = members.OfType<ClientSession>().ToList();
            var now = clock.GetCurrentInstant();
            foreach (var member in party)
            {
                member.Character.ResetMasterArenaIfDue(now);
            }

            if (party.Any(m => m.Character.MasterTicket < 1))
            {
                await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.OneParticipantsNumberofEntriesIsTooLowForTheArenaofMasters));
                return;
            }

            await _lock.WaitAsync();
            try
            {
                if (party.Any(m => m.Character.TalentArenaTeam != null || IsRegistered(m.Character.CharacterId)))
                {
                    await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.AmongTheUsersThereArePlayersWhoAreAlreadyRegistered));
                    return;
                }

                var team = Interlocked.Increment(ref _nextTeam);
                var lobby = Lobby(ArenaKind.Masters);
                var signedUp = party.TakeWhile(m => lobby.TrySignUp(m.Character.CharacterId,
                    new Registrant(m.Character.CharacterId, m.Character.MapInstanceId, m.Character.PositionX, m.Character.PositionY)
                    {
                        Kind = ArenaKind.Masters,
                        Team = team,
                        SecondsLeft = (int)SearchTime.TotalSeconds,
                    })).ToList();
                if (signedUp.Count < party.Count)
                {
                    signedUp.ForEach(m => lobby.TryWithdraw(m.Character.CharacterId));
                    return;
                }

                foreach (var member in party)
                {
                    await member.SendPacketAsync(Search(ArenaKind.Masters, BsInfoMode.Open, (short)SearchTime.TotalSeconds,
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

            var running = _matches.Keys.Where(r => r.EndState == null && (kind == null || ((Match)r.Host).Kind == kind)).ToList();
            var run = fighterName == null
                ? running.Count == 0 ? null : running[random.Next(0, running.Count)]
                : running.FirstOrDefault(r => ((Match)r.Host).Fights(fighterName));
            if (run == null)
            {
                await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, fighterName == null ? Game18NConstString.NoBattleCurrently
                    : Game18NConstString.OpponentNotInBattle));
                return;
            }

            await run.RunHostAsync(() => ((Match)run.Host).WatchAsync(run, session));
        }

        public Task CallAsync(ClientSession session, byte calledIndex) =>
            scriptedInstanceService.GetRun(session.Character.MapInstanceId) is { Host: Match match } run
                ? run.RunHostAsync(() => match.CallAsync(run, session.Character, calledIndex))
                : Task.CompletedTask;

        private sealed class Activity(TalentArenaService service, ArenaKind kind) : ILobbyActivity<Registrant, Pairing>
        {
            public TimeSpan SignUpTime => OpenLengthOf(kind);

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
                             || s.Character.MapInstance?.MapInstanceType != MapInstanceType.ArenaInstance).ToList())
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
                    .FirstOrDefault(o => TalentArenaTeams.CanTeamUp(Entrants(team), Entrants(o)));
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
                var erenia = teams.Skip(1).FirstOrDefault(t => TalentArenaTeams.AreRivals(Entrants(zenas), Entrants(t)));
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

            var fighters = zenas.Select((r, i) => new Fighter(r, ArenaTeamType.Zenas, (byte)i))
                .Concat(erenia.Select((r, i) => new Fighter(r, ArenaTeamType.Erenia, (byte)i))).ToList();
            var match = new Match(this, script.Definition, kind, fighters);
            var run = await scriptedInstanceService.InstantiateAsync(script, MapInstanceType.TalentArenaMapInstance, match);
            if (run == null)
            {
                return;
            }

            _matches[run] = 0;

            var ring = run.Rooms[script.Definition.Rooms[0].Key];
            foreach (var fighter in fighters)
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

                // Fighters start even: nothing cast before the match comes in with them, and the
                // team's pets and partners go home.
                await buffService.ClearAsync(player);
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
                var entry = match.Side(fighter.Team).Entry;
                await session.SendPacketAsync(new TeamArenaClosePacket());
                await mapChangeService.ChangeMapInstanceAsync(session, ring, entry.X, (short)(entry.Y + fighter.Order * 2));
                if (sentHome)
                {
                    await session.SendPacketsAsync(player.GenerateMateRoster(partnerSkillCatalog));
                    await petSkillBarService.RefreshAsync(player);
                    await mateBlessingService.BlessAsync(player);
                }

                await session.SendPacketAsync(match.Scores(TaWindowMode.Open));
                await session.SendPacketAsync(match.Lists(fighter.Team, TaWindowMode.Open));
                await session.SendPacketAsync(new TaSvPacket { IsHidden = false });
                await session.SendPacketAsync(new TaStPacket { Type = TaStType.Watch });
                await session.SendPacketAsync(new TaPnPacket { Position = (byte)(fighter.Order + 1) });
                await session.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, fighter.Team == ArenaTeamType.Zenas ? Game18NConstString.Zenas : Game18NConstString.Erenia));
            }

            if (!await scriptedInstanceService.DisposeIfEmptyAsync(run))
            {
                await run.StartAsync();
            }
        }

        private async Task RewardAsync(PlayerComponentBundle player, short vnum, short amount)
        {
            await itemDelivery.DeliverAsync(player, itemGenerationService.Create(vnum, amount), ItemOverflow.Refuse,
                player.GenerateSayi(SayColorType.Green, Game18NConstString.RewardFromArenaTalents, 2, vnum.ToString(), amount));
        }

        private IMapChangeService MapChange => mapChangeService;
        private IBuffService Buffs => buffService;

        private IEnumerable<ClientSession> SessionsOn(Guid mapInstanceId) =>
            sessionRegistry.GetClientSessionsByMapInstance(mapInstanceId).Where(s => s.HasPlayerEntity);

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

        // Only a win counts in the Arena of Masters, for MasterPointsPerWin points.
        public static int RecordMasters(ref ArenaRecordComponent record, ArenaTeamType team, ArenaResultType result, Instant now)
        {
            MasterArenaSeason.ResetMasterArenaIfDue(ref record, now);
            if (result != (team == ArenaTeamType.Zenas ? ArenaResultType.ZenasWon : ArenaResultType.EreniaWon))
            {
                return 0;
            }

            record.MasterPoints += MasterPointsPerWin;
            return MasterPointsPerWin;
        }

        // A draw counts as neither a win nor a loss.
        public static void Record(ref ArenaRecordComponent record, ArenaTeamType team, ArenaResultType result)
        {
            if (result == ArenaResultType.Draw)
            {
                return;
            }

            if (result == (team == ArenaTeamType.Zenas ? ArenaResultType.ZenasWon : ArenaResultType.EreniaWon))
            {
                record.TalentWin++;
            }
            else
            {
                record.TalentLose++;
            }
        }

        public static ArenaResultType? Result(IReadOnlyCollection<(ArenaTeamType Team, bool Defeated)> fighters)
        {
            var zenasLeft = fighters.Any(f => f.Team == ArenaTeamType.Zenas && !f.Defeated);
            var ereniaLeft = fighters.Any(f => f.Team == ArenaTeamType.Erenia && !f.Defeated);
            return (zenasLeft, ereniaLeft) switch
            {
                (true, true) => null,
                (true, false) => ArenaResultType.ZenasWon,
                (false, true) => ArenaResultType.EreniaWon,
                _ => ArenaResultType.Draw,
            };
        }

        // The teammate a fighter in the ring brings in: the calledIndex-th of their teammates in
        // fighting order, while that one is still in the match, on the bench and not already called.
        public static long? CallTarget(IReadOnlyCollection<TalentArenaFighter> fighters, long callerId, byte calledIndex, int callsUsed)
        {
            var caller = fighters.FirstOrDefault(f => f.CharacterId == callerId);
            if (caller is not { InRing: true, Defeated: false } || callsUsed >= CallsPerTeam)
            {
                return null;
            }

            var called = fighters.Where(f => f.Team == caller.Team && f.CharacterId != callerId).OrderBy(f => f.Order)
                .ElementAtOrDefault(calledIndex);
            return called is { Defeated: false, InRing: false, Called: false } ? called.CharacterId : null;
        }

        private static ArenaTeamType Opponent(ArenaTeamType team) =>
            team == ArenaTeamType.Zenas ? ArenaTeamType.Erenia : ArenaTeamType.Zenas;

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

        private void Withdraw(Registrant registrant) => Lobby(registrant.Kind).TryWithdraw(registrant.CharacterId);

        private List<Registrant> TeamOf(Registrant registrant) =>
            Lobby(registrant.Kind).Entrants.Where(r => r.Team == registrant.Team).ToList();

        private List<TalentArenaEntrant> Entrants(IEnumerable<Registrant> team) =>
            team.Select(r => new TalentArenaEntrant(r.CharacterId, Session(r.CharacterId)?.Character.Level ?? 0)).ToList();

        private static BSInfoPacket Search(ArenaKind kind, BsInfoMode mode, short? seconds, BsInfoText text) => new()
        {
            Mode = mode,
            Title = kind == ArenaKind.Masters ? BscPacketType.ArenaOfMasters : BscPacketType.TalentArena,
            Time = seconds,
            Text = text,
        };

        private LocalDateTime? NextOpening()
        {
            var now = clock.GetCurrentInstant().InZone(DateTimeZoneProviders.Tzdb.GetSystemDefault()).LocalDateTime;
            return worldConfiguration.Value.Events
                .Where(e => e.Type == EventType.TalentArena)
                .Select(e => EventSchedule.Start(e, now, TimeSpan.Zero))
                .Min();
        }

        private sealed record Pairing(List<Registrant> Zenas, List<Registrant> Erenia);

        private sealed record Registrant(long CharacterId, Guid ReturnMapInstanceId, short ReturnX, short ReturnY)
        {
            public ArenaKind Kind { get; init; }

            public int Team { get; set; }

            public int SecondsLeft { get; set; }

            public BsInfoText? Next { get; set; }
        }

        private sealed class Fighter(Registrant registrant, ArenaTeamType team, byte order)
        {
            public long CharacterId { get; } = registrant.CharacterId;

            public Guid ReturnMapInstanceId { get; } = registrant.ReturnMapInstanceId;

            public short ReturnX { get; } = registrant.ReturnX;

            public short ReturnY { get; } = registrant.ReturnY;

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

        // One match: who fights for each side, in what order, and the score. The script decides
        // when bouts start and end; this carries them out and draws the arena windows.
        private sealed class Match(TalentArenaService service, ScriptedInstanceDefinition definition, ArenaKind kind, List<Fighter> fighters)
            : IInstanceRunHost
        {
            private readonly Dictionary<ArenaTeamType, int> _wins = new() { [ArenaTeamType.Zenas] = 0, [ArenaTeamType.Erenia] = 0 };
            private readonly Dictionary<ArenaTeamType, int> _calls = new() { [ArenaTeamType.Zenas] = 0, [ArenaTeamType.Erenia] = 0 };
            private readonly Dictionary<long, (Guid MapInstanceId, short X, short Y)> _spectators = new();
            private TimeSpan _roundEndsAt;

            public string Name => "talent arena";

            public ArenaKind Kind => kind;

            public bool StartsOnFirstEntry => false;

            public bool Fights(string name) => fighters.Any(f => !f.Left
                && string.Equals(service.Session(f.CharacterId)?.Character.Name, name, StringComparison.OrdinalIgnoreCase));

            // Spectators watch from the stands, seeing the match from Zenas' side.
            public async Task WatchAsync(ScriptedInstanceRun run, ClientSession session)
            {
                var player = session.Character;
                _spectators[player.CharacterId] = (player.MapInstanceId, player.PositionX, player.PositionY);
                var ring = run.Rooms[definition.Rooms[0].Key];
                await service.MapChange.ChangeMapInstanceAsync(session, ring, definition.StartX, definition.StartY);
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
                fighters.Find(f => f.Team == team && f.InRing && !f.Defeated)?.CharacterId ?? 0;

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
                foreach (var fighter in fighters.Where(f => f.InRing && !f.Defeated))
                {
                    if (service.Session(fighter.CharacterId) is { } session)
                    {
                        session.Character.InTalentArenaRing = true;
                    }
                }
            }

            public int FightersStanding(ScriptedInstanceRun run, MapInstance room) => fighters.Count(f => f.InRing && !f.Defeated);

            public void EndBout(ScriptedInstanceRun run, MapInstance room)
            {
                foreach (var fighter in fighters.Where(f => f.InRing && !f.Defeated).ToList())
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
                var fighter = fighters.Find(f => f.CharacterId == player.CharacterId);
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
                foreach (var fighter in fighters.Where(f => !f.Defeated && !f.Left))
                {
                    if (service.Session(fighter.CharacterId) is { } session && run.Rooms.Values.Contains(session.Character.MapInstanceId))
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

                foreach (var called in fighters.Where(f => f.Call != null).ToList())
                {
                    if (called.Call is { } call)
                    {
                        await AdvanceCallAsync(run, called, call);
                    }
                }

                if (fighters.Any(f => f.InRing && !f.Defeated))
                {
                    await run.BroadcastAsync(Bars());
                }
            }

            public async Task CallAsync(ScriptedInstanceRun run, PlayerComponentBundle player, byte calledIndex)
            {
                var caller = fighters.Find(f => f.CharacterId == player.CharacterId);
                if (caller == null || !player.InTalentArenaRing)
                {
                    return;
                }

                var target = CallTarget(fighters.Select(f => new TalentArenaFighter(f.CharacterId, f.Team, f.Order, f.InRing,
                    f.Defeated, f.Call != null)).ToList(), caller.CharacterId, calledIndex, _calls[caller.Team]);
                var called = fighters.Find(f => f.CharacterId == target);
                if (called == null || service.Session(called.CharacterId) is not { } session
                    || !run.Rooms.Values.Contains(session.Character.MapInstanceId))
                {
                    return;
                }

                _calls[caller.Team]++;
                called.Call = new Call(run.Elapsed + CallDelay);
                await run.BroadcastAsync(player.GenerateEff(CallEffect));
                await SendListsAsync(run);
                await session.SendPacketAsync(Called((int)CallDelay.TotalSeconds));
            }

            private async Task AdvanceCallAsync(ScriptedInstanceRun run, Fighter called, Call call)
            {
                var caller = fighters.Find(f => f.Team == called.Team && f.InRing && !f.Defeated);
                if (caller == null || service.Session(called.CharacterId) is not { } session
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

                if (service.Session(caller.CharacterId)?.Character is not { } callerPlayer)
                {
                    await EndCallAsync(run, called);
                    return;
                }

                call.EndsAt = run.Elapsed + CallLength;
                var player = session.Character;
                player.InTalentArenaRing = true;
                await player.TeleportAsync(callerPlayer.PositionX, callerPlayer.PositionY);
                await run.BroadcastAsync(new TaTPacket { CharacterId = called.CharacterId, Seconds = (int)CallLength.TotalSeconds });
                await session.SendPacketAsync(new TaStPacket { Type = TaStType.Nothing });
            }

            private async Task EndCallAsync(ScriptedInstanceRun run, Fighter called)
            {
                called.Call = null;
                if (service.Session(called.CharacterId) is not { } session || !run.Rooms.Values.Contains(session.Character.MapInstanceId))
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

            public async Task EndedAsync(ScriptedInstanceRun run, EndStateType state)
            {
                service._matches.TryRemove(run, out _);
                var result = Result(fighters.Select(f => (f.Team, f.Defeated)).ToList()) ?? ArenaResultType.Draw;
                foreach (var fighter in fighters.Where(f => !f.Left))
                {
                    if (service.Session(fighter.CharacterId) is not { } session || !run.Rooms.Values.Contains(session.Character.MapInstanceId))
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
                        OpponentWon = _wins[Opponent(fighter.Team)],
                        OpponentLivesLeft = Lives(Opponent(fighter.Team)),
                    });
                    if (kind == ArenaKind.Masters)
                    {
                        var points = 0;
                        var now = service.Now;
                        session.Character.Update((ref ArenaRecordComponent record) => points = RecordMasters(ref record, fighter.Team, result, now));
                        if (points > 0)
                        {
                            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.PointsEarned, 4, points));
                        }

                        continue;
                    }

                    var won = result == (fighter.Team == ArenaTeamType.Zenas ? ArenaResultType.ZenasWon : ArenaResultType.EreniaWon);
                    session.Character.Update((ref ArenaRecordComponent record) => Record(ref record, fighter.Team, result));
                    foreach (var gift in won ? definition.GiftItems : definition.ConsolationItems)
                    {
                        await service.RewardAsync(session.Character, gift.VNum, gift.Amount);
                    }
                }

                foreach (var fighter in fighters.Where(f => f.Left))
                {
                    if (service.Session(fighter.CharacterId) is { } session)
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
                    await service.MapChange.ChangeMapInstanceAsync(session, stand.MapInstanceId, stand.X, stand.Y);
                    return;
                }

                if (fighters.Find(f => f.CharacterId == player.CharacterId) is not { } fighter)
                {
                    await service.MapChange.ChangeMapAsync(session, player.MapId, player.MapX, player.MapY);
                    return;
                }

                await service.Buffs.ClearAsync(player);
                await session.SendPacketAsync(Scores(TaWindowMode.Close));
                await session.SendPacketAsync(Lists(fighter.Team, TaWindowMode.Close));
                await session.SendPacketAsync(new TaSvPacket { IsHidden = true });
                await session.SendPacketAsync(new TeamArenaClosePacket());
                await service.MapChange.ChangeMapInstanceAsync(session, fighter.ReturnMapInstanceId, fighter.ReturnX, fighter.ReturnY);
            }

            // A fighter knocked out or gone gives the bout to the other side; one still standing when
            // time runs out gives it to nobody.
            private Fighter? Fall(Fighter fighter, bool givesWin)
            {
                var winner = givesWin ? fighters.Find(f => f.InRing && !f.Defeated && f.Team != fighter.Team) : null;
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
                    if (service.Session(fighter.CharacterId) is { } session)
                    {
                        var ring = Side(fighter.Team).Ring;
                        await session.Character.TeleportAsync(ring.X, ring.Y);
                    }
                }

                foreach (var session in service.SessionsOn(room.MapInstanceId))
                {
                    var team = session.Character.TalentArenaTeam ?? ArenaTeamType.Zenas;
                    var own = Next(team);
                    var opponent = Next(Opponent(team));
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

                if (service.Session(fighter.CharacterId) is not { } session || !run.Rooms.Values.Contains(session.Character.MapInstanceId))
                {
                    return;
                }

                var player = session.Character;
                await StandUpAsync(run, player);
                var bench = Side(fighter.Team).Bench;
                await player.TeleportAsync(bench.X, bench.Y);
                if (winner != null && service.Session(winner.CharacterId) is { } winnerSession)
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
                fighters.Where(f => f.Team == team && !f.Defeated).OrderBy(f => f.Order).FirstOrDefault();

            private int Lives(ArenaTeamType team) => fighters.Count(f => f.Team == team && !f.Defeated);

            public TaMPacket Scores(TaWindowMode mode, int seconds = 0) => new()
            {
                Type = mode,
                ZenasScore = _wins[ArenaTeamType.Zenas],
                EreniaScore = _wins[ArenaTeamType.Erenia],
                TimeRemaining = seconds,
                IsArenaOfMasters = kind == ArenaKind.Masters,
            };

            public TaPPacket Lists(ArenaTeamType team, TaWindowMode mode) => new()
            {
                Type = mode,
                TeamType = team,
                CallsLeft = CallsPerTeam - _calls[team],
                OpponentCallsLeft = CallsPerTeam - _calls[Opponent(team)],
                Fighters = Slots(team).Select(f => f == null || service.Session(f.CharacterId)?.Character is not { } p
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
                Fighters = Slots(ArenaTeamType.Zenas).Select(f => f == null || service.Session(f.CharacterId)?.Character is not { } p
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
                new[] { team, Opponent(team) }.SelectMany(t => Enumerable.Range(0, TalentArenaTeams.TeamSize)
                    .Select(order => fighters.Find(f => f.Team == t && f.Order == order)));
        }
    }
}
