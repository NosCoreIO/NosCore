//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.EventPackets;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.EventService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.LobbyService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.TransformationService;
using NosCore.Instances.Abstractions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.UI;
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Dodgers = System.Collections.Generic.IReadOnlyList<NosCore.GameObject.Networking.ClientSession.ClientSession>;

namespace NosCore.GameObject.Services.DodgeMeteorService
{
    // One of the two meteors: the monster that is shown, the skill it casts on itself, the effects of the cast and
    // of the burst, the skill's wait as the burst's line carries it, the share of their full HP a player near the
    // burst loses and how long after its cast the meteor bursts.
    public sealed record MeteorKind(short VNum, short Skill, short CastEffect, short BurstEffect, short Cooldown,
        int DamagePercent, TimeSpan Fuse);

    public class DodgeMeteorService(
        IScriptedInstanceService scriptedInstanceService,
        IMapInstanceRegistry mapInstanceRegistry,
        IMapChangeService mapChangeService,
        ISessionRegistry sessionRegistry,
        ITransformationService transformationService,
        IBuffService buffService,
        ICardCatalog cardCatalog,
        INpcMonsterCatalog npcMonsters,
        IItemThrowService itemThrowService,
        IItemGenerationService itemGenerationService,
        IItemDeliveryService itemDelivery,
        IGameEventDispatcher gameEvents,
        IHeuristic distanceCalculator,
        IRandomProvider random,
        IClock clock,
        ILogger<DodgeMeteorService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, TimeProvider time)
        : IDodgeMeteorService, ISingletonService
    {
        public const string Script = "dodge-meteor";

        // What every player in the raid looks like.
        public const int PlayerLook = 1000206;

        // In the traces three meteors in four were of the first kind. It burst about 2.85 s after its cast and
        // took 9050 of 18180 HP, 50 for each full hundred; the other burst about 1.3 s after its cast and took
        // 14480, 80 for each full hundred.
        public static readonly MeteorKind Meteor = new(2116, 1264, 4430, 4021, 20, 50, TimeSpan.FromMilliseconds(2850));
        public static readonly MeteorKind HeavyMeteor = new(2117, 1265, 4286, 4287, 15, 80, TimeSpan.FromMilliseconds(1300));

        // A burst reaches the players this near: both skills' range in the game's data. The nearest burst of
        // the trace that spared a player standing still was four cells one way and five the other.
        public const int BurstRange = 4;

        // Each meteor casts its skill at one of the players some time after it appears: in the traces anything
        // from 0.3 to 1.6 s, spread evenly, for both kinds.
        public const int CastAfterAtLeast = 300;
        public const int CastAfterAtMost = 1600;

        // The run's own tick comes once a second, too seldom for the casts and the bursts.
        public static readonly TimeSpan MeteorTick = TimeSpan.FromMilliseconds(100);

        // No packet trace shows how few players are too few; the raid of the trace had ten.
        public const int MinimumPlayers = 2;

        // The card every player is given on going home.
        public const short ArrivalCard = 635;

        // What the raid throws on the floor between rounds and pays each player on leaving: both players of the
        // trace were out in the fourth round and received ten.
        public const short Coin = 5947;
        public const short Reward = 10;

        public static readonly TimeSpan SignUpTime = TimeSpan.FromSeconds(29);

        // A round is 29 waves two seconds apart, the first two seconds in; then the players are told the
        // meteors come again ten seconds later.
        public static readonly TimeSpan FirstWave = TimeSpan.FromSeconds(2);
        public static readonly TimeSpan WaveEvery = TimeSpan.FromSeconds(2);
        public const int WavesInARound = 29;
        public static readonly TimeSpan RoundLength = TimeSpan.FromSeconds(60);
        public static readonly TimeSpan Pause = TimeSpan.FromSeconds(10);

        // The coins of the trace were thrown a second after the round was called over.
        public static readonly TimeSpan CoinsAfter = TimeSpan.FromSeconds(1);

        // Everyone of the trace was out before the fourth round ended, so how many rounds there are is not known.
        public const int Rounds = 4;

        // A player with no HP left keeps lying there this long, then is moved back.
        public static readonly TimeSpan OutDelay = TimeSpan.FromSeconds(3);

        // No packet trace shows a raid with players left at its end; they are moved back after the same wait.
        public static readonly TimeSpan ReturnDelay = OutDelay;

        private const byte MeteorFacing = 2;

        private static readonly int[] StartWarnings = [30, 10, 5, 3, 2, 1];

        // The client formats the delay line with the first two arguments and puts it before the message.
        private const byte DelayThenMessage = 10;

        private IInstanceScript? _script;
        private ActivityLobby<long, Dodgers>? _lobby;

        private ActivityLobby<long, Dodgers> Lobby => LazyInitializer.EnsureInitialized(ref _lobby,
            () => new ActivityLobby<long, Dodgers>(new Activity(this), time));

        public bool IsRunning => Lobby.IsRunning;

        public static TimeSpan CountdownLength => EventCountdown.Length;

        // Each wave of the first round had twelve meteors of the first kind and four of the other; each round
        // after it four and two more.
        public static int MeteorsInAWave(int round) => 12 + 4 * round;

        public static int HeavyMeteorsInAWave(int round) => 4 + 2 * round;

        // Nothing was thrown after the first round of the trace, fifteen coins after the second and twenty
        // after the third.
        public static int CoinsAfterRound(int round) => round == 0 ? 0 : 10 + 5 * round;

        public bool TryStart(bool withCountdown) => Lobby.TryStart(withCountdown);

        public async Task SignUpAsync(ClientSession session)
        {
            if (!session.HasPlayerEntity || session.Character.MapInstance?.Kind.IsOpenWorld != true
                || !session.Character.IsAlive || await session.RefusesRaidTeamAsync()
                || !Lobby.TrySignUp(session.Character.CharacterId, session.Character.CharacterId))
            {
                return;
            }

            var left = Math.Max(0, (Lobby.ClosesAt - time.GetUtcNow()).TotalSeconds);
            await session.SendPacketAsync(new EsfPacket { Event = EsfEventType.DodgeMeteor });
            await session.SendPacketAsync(Waiting(BsInfoMode.Open, (short)left));
        }

        public async Task CancelAsync(ClientSession session)
        {
            if (!session.HasPlayerEntity || !Lobby.TryWithdraw(session.Character.CharacterId))
            {
                return;
            }

            await session.SendPacketAsync(Waiting(BsInfoMode.Close, 0));
            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default,
                Game18NConstString.RegistrationForTheDodgeMeteorWasWithdrawn));
        }

        public Task PlayerDownAsync(PlayerComponentBundle player)
        {
            if (player.MapInstance is not { MapInstanceType: MapInstanceType.DodgeMeteorInstance } room
                || scriptedInstanceService.GetRun(room.MapInstanceId) is not { Host: RunHost host } run)
            {
                return Task.CompletedTask;
            }

            return run.RunHostAsync(() => host.OutAsync(player));
        }

        private sealed class Activity(DodgeMeteorService service) : ILobbyActivity<long, Dodgers>
        {
            public TimeSpan SignUpTime => DodgeMeteorService.SignUpTime;

            public Task<bool> PrepareAsync() => service.PrepareAsync();

            public Task AnnounceAsync(Game18NConstString delay, int amount) => service.AnnounceAsync(delay, amount);

            public Task<bool> OpenAsync(DateTimeOffset closesAt) => service.InviteAsync();

            public Task<IReadOnlyList<Dodgers>> MatchAsync(IReadOnlyCollection<long> entrants) =>
                service.MatchAsync(entrants);

            public Task<bool> LaunchAsync(Dodgers match) => service.LaunchAsync(match);

            public void Failed(Exception exception) => service.Failed(exception);
        }

        private void Failed(Exception exception) => logger.LogError(exception, logLanguage[LogLanguageKey.DODGE_METEOR_FAILED]);

        private async Task<bool> PrepareAsync()
        {
            _script ??= await scriptedInstanceService.LoadScriptAsync(Script);
            return _script != null;
        }

        private async Task AnnounceAsync(Game18NConstString delay, int amount)
        {
            var line = I18NPackets.Msgi(MessageType.EventCountdown, Game18NConstString.TheDodgeMeteorRaidStartsSoon,
                DelayThenMessage, (int)delay, amount);
            foreach (var session in sessionRegistry.GetSessions(EventCountdown.OnABaseMap).ToList())
            {
                await session.SendPacketAsync(line);
            }
        }

        private async Task<bool> InviteAsync()
        {
            foreach (var session in sessionRegistry.GetSessions(EventCountdown.OnABaseMap).ToList())
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.EventRegistration,
                    Game18NConstString.CanNowRegisterForTheDodgeMeteorRaid));
                await session.SendPacketAsync(new DodgeMeteorQuestionPacket());
            }

            return true;
        }

        private async Task<IReadOnlyList<Dodgers>> MatchAsync(IReadOnlyCollection<long> entrants)
        {
            foreach (var session in sessionRegistry.GetSessions(s => s.HasPlayerEntity).ToList())
            {
                await session.SendPacketAsync(new EsfPacket { Event = EsfEventType.DodgeMeteor });
            }

            // Read again: someone may have cancelled while the others were told.
            var joining = sessionRegistry.GetSessionsOf(Lobby.Entrants)
                .Where(CanJoin)
                .ToList();
            var enough = joining.Count >= MinimumPlayers;
            foreach (var session in sessionRegistry.GetSessionsOf(entrants).Where(s => s.HasPlayerEntity && !(enough && joining.Contains(s))))
            {
                if (!enough)
                {
                    await session.SendPacketsAsync(session.Character.GenerateRefusal(Game18NConstString.NotEnoughPlayersRegistered));
                }

                await session.SendPacketAsync(Waiting(BsInfoMode.Close, 0));
            }

            return enough ? [joining] : [];
        }

        private static bool CanJoin(ClientSession session) =>
            session.TryGetCharacter(out var player) && player.IsAlive && player.MapInstance?.Kind.IsOpenWorld == true;

        private async Task<bool> LaunchAsync(Dodgers players)
        {
            if (_script is not { } script)
            {
                return false;
            }

            var host = new RunHost(this);
            var run = await scriptedInstanceService.InstantiateAsync(script, MapInstanceType.DodgeMeteorInstance, host);
            if (run == null || mapInstanceRegistry.GetById(run.Rooms[script.Definition.Rooms[0].Key]) is not { } room)
            {
                return false;
            }

            foreach (var session in players)
            {
                // Whoever left, fell or went elsewhere while the others were taken in stays out.
                using var turn = await session.PacketLock.AcquireAsync();
                if (!CanJoin(session))
                {
                    continue;
                }

                var player = session.Character;
                if (player.UseSp)
                {
                    await transformationService.RemoveSpAsync(session);
                }

                if (player.IsVehicled)
                {
                    await transformationService.RemoveVehicleAsync(session);
                }

                player.DodgeMeteor = new MeteorDodger();
                await transformationService.ChangeMonsterFormAsync(session, PlayerLook);
                var (x, y) = RandomCell(room);
                await mapChangeService.ChangeMapInstanceAsync(session, room.MapInstanceId, x, y);
            }

            foreach (var session in players.Where(s => s.HasPlayerEntity))
            {
                await session.SendPacketAsync(Waiting(BsInfoMode.Close, 0));
            }

            await run.StartAsync();
            return true;
        }

        private IClock Clock => clock;

        private TimeProvider Time => time;

        private IRandomProvider Random => random;

        private IBuffService Buffs => buffService;

        private IGameEventDispatcher GameEvents => gameEvents;

        private IHeuristic Distance => distanceCalculator;

        private INpcMonsterCatalog Monsters => npcMonsters;

        private IItemThrowService Items => itemThrowService;

        private (short X, short Y) RandomCell(MapInstance room) => room.Map.RandomWalkableCell(random, 100) ?? (0, 0);

        // A player brought down in the raid is told it was not completed and paid before going home; those
        // still standing at its end have been told and paid already.
        private async Task ReturnAsync(ClientSession session)
        {
            var player = session.Character;
            var dodger = player.DodgeMeteor;
            player.DodgeMeteor = null;
            if (dodger is { LeavesAt: not null, Rewarded: false })
            {
                await session.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.TheDodgeMeteorRaidNotComplete));
                await PayAsync(player);
            }

            if (!player.IsAlive)
            {
                await player.ReviveAsync(fully: true);
            }

            if (player.InMonsterForm)
            {
                await transformationService.RemoveMonsterFormAsync(session);
            }

            await session.SendPacketAsync(new EventPacket { Type = EventPacketType.ClearTimeSpaceUI });
            await mapChangeService.ChangeMapAsync(session, player.MapId, player.MapX, player.MapY);
            await GiveArrivalCardAsync(player);
        }

        private Task PayAsync(PlayerComponentBundle player) =>
            itemDelivery.DeliverAsync(player, itemGenerationService.Create(Coin, Reward), ItemOverflow.AnnouncedParcel);

        private async Task GiveArrivalCardAsync(PlayerComponentBundle player)
        {
            if (!buffService.GetActiveBuffs(player).Any(b => b.CardId == ArrivalCard) && cardCatalog.GetCard(ArrivalCard) is { } card)
            {
                await buffService.ApplyAsync(player, card, cardCatalog.GetCardBCards(card.CardId), player);
            }
        }

        private static BSInfoPacket Waiting(BsInfoMode mode, short seconds) => new()
        {
            Mode = mode,
            Title = BscPacketType.DodgeMeteor,
            Time = seconds,
            Text = BsInfoText.WaitForEntry,
        };

        private static SayiPacket Announcement(Game18NConstString message) => new()
        {
            VisualType = VisualType.Player,
            VisualId = null,
            Type = SayColorType.Yellow,
            Message = message,
        };

        private sealed class Falling(MonsterComponentBundle monster, MeteorKind kind, Instant castsAt, Instant burstsAt)
        {
            public MonsterComponentBundle Monster => monster;

            public MeteorKind Kind => kind;

            public Instant CastsAt => castsAt;

            public Instant BurstsAt => burstsAt;

            public bool HasCast { get; set; }
        }

        // One raid: its start, its rounds, the meteors on their way down and the players they bring down. Every
        // hook runs on the run's own queue, one at a time.
        private sealed class RunHost(DodgeMeteorService service) : IInstanceRunHost
        {
            private readonly List<Falling> _meteors = [];
            private MapInstance? _room;
            private Instant? _opensAt;
            private Instant _roundStartedAt;
            private int _round;
            private int _waves;
            private bool _roundOver;
            private bool _coinsThrown;
            private bool _open;
            private volatile bool _closed;
            private int _warned;
            private int _aim;

            public string Name => Script;

            public bool StartsOnFirstEntry => false;

            public TimeSpan ReturnDelay => DodgeMeteorService.ReturnDelay;

            // The script's countdown is the wait before the first meteors.
            public Task CountdownAsync(ScriptedInstanceRun run, MapInstance room, TimeSpan length)
            {
                _room = room;
                _opensAt = service.Clock.GetCurrentInstant().Plus(Duration.FromTimeSpan(length));
                return Task.CompletedTask;
            }

            public async Task TickAsync(ScriptedInstanceRun run)
            {
                if (_closed || _room is not { } room || _opensAt is not { } opensAt)
                {
                    return;
                }

                var now = service.Clock.GetCurrentInstant();
                if (_open)
                {
                    await BurstAsync(run, room, now);
                    await PlayRoundAsync(run, room, now);
                    return;
                }

                var left = (opensAt - now).TotalSeconds;
                if (left <= 0)
                {
                    await OpenAsync(run, now);
                    return;
                }

                // A tick that comes late says only the warning it has reached.
                var due = Array.FindLastIndex(StartWarnings, seconds => left <= seconds);
                if (due < _warned)
                {
                    return;
                }

                _warned = due + 1;
                var warning = Announcement(Game18NConstString.TheDodgeMeteorRaidStartsSoon);
                warning.ArgumentType = DelayThenMessage;
                warning.Game18NArguments.Add((int)Game18NConstString.InSeconds);
                warning.Game18NArguments.Add(StartWarnings[due]);
                await run.BroadcastAsync(warning);
            }

            // Those brought down leave three seconds later, also while the others wait to leave after the end.
            public async Task HudTickAsync(ScriptedInstanceRun run)
            {
                var now = service.Clock.GetCurrentInstant();
                foreach (var session in run.Players().Where(s => s.HasPlayerEntity).ToList())
                {
                    if (session.Character.DodgeMeteor is { LeavesAt: { } leavesAt } && now >= leavesAt)
                    {
                        await service.ReturnAsync(session);
                    }
                }
            }

            // The raid ends with players still standing only once its last round is over: they have completed it.
            public async Task EndedAsync(ScriptedInstanceRun run, EndStateType state)
            {
                if (_room is { } room)
                {
                    foreach (var meteor in _meteors)
                    {
                        var monster = meteor.Monster;
                        monster.IsAlive = false;
                        await room.SendPacketAsync(monster.GenerateOut());
                    }
                }

                _meteors.Clear();
                if (state != EndStateType.Success)
                {
                    return;
                }

                await Standing(run).PayBeforeTheyLeaveAsync(standing => standing.ForEveryPlayerAtOnceAsync(async (session, player) =>
                {
                    player.DodgeMeteor = new MeteorDodger(Rewarded: true);
                    await session.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow,
                        Game18NConstString.TheDodgeMeteorRaidSuccessfullyCompleted));
                    await service.PayAsync(player);
                }));
            }

            public Task ReturnAsync(ClientSession session) => service.ReturnAsync(session);

            // A raid whose players are all out is closed without having ended.
            public Task ClosedAsync(ScriptedInstanceRun run)
            {
                _closed = true;
                return Task.CompletedTask;
            }

            // The player lies where they fell, in their own look, until they are moved out.
            public async Task OutAsync(PlayerComponentBundle player)
            {
                if (player.DodgeMeteor is not { LeavesAt: null } dodger)
                {
                    return;
                }

                player.DodgeMeteor = dodger with
                {
                    LeavesAt = service.Clock.GetCurrentInstant().Plus(Duration.FromTimeSpan(OutDelay)),
                };
                await player.OnMapAsync(() =>
                {
                    player.Update(static (ref HealthComponent health) =>
                    {
                        health.Hp = 0;
                        health.IsAlive = false;
                    });
                    return Task.CompletedTask;
                });
                await player.SendPacketAsync(player.GenerateStat());
                if (player.LeaveMonsterForm() && player.MapInstance is { } room)
                {
                    await room.SendPacketAsync(player.GenerateCMode());
                }
            }

            // Every player's look is sent to the room once more as the first round begins.
            private async Task OpenAsync(ScriptedInstanceRun run, Instant now)
            {
                _open = true;
                _roundStartedAt = now;
                foreach (var session in Standing(run))
                {
                    await run.BroadcastAsync(session.Character.GenerateCMode());
                }

                _ = WatchMeteorsAsync(run);
            }

            private async Task WatchMeteorsAsync(ScriptedInstanceRun run)
            {
                try
                {
                    while (!run.IsOver && !_closed)
                    {
                        await Task.Delay(MeteorTick, service.Time);
                        await run.RunHostAsync(() => _room is { } room
                            ? BurstAsync(run, room, service.Clock.GetCurrentInstant())
                            : Task.CompletedTask);
                    }
                }
                catch (Exception exception)
                {
                    service.Failed(exception);
                }
            }

            private async Task PlayRoundAsync(ScriptedInstanceRun run, MapInstance room, Instant now)
            {
                var into = (now - _roundStartedAt).ToTimeSpan();
                while (_waves < WavesInARound && into >= FirstWave + WaveEvery * _waves)
                {
                    var appearedAt = _roundStartedAt.Plus(Duration.FromTimeSpan(FirstWave + WaveEvery * _waves));
                    _waves++;
                    await SendWaveAsync(room, Meteor, MeteorsInAWave(_round), appearedAt);
                    await SendWaveAsync(room, HeavyMeteor, HeavyMeteorsInAWave(_round), appearedAt);
                }

                if (into < RoundLength)
                {
                    return;
                }

                if (_round == Rounds - 1)
                {
                    if (_meteors.Count == 0)
                    {
                        run.Succeed();
                    }

                    return;
                }

                if (!_roundOver)
                {
                    _roundOver = true;
                    await run.BroadcastAsync(Announcement(Game18NConstString.TheMeteorComesAgainTenSecondsLater));
                    await run.BroadcastAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.TheMeteorComesAgainTenSecondsLater));
                }

                if (!_coinsThrown && into >= RoundLength + CoinsAfter)
                {
                    _coinsThrown = true;
                    for (var i = 0; i < CoinsAfterRound(_round); i++)
                    {
                        var (x, y) = service.RandomCell(room);
                        await service.Items.ThrowAsync(room, new Spot(x, y), 0, [new ItemPile(Coin, 1, 1)]);
                    }
                }

                if (into >= RoundLength + Pause)
                {
                    _round++;
                    _roundStartedAt = _roundStartedAt.Plus(Duration.FromTimeSpan(RoundLength + Pause));
                    _waves = 0;
                    _roundOver = false;
                    _coinsThrown = false;
                }
            }

            private async Task SendWaveAsync(MapInstance room, MeteorKind kind, int count, Instant appearedAt)
            {
                if (service.Monsters.GetNpcMonster(kind.VNum) is not { } data)
                {
                    return;
                }

                for (var i = 0; i < count; i++)
                {
                    var (x, y) = service.RandomCell(room);
                    // Neither hostile nor wandering: a meteor only waits where it fell for its burst.
                    var monster = room.SummonMonster(data, x, y, false, MeteorFacing);
                    monster.IsMoving = false;
                    await room.SendPacketAsync(monster.GenerateIn(SpawnEffectType.Summon));
                    var castsAt = appearedAt.Plus(Duration.FromMilliseconds(service.Random.Next(CastAfterAtLeast, CastAfterAtMost + 1)));
                    _meteors.Add(new Falling(monster, kind, castsAt, castsAt.Plus(Duration.FromTimeSpan(kind.Fuse))));
                }
            }

            // A meteor casts its skill at one player, the players in turn, then bursts on itself and on every
            // player near enough, and is gone.
            private async Task BurstAsync(ScriptedInstanceRun run, MapInstance room, Instant now)
            {
                // The last player out closes the room, and its meteors are gone with it.
                if (_closed)
                {
                    return;
                }

                foreach (var meteor in _meteors.ToList())
                {
                    var monster = meteor.Monster;
                    if (!meteor.HasCast && now >= meteor.CastsAt)
                    {
                        meteor.HasCast = true;
                        var standing = Standing(run);
                        if (standing.Count > 0)
                        {
                            await room.SendPacketAsync(new CtPacket
                            {
                                VisualType = VisualType.Monster,
                                VisualId = monster.VisualId,
                                TargetVisualType = VisualType.Player,
                                TargetId = standing[_aim++ % standing.Count].Character.CharacterId,
                                CastAnimationId = 0,
                                CastEffect = meteor.Kind.CastEffect,
                                SkillId = meteor.Kind.Skill,
                            });
                        }
                    }

                    if (now < meteor.BurstsAt)
                    {
                        continue;
                    }

                    _meteors.Remove(meteor);
                    await room.SendPacketAsync(Burst(meteor, monster, true, 100, 0, SuPacketHitMode.NoDamageFail, monster.Hp, monster.MaxHp));
                    foreach (var session in Standing(run))
                    {
                        var player = session.Character;
                        if ((int)service.Distance.GetDistance((player.PositionX, player.PositionY),
                                (monster.PositionX, monster.PositionY)) > BurstRange)
                        {
                            continue;
                        }

                        var damage = player.MaxHp / 100 * meteor.Kind.DamagePercent;
                        var left = Math.Max(0, player.Hp - damage);
                        if (left > 0)
                        {
                            player.Hp = left;
                            await session.SendPacketAsync(player.GenerateStat());
                        }

                        await room.SendPacketAsync(Burst(meteor, player, left > 0,
                            BarPercentages.StruckHp(left, player.MaxHp, left > 0), damage,
                            SuPacketHitMode.AttackedInAoe, left, player.MaxHp));
                        if (left == 0)
                        {
                            await OutAsync(player);
                        }
                    }

                    await monster.DieByOwnHandAsync(service.Buffs, service.GameEvents);
                }
            }

            private static List<ClientSession> Standing(ScriptedInstanceRun run) =>
                run.Players().Where(s => s.TryGetCharacter(out var player) && player is { IsAlive: true, DodgeMeteor.LeavesAt: null }).ToList();

            private static SuPacket Burst(Falling meteor, IAliveEntity target, bool alive, byte percent, int damage,
                SuPacketHitMode hit, int hp, int maxHp) => new()
            {
                VisualType = VisualType.Monster,
                VisualId = meteor.Monster.VisualId,
                TargetVisualType = target.VisualType,
                TargetId = target.VisualId,
                SkillVnum = meteor.Kind.Skill,
                SkillCooldown = meteor.Kind.Cooldown,
                AttackAnimation = 0,
                SkillEffect = meteor.Kind.BurstEffect,
                PositionX = 0,
                PositionY = 0,
                TargetIsAlive = alive,
                HpPercentage = percent,
                Damage = (uint)damage,
                HitMode = hit,
                SkillTypeMinusOne = 0,
                TargetCurrentHp = hp,
                TargetMaxHp = maxHp,
            };
        }
    }
}
