//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.EngagementService;
using NosCore.GameObject.Services.EventService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.TransformationService;
using NosCore.Instances.Abstractions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Players = System.Collections.Generic.IReadOnlyList<NosCore.GameObject.Networking.ClientSession.ClientSession>;

namespace NosCore.GameObject.Services.LobbyService
{
    internal sealed record MiniGame(
        string Script, MapInstanceType Map, EsfEventType Event, BscPacketType Title,
        Game18NConstString StartsSoon, Game18NConstString Registration, Func<IPacket> Question,
        int MinimumPlayers, LogLanguageKey Failure, Func<IInstanceRunHost> Host,
        Func<PlayerComponentBundle, int, (int Look, Spot? Arrival)> Place, Func<PlayerComponentBundle, bool> Clear,
        Game18NConstString? Withdrawal = null, MessageType[]? Announcements = null,
        bool ClearBuffs = false, Func<IPacket>? Welcome = null)
    {
        public Task CloseWaitAsync(ClientSession session) => session.SendPacketAsync(Waiting(BsInfoMode.Close, 0));

        public BSInfoPacket Waiting(BsInfoMode mode, short seconds) => new()
        {
            Mode = mode,
            Title = Title,
            Time = seconds,
            Text = BsInfoText.WaitForEntry,
        };
    }

    public sealed class MiniGameService(
        IScriptedInstanceService scripts, IMapInstanceRegistry maps, IMapChangeService mapChange,
        ISessionRegistry sessions, ITransformationService transformations, IBuffService buffs, ICardCatalog cards,
        IRandomProvider random, ILogger<MiniGameService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
        TimeProvider time, ISignUpService signUps, IEngagementService engagements) : ISingletonService
    {
        public const short ArrivalCard = 635;
        public static readonly TimeSpan SignUpTime = TimeSpan.FromSeconds(29);

        internal MiniGameLobby Create(MiniGame game) => new(game, this, scripts, sessions, engagements, time, signUps);

        internal void Failed(LogLanguageKey key, Exception exception) => logger.LogError(exception, logLanguage[key]);

        internal async Task<bool> LaunchAsync(MiniGame game, IInstanceScript script, Players players)
        {
            var run = await scripts.InstantiateAsync(script, game.Map, game.Host());
            if (run == null || maps.GetById(run.Rooms[script.Definition.Rooms[0].Key]) is not { } room)
            {
                return false;
            }

            // Keep each player's place in the line-up even when someone before them cannot get in.
            var order = players.Select((session, index) => (session, index)).ToDictionary(p => p.session, p => p.index);
            await run.TakeInAndStartAsync(session => engagements.Allows(session, Undertaking.PlayMiniGame), players, async (session, player) =>
            {
                if (player.UseSp)
                {
                    await transformations.RemoveSpAsync(session);
                }

                if (player.IsVehicled)
                {
                    await transformations.RemoveVehicleAsync(session);
                }

                if (game.ClearBuffs)
                {
                    await buffs.ClearAsync(player);
                }

                var (look, arrival) = game.Place(player, order[session]);
                await transformations.ChangeMonsterFormAsync(session, look);
                var (x, y) = arrival ?? RandomCell(room);
                await mapChange.ChangeMapInstanceAsync(session, room.MapInstanceId, x, y);
            }, async (session, _) =>
            {
                if (game.Welcome != null)
                {
                    await session.SendPacketAsync(game.Welcome());
                }

                await game.CloseWaitAsync(session);
            }, async (session, turnedAway) =>
            {
                await game.CloseWaitAsync(session);
                await engagements.TellWhyNotAsync(session, Undertaking.PlayMiniGame);
                if (turnedAway is { } player && game.Clear(player))
                {
                    await transformations.RemoveMonsterFormAsync(session);
                }
            });

            return true;
        }

        internal Spot RandomCell(MapInstance room)
        {
            var (x, y) = room.Map.RandomWalkableCell(random, 100) ?? (0, 0);
            return new Spot(x, y);
        }

        internal async Task ReturnAsync(ClientSession session, PlayerComponentBundle player)
        {
            if (!player.IsAlive)
            {
                await player.ReviveAsync(fully: true);
            }

            if (player.InMonsterForm)
            {
                await transformations.RemoveMonsterFormAsync(session);
            }

            await session.SendPacketAsync(new EventPacket { Type = EventPacketType.ClearTimeSpaceUI });
            if (await mapChange.TryChangeMapAsync(session, player.MapId, player.MapX, player.MapY))
            {
                await GiveArrivalCardAsync(player);
            }
        }

        internal async Task GiveArrivalCardAsync(PlayerComponentBundle player)
        {
            if (!buffs.GetActiveBuffs(player).Any(b => b.CardId == ArrivalCard) && cards.GetCard(ArrivalCard) is { } card)
            {
                await buffs.ApplyAsync(player, card, cards.GetCardBCards(card.CardId), player);
            }
        }
    }

    internal sealed class MiniGameLobby : ILobbyActivity<long, Players>
    {
        private static readonly int[] StartWarnings = [30, 10, 5, 3, 2, 1];

        // The client puts the delay in front of the message.
        private const byte DelayThenMessage = 10;

        private readonly MiniGame _game;
        private readonly MiniGameService _service;
        private readonly IScriptedInstanceService _scripts;
        private readonly ISessionRegistry _sessions;
        private readonly IEngagementService _engagements;
        private readonly TimeProvider _time;
        private readonly ActivityLobby<long, Players> _lobby;
        private IInstanceScript? _script;

