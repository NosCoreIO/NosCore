//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Algorithm.IceBreakerRewardService;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EngagementService;
using NosCore.GameObject.Services.EventService;
using NosCore.GameObject.Services.LobbyService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.GameObject.Ecs.Components;

namespace NosCore.GameObject.Services.IceBreakerService
{
    public class IceBreakerService(
        IScriptedInstanceService scriptedInstanceService,
        IMapInstanceRegistry mapInstanceRegistry,
        IMapChangeService mapChangeService,
        ISessionRegistry sessionRegistry,
        IRandomProvider random,
        IIceBreakerRewardService rewardService,
        IOptions<WorldConfiguration> worldConfiguration,
        ILogger<IceBreakerService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, TimeProvider time,
        ISignUpService signUps, IEngagementService engagements,
        IPenaltyService penaltyService, IClock clock) : IIceBreakerService, ISingletonService
    {
        public const string Script = "ice-breaker";
        public const int MaxPlayers = 50;
        public const byte FrozenEffect = 35;

        // The client formats the delay line with the first two arguments and puts it before the message,
        // which it formats with the last two.
        private const byte DelayThenTwoNumbers = 9;

        // "Icebreaker time has elapsed" follows the start by 9 s when nobody signs up.
        public static readonly TimeSpan SignUpTime = TimeSpan.FromSeconds(9);

        private IInstanceScript? _script;
        private ActivityLobby<ClientSession, ScriptedInstanceRun>? _lobby;
        private int _bracket;
        private int _runBracket;
        private ScriptedInstanceRun? _signUpRun;
        private bool _played;
        private volatile MapInstance? _signUpMap;
        private int _signUpBracket;
        private readonly Lock _endSync = new();
        private DateTimeOffset? _freeSince = time.GetUtcNow();

        private ActivityLobby<ClientSession, ScriptedInstanceRun> Lobby =>
            LazyInitializer.EnsureInitialized(ref _lobby, () => new ActivityLobby<ClientSession, ScriptedInstanceRun>(new Activity(this), time, signUps));

        public bool IsRunning => Lobby.IsRunning;

        public static TimeSpan CountdownLength => EventCountdown.Length;

        // The next Icebreaker counts from the end of the last one, so a run that is played puts the
        // next one back by as long as it lasted.
        public DateTimeOffset? FreeSince
        {
            get
            {
                lock (_endSync)
                {
                    return _freeSince;
                }
            }
        }

        private void Ended()
        {
            lock (_endSync)
            {
                _freeSince ??= time.GetUtcNow();
            }
        }

        public bool TryStart(bool withCountdown) => Lobby.TryStart(withCountdown);

        public async Task JoinAsync(ClientSession session)
        {
            if (!session.HasPlayerEntity)
            {
                return;
            }

            var character = session.Character;
            // Held until they are inside: an Icebreaker closed on its last empty moment would keep the fee.
            using var held = _signUpRun?.TryHoldOpen();
            if (held == null || _signUpMap is not { } mapInstance)
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.CanNotJoinStartedIceBreaker));
                return;
            }

            if (!await engagements.MaySignUpAsync(session, Undertaking.JoinIcebreaker) || mapInstance.Sessions.Count >= MaxPlayers)
            {
                return;
            }

            var bracket = Volatile.Read(ref _signUpBracket);
            if (character.Level < rewardService.GetLevelMinimum(bracket) || character.Level > rewardService.GetLevelMaximum(bracket))
            {
                return;
            }

            var fee = rewardService.GetEntryFee(bracket);
            if (!await character.TrySpendGoldAsync(fee, I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughGold)))
            {
                return;
            }
            var (x, y) = RandomCell(mapInstance);
            await mapChangeService.ChangeMapInstanceAsync(session, mapInstance.MapInstanceId, x, y);
        }

        public async Task FreezeAsync(PlayerComponentBundle player)
        {
            await player.OnMapAsync(() =>
            {
                player.StandUp(player.MaxHp, player.MaxMp);
                player.NoMove = true;
                player.NoAttack = true;
                return Task.CompletedTask;
            });
            if (player.MapInstance is { } mapInstance)
            {
                await mapInstance.SendPacketAsync(I18NPackets.Msgi2(MessageType.Default, Game18NConstString.IsFrozen, 1, player.Name));
            }

            await player.SendPacketAsync(player.GenerateStat());
            await player.SendPacketAsync(player.GenerateCond());
        }

        private sealed class Activity(IceBreakerService service) : ILobbyActivity<ClientSession, ScriptedInstanceRun>
        {
            public TimeSpan SignUpTime => IceBreakerService.SignUpTime;

            public Engagement SignedUpAs => Engagement.SignedUpForMiniGame;

            public Task<bool> PrepareAsync() => service.PrepareAsync();

            public Task AnnounceAsync(Game18NConstString delay, int amount) => service.AnnounceAsync(delay, amount);

            public Task<bool> OpenAsync(DateTimeOffset closesAt) => service.OpenAsync();

            public Task<IReadOnlyList<ScriptedInstanceRun>> MatchAsync(IReadOnlyCollection<ClientSession> entrants) =>
                Task.FromResult<IReadOnlyList<ScriptedInstanceRun>>(service.CloseSignUp() is { } run ? [run] : []);

            public Task<bool> LaunchAsync(ScriptedInstanceRun run) => service.LaunchAsync(run);

            public void Failed(Exception exception) => service.Failed(exception);

            public void Ended()
            {
                service.CloseSignUp();
                if (!service._played)
                {
                    service.Ended();
                }
            }
        }

        private void Failed(Exception exception) => logger.LogError(exception, logLanguage[LogLanguageKey.ICE_BREAKER_FAILED]);

        private async Task<bool> PrepareAsync()
        {
            _runBracket = _bracket;
            _bracket = (_bracket + 1) % rewardService.BracketCount;
            _played = false;
            lock (_endSync)
            {
                _freeSince = null;
            }

            _script ??= await scriptedInstanceService.LoadScriptAsync(Script);
            return _script != null;
        }

        private Task AnnounceAsync(Game18NConstString delay, int amount) => AnnounceAsync(delay, amount,
            rewardService.GetLevelMinimum(_runBracket), rewardService.GetLevelMaximum(_runBracket));

        private async Task<bool> OpenAsync()
        {
            var bracket = _runBracket;
            if (_script is not { } script
                || await scriptedInstanceService.InstantiateAsync(script, MapInstanceType.IceBreakerInstance, new RunHost(this, bracket, clock)) is not { } run
                || mapInstanceRegistry.GetById(run.Rooms[script.Definition.Rooms[0].Key]) is not { } mapInstance)
            {
                return false;
            }

            await sessionRegistry.BroadcastPacketAsync(I18NPackets.Msgi(MessageType.Notification, Game18NConstString.IcebreakerStarted));
            Volatile.Write(ref _signUpBracket, bracket);
            _signUpRun = run;
            _signUpMap = mapInstance;
            var levelMinimum = rewardService.GetLevelMinimum(bracket);
            var levelMaximum = rewardService.GetLevelMaximum(bracket);
            await sessionRegistry.GetSessions().WherePlayer(p => p.Level >= levelMinimum && p.Level <= levelMaximum
                && p.MapInstance?.Kind.IsOpenWorld == true).ForEachPlayerAsync((session, _) =>
                session.SendPacketAsync(new QnamliPacket
                {
                    Type = QnamlType.IceBreaker,
                    YesPacket = new NosCore.Packets.ClientPackets.UI.GuriPacket { Type = GuriPacketType.IceBreaker },
                    Question = Game18NConstString.AskJoinIcebreaker,
                    ArgumentType = 4,
                    Game18NArguments = { rewardService.GetEntryFee(bracket) },
                }));

            return true;
        }

        private ScriptedInstanceRun? CloseSignUp()
        {
            _signUpMap = null;
            return Interlocked.Exchange(ref _signUpRun, null);
        }

        // Once under way the run reports its own end.
        private async Task<bool> LaunchAsync(ScriptedInstanceRun run)
        {
            if (await scriptedInstanceService.DisposeIfEmptyAsync(run))
            {
                await sessionRegistry.BroadcastPacketAsync(I18NPackets.Msgi(MessageType.Notification, Game18NConstString.IcebreakerTimeElapsed));
                return true;
            }

            await run.StartAsync();
            _played = true;
            return true;
        }

        private sealed class RunHost(IceBreakerService service, int bracket, IClock clock) : IInstanceRunHost
        {
            private readonly FallPlayback _falls = new(clock);

            public string Name => service.NameOf(bracket);

            public bool StartsOnFirstEntry => false;

            public Task PlayerDownAsync(ScriptedInstanceRun run, PlayerComponentBundle player)
            {
                _falls.Start(player);
                return service.FreezeAsync(player);
            }

            public async Task TickAsync(ScriptedInstanceRun run)
            {
                await _falls.ShowStandingUpAsync(run);
                await run.Players().ForEachPlayerAsync((_, player) =>
                    run.IsDown(player.CharacterId) ? run.BroadcastAsync(player.GenerateEff(FrozenEffect)) : Task.CompletedTask);
            }

            public async Task EndedAsync(ScriptedInstanceRun run, EndStateType state)
            {
                service.Ended();
                var paying = Task.CompletedTask;
                if (state == EndStateType.Success)
                {
                    var winners = run.Players()
                        .Where(s => s.TryGetCharacter(out var player) && !run.IsDown(player.CharacterId))
                        .ToList();
                    await run.BroadcastAsync(I18NPackets.Msgi(MessageType.Default, winners.Count == 0
                        ? Game18NConstString.EverybodyIsFrozen
                        : Game18NConstString.IceBreakerOver));
                    paying = winners.PayBeforeTheyLeaveAsync(paid =>
                        paid.ForEveryPlayerAtOnceAsync((_, winner) => service.RewardAsync(bracket, winner)));
                    await Task.WhenAny(paying);
                }

                await run.BroadcastAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ReturnToStartingPosition));
                await paying;
            }

            public Task ReturnAsync(ClientSession session) => _falls.TakeHomeAsync(session, () => service.ReturnAsync(session));
        }

        private async Task RewardAsync(int bracket, PlayerComponentBundle character)
        {
            var gold = rewardService.GetGold(bracket);
            await character.OnPlayersMapAsync(() =>
            {
                character.EarnGold(gold, worldConfiguration.Value.MaxGoldAmount);
                character.Dignity = Math.Max(character.Dignity, (short)100);
                return character.SendPacketAsync(character.GenerateGold());
            });

            await character.GainReputationAsync(penaltyService, rewardService.GetReputation(character.Level));
            await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.EarnedReputationAndReward, 4, gold));
        }

        private string NameOf(int bracket) => $"Icebreaker {rewardService.GetLevelMinimum(bracket)}+";

        private async Task ReturnAsync(ClientSession session)
        {
            await ThawAsync(session.Character);
            await mapChangeService.ChangeMapAsync(session, session.Character.MapId, session.Character.MapX,
                session.Character.MapY);
        }

        private async Task ThawAsync(PlayerComponentBundle character)
        {
            await character.OnMapAsync(() =>
            {
                character.NoMove = false;
                character.NoAttack = false;
                return Task.CompletedTask;
            });
            await character.SendPacketAsync(character.GenerateCond());
        }

        private (short X, short Y) RandomCell(MapInstance mapInstance)
        {
            return mapInstance.Map.RandomWalkableCell(random, 100) ?? (0, 0);
        }

        // Unlike the Instant Combat's, the Icebreaker's lines come as a notification only, with no chat copy.
        private Task AnnounceAsync(Game18NConstString delay, int amount, byte levelMinimum, byte levelMaximum) =>
            sessionRegistry.BroadcastPacketAsync(I18NPackets.Msgi(MessageType.Notification, Game18NConstString.IceBreakerWillStartForLevels,
                DelayThenTwoNumbers, (int)delay, amount, levelMinimum, levelMaximum));
    }
}
