//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.EngagementService;
using NosCore.GameObject.Services.EventService;
using NosCore.GameObject.Services.LobbyService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ClientGuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;
using Lineup = System.Collections.Generic.List<(NosCore.GameObject.Networking.ClientSession.ClientSession Session, NosCore.Packets.Enumerations.RainbowBattleTeamType Team)>;

namespace NosCore.GameObject.Services.RainbowBattleService
{
    public class RainbowBattleService(
        IScriptedInstanceService scriptedInstanceService,
        IMapInstanceRegistry mapInstanceRegistry,
        IMapChangeService mapChangeService,
        ISessionRegistry sessionRegistry,
        IRainbowBattleRunHostProvider runHosts,
        ILogger<RainbowBattleService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, TimeProvider time,
        ISignUpService signUps, IEngagementService engagements)
        : IRainbowBattleService, ISingletonService
    {
        public const string Script = "rainbow-battle";

        // "The Rainbow Battle is starting" counts down to the slot, the sign-up opens on it, and
        // closes 29 s later.
        // The client formats the delay line with the first two arguments and puts it before the message.
        private const byte DelayThenMessage = 10;

        public static readonly TimeSpan SignUpTime = TimeSpan.FromSeconds(29);

        private IInstanceScript? _script;
        private ActivityLobby<long, Lineup>? _lobby;

        private ActivityLobby<long, Lineup> Lobby =>
            LazyInitializer.EnsureInitialized(ref _lobby, () => new ActivityLobby<long, Lineup>(new Activity(this), time, signUps));

        public bool IsRunning => Lobby.IsRunning;

        public static TimeSpan CountdownLength => EventCountdown.Length;

        // Sorted strongest first, the registrants are cut into as few battles as the size cap allows,
        // and each battle deals its players out red, blue, blue, red so both sides get the same strength.
        public static List<List<(long CharacterId, RainbowBattleTeamType Team)>> Split(
            IReadOnlyList<(long CharacterId, byte Level, byte HeroLevel)> players, int minimum, int maximum)
        {
            var battles = new List<List<(long, RainbowBattleTeamType)>>();
            if (players.Count < Math.Max(minimum, 2))
            {
                return battles;
            }

            var ordered = players.OrderByDescending(p => p.Level).ThenByDescending(p => p.HeroLevel).ToList();
            var count = maximum > 0 ? (ordered.Count + maximum - 1) / maximum : 1;
            var taken = 0;
            for (var battle = 0; battle < count; battle++)
            {
                var size = ordered.Count / count + (battle < ordered.Count % count ? 1 : 0);
                battles.Add(ordered.Skip(taken).Take(size)
                    .Select((p, i) => (p.CharacterId, i % 4 is 0 or 3 ? RainbowBattleTeamType.Red : RainbowBattleTeamType.Blue))
                    .ToList());
                taken += size;
            }

            return battles;
        }

        public bool TryStart(bool withCountdown) => Lobby.TryStart(withCountdown);

        public async Task RegisterAsync(ClientSession session)
        {
            if (!session.HasPlayerEntity || _script is not { } script)
            {
                return;
            }

            var player = session.Character;
            if (!Lobby.IsOpen)
            {
                if (IsRunning)
                {
                    await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NoRequestWhileRainbowBattle));
                }

                return;
            }

            if (!await engagements.MaySignUpAsync(session, Undertaking.SignUpForBattle))
            {
                return;
            }