        public MiniGameLobby(MiniGame game, MiniGameService service, IScriptedInstanceService scripts,
            ISessionRegistry sessions, IEngagementService engagements, TimeProvider time, ISignUpService signUps)
        {
            _game = game;
            _service = service;
            _scripts = scripts;
            _sessions = sessions;
            _engagements = engagements;
            _time = time;
            _lobby = new ActivityLobby<long, Players>(this, time, signUps);
        }

        public TimeSpan SignUpTime => MiniGameService.SignUpTime;

        public Engagement SignedUpAs => Engagement.SignedUpForMiniGame;

        public bool IsRunning => _lobby.IsRunning;

        public bool TryStart(bool withCountdown) => _lobby.TryStart(withCountdown);

        public async Task SignUpAsync(ClientSession session)
        {
            if (!session.HasPlayerEntity || _lobby.IsSignedUp(session.Character.CharacterId)
                || !await _engagements.MaySignUpAsync(session, Undertaking.SignUpForMiniGame)
                || !_lobby.TrySignUp(session.Character.CharacterId, session.Character.CharacterId))
            {
                return;
            }

            var left = Math.Max(0, (_lobby.ClosesAt - _time.GetUtcNow()).TotalSeconds);
            await session.SendPacketAsync(new EsfPacket { Event = _game.Event });
            await session.SendPacketAsync(_game.Waiting(BsInfoMode.Open, (short)left));
        }

        public async Task CancelAsync(ClientSession session)
        {
            if (!session.HasPlayerEntity || !_lobby.TryWithdraw(session.Character.CharacterId))
            {
                return;
            }

            await _game.CloseWaitAsync(session);
            if (_game.Withdrawal is { } line)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, line));
            }
        }

        public void Failed(Exception exception) => _service.Failed(_game.Failure, exception);

        public async Task<bool> PrepareAsync()
        {
            _script ??= await _scripts.LoadScriptAsync(_game.Script);
            return _script != null;
        }

        public Task ClosedAsync(IReadOnlyCollection<long> entrants) => _script != null
            ? Task.CompletedTask
            : StopWaitingAsync(_sessions.GetSessionsOf(entrants));

        private Task StopWaitingAsync(IEnumerable<ClientSession> players, bool tooFew = false) =>
            players.ForEachPlayerAsync(async (session, player) =>
            {
                // Let a sign-up finish opening the window. A cancellation may already have closed it.
                using var packets = await session.PacketLock.AcquireAsync();
                if (!_lobby.TryWithdraw(player.CharacterId))
                {
                    return;
                }

                if (tooFew && _game.MinimumPlayers > 1)
                {
                    await session.SendPacketsAsync(player.GenerateRefusal(Game18NConstString.NotEnoughPlayersRegistered));
                }

                await _game.CloseWaitAsync(session);
            });

        public async Task AnnounceAsync(Game18NConstString delay, int amount)
        {
            foreach (var type in _game.Announcements ?? [MessageType.EventCountdown])
            {
                var line = I18NPackets.Msgi(type, _game.StartsSoon, DelayThenMessage, (int)delay, amount);
                await _sessions.GetSessions(EventCountdown.OnABaseMap).ForEachPlayerAsync((session, _) =>
                    session.SendPacketAsync(line));
            }
        }

        public async Task<bool> OpenAsync(DateTimeOffset closesAt)
        {
            await _sessions.GetSessions(EventCountdown.OnABaseMap).ForEachPlayerAsync(async (session, _) =>
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.EventRegistration, _game.Registration));
                await session.SendPacketAsync(_game.Question());
            });

            return true;
        }

        public async Task<IReadOnlyList<Players>> MatchAsync(IReadOnlyCollection<long> entrants)
        {
            await _sessions.GetSessions().ForEachPlayerAsync((session, _) =>
                session.SendPacketAsync(new EsfPacket { Event = _game.Event }));

            // Read again: someone may have cancelled while the others were told.
            var joining = await _engagements.WhoMayPlayAsync(_sessions.GetSessionsOf(_lobby.Entrants), Undertaking.PlayMiniGame);
            var enough = joining.Count >= _game.MinimumPlayers;
            await StopWaitingAsync(_sessions.GetSessionsOf(entrants).Except(enough ? joining : []), tooFew: !enough);

            return enough ? [joining] : [];
        }

        public async Task<bool> LaunchAsync(Players players)
        {
            if (_script is { } script && await _service.LaunchAsync(_game, script, players))
            {
                return true;
            }

            await StopWaitingAsync(players);
            return false;
        }

        public Task WarnAsync(ScriptedInstanceRun run, double left, ref int warned)
        {
            // A tick that comes late says only the warning it has reached.
            var due = Array.FindLastIndex(StartWarnings, seconds => left <= seconds);
            if (due < warned)
            {
                return Task.CompletedTask;
            }

            warned = due + 1;
            var warning = Announcement(_game.StartsSoon);
            warning.ArgumentType = DelayThenMessage;
            warning.Game18NArguments.Add((int)Game18NConstString.InSeconds);
            warning.Game18NArguments.Add(StartWarnings[due]);
            return run.BroadcastAsync(warning);
        }

        public static SayiPacket Announcement(Game18NConstString message, SayColorType colour = SayColorType.Yellow) => new()
        {
            VisualType = VisualType.Player,
            VisualId = null,
            Type = colour,
            Message = message,
        };
    }
}