            if (player.Level < script.Definition.LevelMinimum)
            {
                await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.TooLowLevelToEntry,
                    4, script.Definition.LevelMinimum));
                return;
            }

            if (!Lobby.TrySignUp(player.CharacterId, player.CharacterId))
            {
                return;
            }

            var left = Math.Max(0, (Lobby.ClosesAt - time.GetUtcNow()).TotalSeconds);
            await player.SendPacketAsync(Search(BsInfoMode.Open, (short)left));
            await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.SignedToRainbowBattle));
        }

        public async Task CancelAsync(ClientSession session)
        {
            if (session.HasPlayerEntity && Lobby.TryWithdraw(session.Character.CharacterId))
            {
                await session.SendPacketAsync(Search(BsInfoMode.Close, 0));
            }
        }

        private sealed class Activity(RainbowBattleService service) : ILobbyActivity<long, Lineup>
        {
            public TimeSpan SignUpTime => RainbowBattleService.SignUpTime;

            public Engagement SignedUpAs => Engagement.SignedUpForBattle;

            public Task<bool> PrepareAsync() => service.PrepareAsync();

            public Task AnnounceAsync(Game18NConstString delay, int amount) => service.AnnounceAsync(delay, amount);

            public Task<bool> OpenAsync(DateTimeOffset closesAt) => service.InviteAsync();

            public Task<IReadOnlyList<Lineup>> MatchAsync(IReadOnlyCollection<long> entrants) =>
                service.MatchAsync(entrants);

            public async Task<bool> LaunchAsync(Lineup match)
            {
                if (service._script is { } script)
                {
                    await service.LaunchAsync(script, match);
                }

                return true;
            }

            public void Failed(Exception exception) => service.Failed(exception);
        }

        private void Failed(Exception exception) => logger.LogError(exception, logLanguage[LogLanguageKey.RAINBOW_BATTLE_FAILED]);

        private async Task<bool> PrepareAsync()
        {
            _script ??= await scriptedInstanceService.LoadScriptAsync(Script);
            return _script != null;
        }

        private async Task AnnounceAsync(Game18NConstString delay, int amount)
        {
            foreach (var type in new[] { MessageType.Notification, MessageType.Default })
            {
                var line = I18NPackets.Msgi(type, Game18NConstString.TheRainbowBattleIsStarting, DelayThenMessage, (int)delay, amount);
                await sessionRegistry.GetSessions(EventCountdown.OnABaseMap).ForEachPlayerAsync((session, _) =>
                    session.SendPacketAsync(line));
            }
        }

        private async Task<bool> InviteAsync()
        {
            if (_script is not { } script)
            {
                return false;
            }

            await sessionRegistry.BroadcastPacketAsync(I18NPackets.Msgi(MessageType.Notification, Game18NConstString.CanSignUpForTheRainbowBattleNow));

            // Unlike the Instant Combat's, the question also reaches players inside a time-space.
            await sessionRegistry.GetSessions().WherePlayer(p => p.Level >= script.Definition.LevelMinimum).ForEachPlayerAsync((session, _) =>
                session.SendPacketAsync(new QnamliPacket
                {
                    Type = QnamlType.RainbowBattle,
                    YesPacket = new ClientGuriPacket { Type = GuriPacketType.RainbowBattleRegistration },
                    Question = Game18NConstString.WantToTakePartInTheRainbowBattle,
                }));

            return true;
        }

        private async Task<IReadOnlyList<Lineup>> MatchAsync(IReadOnlyCollection<long> entrants)
        {
            if (_script is not { } script)
            {
                return [];
            }

            var signedUp = entrants.ToHashSet();
            await sessionRegistry.GetSessions().WherePlayer(p => !signedUp.Contains(p.CharacterId)).ForEachPlayerAsync((session, _) =>
                session.SendPacketAsync(new EsfPacket { Event = EsfEventType.RainbowBattle }));

            // Read again: someone may have cancelled while the others were told.
            var registered = sessionRegistry.GetSessionsOf(Lobby.Entrants)
                .Where(s => s.HasPlayerEntity)
                .ToList();
            await registered.ForEachPlayerAsync((session, _) =>
                session.SendPacketAsync(Search(BsInfoMode.Close, 0)));

            var ready = new Dictionary<long, ClientSession>();
            var levels = new List<(long CharacterId, byte Level, byte HeroLevel)>();
            var free = await engagements.WhoMayPlayAsync(registered, Undertaking.PlayBattle);
            await free.ForEachPlayerAsync((session, player) =>
            {
                levels.Add((player.CharacterId, player.Level, player.HeroLevel));
                ready[player.CharacterId] = session;
                return Task.CompletedTask;
            });
            var battles = Split(levels, script.Definition.TeamSizeMinimum, script.Definition.TeamSizeMaximum);
            if (battles.Count == 0)
            {
                await registered.ForEachPlayerAsync((session, _) =>
                    session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NobodyReadyRainbowBattle)));
            }

            return battles
                .Select(battle => battle.Select(p => (ready[p.CharacterId], p.Team)).ToList())
                .ToList();
        }

        private async Task LaunchAsync(IInstanceScript script, Lineup players)
        {
            var host = runHosts.For(script.Definition);
            var run = await scriptedInstanceService.InstantiateAsync(script, MapInstanceType.RainbowBattleInstance, host);
            if (run == null || mapInstanceRegistry.GetById(run.Rooms[script.Definition.Rooms[0].Key]) is not { } room)
            {
                return;
            }

            var teams = players.ToDictionary(p => p.Session, p => p.Team);
            await run.TakeInAndStartAsync(session => engagements.Allows(session, Undertaking.PlayBattle), teams.Keys, async (session, player) =>
            {
                var team = teams[session];
                host.Join(player.CharacterId, team);
                player.RainbowBattleTeam = team;
                player.RainbowBattleThawsAt = null;
                player.RainbowBattleKills = 0;
                player.Hp = player.MaxHp;
                player.Mp = player.MaxMp;
                var (x, y) = host.BaseCell(room, team);
                await mapChangeService.ChangeMapInstanceAsync(session, room.MapInstanceId, x, y);
            }, (session, player) => host.WelcomeAsync(player, teams[session]), (session, turnedAway) =>
            {
                host.Withdraw(session.Player.SelectedCharacterId, teams[session]);
                if (turnedAway is { } player)
                {
                    player.RainbowBattleTeam = null;
                }

                return engagements.TellWhyNotAsync(session, Undertaking.PlayBattle);
            });
        }

        private static BSInfoPacket Search(BsInfoMode mode, short seconds) => new()
        {
            Mode = mode,
            Title = BscPacketType.RainbowBattle,
            Time = seconds,
            Text = BsInfoText.WaitForEntry,
        };
    }
}
