//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NodaTime;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.EngagementService;
using NosCore.GameObject.Services.EventService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.LobbyService;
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
using NosCore.Packets.ServerPackets.SheepFarm;
using NosCore.Packets.ServerPackets.UI;
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Flock = System.Collections.Generic.IReadOnlyList<NosCore.GameObject.Networking.ClientSession.ClientSession>;

namespace NosCore.GameObject.Services.SheepFarmService
{
    public class SheepFarmService(
        IScriptedInstanceService scriptedInstanceService,
        IMapInstanceRegistry mapInstanceRegistry,
        IMapChangeService mapChangeService,
        ISessionRegistry sessionRegistry,
        ITransformationService transformationService,
        IBuffService buffService,
        IItemGenerationService itemGenerationService,
        IItemDeliveryService itemDelivery,
        ICardCatalog cardCatalog,
        IGameEventDispatcher gameEvents,
        IHeuristic distanceCalculator,
        IRandomProvider random,
        IClock clock,
        ILogger<SheepFarmService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, TimeProvider time,
        ISignUpService signUps, IEngagementService engagements)
        : ISheepFarmService, ISingletonService
    {
        public const string Script = "sheep-farm";

        // What every player in the raid looks like.
        public const int PlayerMorph = 1000009;

        public const int CatchRange = 2;
        public const int SheepPoints = 5;
        public const int PlayerPoints = 20;

        // The card a player carries from each revival until the next fall, and from going home.
        public const short RevivalCard = 635;

        public static readonly TimeSpan SignUpTime = TimeSpan.FromSeconds(29);
        public static readonly TimeSpan CatchCooldown = TimeSpan.FromSeconds(10);
        public static readonly TimeSpan DownTime = TimeSpan.FromSeconds(20);

        public static readonly TimeSpan ReturnDelay = TimeSpan.FromSeconds(11);

        // The farm is told so once, a minute before the ranking closes.
        public static readonly TimeSpan LastMinute = TimeSpan.FromMinutes(4);

        public const short GiftBox = 5951;
        public const short Coin = 5947;

        private static readonly int[] StartWarnings = [30, 10, 5, 3, 2, 1];

        // The client formats the delay line with the first two arguments and puts it before the message.
        private const byte DelayThenMessage = 10;

        // The client puts the number that follows into the line.
        private const byte NumberArgument = 4;

        // The client reads what follows as an item and an amount.
        private const byte ItemAndAmount = 2;

        private const uint CatchAnimation = 11;

        private IInstanceScript? _script;
        private ActivityLobby<long, Flock>? _lobby;

        private ActivityLobby<long, Flock> Lobby => LazyInitializer.EnsureInitialized(ref _lobby,
            () => new ActivityLobby<long, Flock>(new Activity(this), time, signUps));

        public bool IsRunning => Lobby.IsRunning;

        public static TimeSpan CountdownLength => EventCountdown.Length;

        // By rank on the final ranking, from 1.
        public static (short GiftBoxes, short Coins) Prize(int rank) => rank switch
        {
            1 => (3, 15),
            2 => (2, 10),
            3 => (1, 10),
            _ => (1, 7),
        };

        public bool TryStart(bool withCountdown) => Lobby.TryStart(withCountdown);

        public async Task SignUpAsync(ClientSession session)
        {
            if (!session.HasPlayerEntity || Lobby.IsSignedUp(session.Character.CharacterId)
                || !await engagements.MaySignUpAsync(session, Undertaking.SignUpForMiniGame)
                || !Lobby.TrySignUp(session.Character.CharacterId, session.Character.CharacterId))
            {
                return;
            }

            var left = Math.Max(0, (Lobby.ClosesAt - time.GetUtcNow()).TotalSeconds);
            await session.SendPacketAsync(new EsfPacket { Event = EsfEventType.SheepFarm });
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
                Game18NConstString.RegistrationForTheSheepFarmWasWithdrawn));
        }

        public Task CatchAsync(ClientSession session, VisualType targetType, long targetId)
        {
            if (!session.HasPlayerEntity
                || session.Character.MapInstance is not { MapInstanceType: MapInstanceType.SheepFarmInstance } room
                || scriptedInstanceService.GetRun(room.MapInstanceId) is not { Host: RunHost host } run)
            {
                return Task.CompletedTask;
            }

            var player = session.Character;
            return run.RunHostAsync(() => host.CatchAsync(run, player, targetType, targetId));
        }

        public Task PlayerDownAsync(PlayerComponentBundle player)
        {
            if (player.MapInstance is not { MapInstanceType: MapInstanceType.SheepFarmInstance } room
                || scriptedInstanceService.GetRun(room.MapInstanceId) is not { Host: RunHost host } run)
            {
                return Task.CompletedTask;
            }

            return run.RunHostAsync(() => host.DownAsync(player));
        }

        private sealed class Activity(SheepFarmService service) : ILobbyActivity<long, Flock>
        {
            public TimeSpan SignUpTime => SheepFarmService.SignUpTime;

            public Engagement SignedUpAs => Engagement.SignedUpForMiniGame;

            public Task<bool> PrepareAsync() => service.PrepareAsync();

            public Task AnnounceAsync(Game18NConstString delay, int amount) => service.AnnounceAsync(delay, amount);

            public Task<bool> OpenAsync(DateTimeOffset closesAt) => service.InviteAsync();

            public Task<IReadOnlyList<Flock>> MatchAsync(IReadOnlyCollection<long> entrants) =>
                service.MatchAsync(entrants);

            public Task<bool> LaunchAsync(Flock match) => service.LaunchAsync(match);

            public void Failed(Exception exception) => service.Failed(exception);
        }

        private void Failed(Exception exception) => logger.LogError(exception, logLanguage[LogLanguageKey.SHEEP_FARM_FAILED]);

        private async Task<bool> PrepareAsync()
        {
            _script ??= await scriptedInstanceService.LoadScriptAsync(Script);
            return _script != null;
        }

        private async Task AnnounceAsync(Game18NConstString delay, int amount)
        {
            foreach (var type in new[] { MessageType.Notification, MessageType.Default })
            {
                var line = I18NPackets.Msgi(type, Game18NConstString.TheSheepFarmRaidStartsSoon, DelayThenMessage, (int)delay, amount);
                await sessionRegistry.GetSessions(EventCountdown.OnABaseMap).ForEachPlayerAsync((session, _) =>
                    session.SendPacketAsync(line));
            }
        }

        private async Task<bool> InviteAsync()
        {
            await sessionRegistry.GetSessions(EventCountdown.OnABaseMap).ForEachPlayerAsync(async (session, _) =>
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.EventRegistration,
                    Game18NConstString.CanNowRegisterForTheSheepFarmRaid));
                await session.SendPacketAsync(new QnamliPacket
                {
                    Type = QnamlType.SheepFarm,
                    YesPacket = new NosCore.Packets.ClientPackets.UI.GuriPacket { Type = GuriPacketType.SheepFarmJoin },
                    Question = Game18NConstString.WantToJoinTheSheepFarmRaid,
                });
            });

            return true;
        }

        private async Task<IReadOnlyList<Flock>> MatchAsync(IReadOnlyCollection<long> entrants)
        {
            await sessionRegistry.GetSessions().ForEachPlayerAsync((session, _) =>
                session.SendPacketAsync(new EsfPacket { Event = EsfEventType.SheepFarm }));

            // Read again: someone may have cancelled while the others were told.
            var joining = await engagements.WhoMayPlayAsync(sessionRegistry.GetSessionsOf(Lobby.Entrants), Undertaking.PlayMiniGame);
            await sessionRegistry.GetSessionsOf(entrants).Except(joining).ForEachPlayerAsync((session, _) =>
                session.SendPacketAsync(Waiting(BsInfoMode.Close, 0)));

            return joining.Count == 0 ? [] : [joining];
        }

        private async Task<bool> LaunchAsync(Flock players)
        {
            if (_script is not { } script)
            {
                return false;
            }

            var host = new RunHost(this);
            var run = await scriptedInstanceService.InstantiateAsync(script, MapInstanceType.SheepFarmInstance, host);
            if (run == null || mapInstanceRegistry.GetById(run.Rooms[script.Definition.Rooms[0].Key]) is not { } room)
            {
                return false;
            }

            await run.TakeInAndStartAsync(session => engagements.Allows(session, Undertaking.PlayMiniGame), players, async (session, player) =>
            {
                if (player.UseSp)
                {
                    await transformationService.RemoveSpAsync(session);
                }

                if (player.IsVehicled)
                {
                    await transformationService.RemoveVehicleAsync(session);
                }

                await buffService.ClearAsync(player);
                player.SheepFarm = new SheepFarmHunter();
                await WearTheRaidsLookAsync(session);
                var (x, y) = RandomCell(room);
                await mapChangeService.ChangeMapInstanceAsync(session, room.MapInstanceId, x, y);
            }, async (session, _) =>
            {
                await session.SendPacketAsync(new SrlstPacket { Type = SrlstType.Open });
                await session.SendPacketAsync(Waiting(BsInfoMode.Close, 0));
            }, TurnedAwayAsync);

            return true;
        }

        private async Task TurnedAwayAsync(ClientSession session, PlayerComponentBundle? turnedAway)
        {
            await session.SendPacketAsync(Waiting(BsInfoMode.Close, 0));
            await engagements.TellWhyNotAsync(session, Undertaking.PlayMiniGame);
            if (turnedAway is { } player && player.SheepFarm != null)
            {
                player.SheepFarm = null;
                await transformationService.RemoveMonsterFormAsync(session);
            }
        }

        private Task WearTheRaidsLookAsync(ClientSession session) =>
            transformationService.ChangeMonsterFormAsync(session, PlayerMorph);

        private IClock Clock => clock;

        private IBuffService Buffs => buffService;

        private IGameEventDispatcher GameEvents => gameEvents;

        private ISessionRegistry Sessions => sessionRegistry;

        private IHeuristic Distance => distanceCalculator;

        private (short X, short Y) RandomCell(MapInstance room) => room.Map.RandomWalkableCell(random, 100) ?? (0, 0);

        private async Task ReturnAsync(ClientSession session)
        {
            var player = session.Character;
            player.SheepFarm = null;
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
            await GiveRevivalCardAsync(player);
            await session.SendPacketAsync(new SrlstPacket { Type = SrlstType.Close });
        }

        private async Task GiveRevivalCardAsync(PlayerComponentBundle player)
        {
            if (!buffService.GetActiveBuffs(player).Any(b => b.CardId == RevivalCard) && cardCatalog.GetCard(RevivalCard) is { } card)
            {
                await buffService.ApplyAsync(player, card, cardCatalog.GetCardBCards(card.CardId), player);
            }
        }

        private Task PayAsync(PlayerComponentBundle player, short vNum, short amount) =>
            itemDelivery.GiveAsync(player, itemGenerationService.Create(vNum, amount),
                player.GenerateSayi(SayColorType.Yellow, Game18NConstString.ReceivedThisItem, ItemAndAmount, vNum, amount));

        private static BSInfoPacket Waiting(BsInfoMode mode, short seconds) => new()
        {
            Mode = mode,
            Title = BscPacketType.SheepFarm,
            Time = seconds,
            Text = BsInfoText.WaitForEntry,
        };

        private static SayiPacket Announcement(SayColorType colour, Game18NConstString message) => new()
        {
            VisualType = VisualType.Player,
            VisualId = null,
            Type = colour,
            Message = message,
        };

        // One raid's start and the catches made in it. Every hook runs on the run's own queue, one at a time.
        private sealed class RunHost(SheepFarmService service) : IInstanceRunHost
        {
            private Instant? _opensAt;
            private bool _open;
            private bool _lastMinuteTold;
            private int _warned;

            public string Name => Script;

            public bool StartsOnFirstEntry => false;

            public TimeSpan ReturnDelay => SheepFarmService.ReturnDelay;

            // The script's countdown is the wait before the catching opens.
            public Task CountdownAsync(ScriptedInstanceRun run, MapInstance room, TimeSpan length)
            {
                _opensAt = service.Clock.GetCurrentInstant().Plus(Duration.FromTimeSpan(length));
                return Task.CompletedTask;
            }

            public async Task TickAsync(ScriptedInstanceRun run)
            {
                if (_opensAt is not { } opensAt)
                {
                    return;
                }

                var left = (opensAt - service.Clock.GetCurrentInstant()).TotalSeconds;
                if (_open)
                {
                    if (!_lastMinuteTold && -left >= LastMinute.TotalSeconds)
                    {
                        _lastMinuteTold = true;
                        await run.BroadcastAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.ServerWillShutdownInAMinute));
                    }

                    return;
                }

                if (left <= 0)
                {
                    _open = true;
                    await run.BroadcastAsync(new SrlstPacket { Type = SrlstType.Start });
                    await run.BroadcastAsync(new ShOpenPacket());
                    await run.BroadcastAsync(Announcement(SayColorType.Red, Game18NConstString.TheSheepFarmRaidStartsSoon));
                    await run.BroadcastAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.TheSheepFarmRaidStartsSoon));
                    return;
                }

                // A tick that comes late says only the warning it has reached.
                var due = Array.FindLastIndex(StartWarnings, seconds => left <= seconds);
                if (due < _warned)
                {
                    return;
                }

                _warned = due + 1;
                var warning = Announcement(SayColorType.Yellow, Game18NConstString.TheSheepFarmRaidStartsSoon);
                warning.ArgumentType = DelayThenMessage;
                warning.Game18NArguments.Add((int)Game18NConstString.InSeconds);
                warning.Game18NArguments.Add(StartWarnings[due]);
                await run.BroadcastAsync(warning);
            }

            // Revivals and cooldowns keep running once the ranking is out, while the players wait to leave.
            public async Task HudTickAsync(ScriptedInstanceRun run)
            {
                var now = service.Clock.GetCurrentInstant();
                await run.Players().ForEachPlayerAsync(async (session, player) =>
                {
                    if (player.SheepFarm is not { } hunter)
                    {
                        return;
                    }

                    if (hunter.CatchesAgainAt is { } again && now >= again)
                    {
                        hunter = hunter with { CatchesAgainAt = null };
                        player.SheepFarm = hunter;
                        if (run.EndState == null)
                        {
                            await player.SendPacketAsync(new ShOpenPacket());
                        }
                    }

                    if (hunter.RevivesAt is { } revivesAt && now >= revivesAt)
                    {
                        await StandUpAsync(session, player, hunter);
                    }
                });
            }

            public async Task CatchAsync(ScriptedInstanceRun run, PlayerComponentBundle player, VisualType targetType, long targetId)
            {
                var now = service.Clock.GetCurrentInstant();
                if (!_open || player.SheepFarm is not { RevivesAt: null } hunter || !player.IsAlive
                    || player.MapInstance is not { } room || hunter.CatchesAgainAt is { } again && now < again)
                {
                    return;
                }

                switch (targetType)
                {
                    case VisualType.Monster when room.GetMonsterById((int)targetId) is { IsAlive: true } sheep:
                        if (await TooFarAsync(player, sheep))
                        {
                            return;
                        }

                        await CaughtAsync(run, player, hunter with { Score = hunter.Score + SheepPoints, Sheep = hunter.Sheep + 1 }, now);
                        await sheep.DieByOwnHandAsync(service.Buffs, service.GameEvents);
                        break;
                    case VisualType.Player when targetId != player.CharacterId
                        && service.Sessions.GetSessionByCharacterId(targetId) is { HasPlayerEntity: true } session
                        && session.Character is { IsAlive: true, SheepFarm: { RevivesAt: null } prey } victim
                        && victim.MapInstance?.MapInstanceId == room.MapInstanceId:
                        if (await TooFarAsync(player, victim))
                        {
                            return;
                        }

                        await FellAsync(run, victim, prey, player, now);
                        await CaughtAsync(run, player, hunter with { Score = hunter.Score + PlayerPoints, Kills = hunter.Kills + 1 }, now);
                        await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Center, Game18NConstString.TheEnemyIsAlreadyDefeated));
                        break;
                }
            }

            public async Task DownAsync(PlayerComponentBundle player)
            {
                if (player.SheepFarm is not { RevivesAt: null } hunter)
                {
                    return;
                }

                player.SheepFarm = hunter with
                {
                    RevivesAt = service.Clock.GetCurrentInstant().Plus(Duration.FromTimeSpan(DownTime)),
                };
                await player.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.WillReviveInTwentySeconds));
            }

            // Whoever reached a score first ranks before the others with the same one. In the packet traces every
            // player who ended above 0 points was paid, and none who ended on 0 or below, not even in third place.
            public Task EndedAsync(ScriptedInstanceRun run, EndStateType state) =>
                run.Players().PayBeforeTheyLeaveAsync(players => PayRankingAsync(run, players));

            private async Task PayRankingAsync(ScriptedInstanceRun run, IReadOnlyList<ClientSession> players)
            {
                var ranking = players.WherePlayer(p => p.SheepFarm is { Score: > 0 })
                    .Select(s => (Session: s, Hunter: s.TryGetCharacter(out var player) ? player.SheepFarm.GetValueOrDefault() : default))
                    .OrderByDescending(r => r.Hunter.Score).ThenBy(r => r.Hunter.ScoredAt).ToList();
                await run.BroadcastAsync(new SrlstPacket { Type = SrlstType.End });
                for (var i = 0; i < ranking.Count; i++)
                {
                    // Someone who left meanwhile keeps their rank, so the others are paid by their own.
                    if (!ranking[i].Session.TryGetCharacter(out var player) || player.SheepFarm == null)
                    {
                        continue;
                    }

                    var (giftBoxes, coins) = Prize(i + 1);
                    await service.PayAsync(player, GiftBox, giftBoxes);
                    await service.PayAsync(player, Coin, coins);
                }
            }

            public Task ReturnAsync(ClientSession session) => service.ReturnAsync(session);

            private async Task<bool> TooFarAsync(PlayerComponentBundle player, IAliveEntity target)
            {
                var distance = (int)service.Distance.GetDistance((player.PositionX, player.PositionY),
                    (target.PositionX, target.PositionY));
                if (distance <= CatchRange)
                {
                    return false;
                }

                await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Center, Game18NConstString.ToFarAway, NumberArgument, CatchRange));
                return true;
            }

            private async Task CaughtAsync(ScriptedInstanceRun run, PlayerComponentBundle player, SheepFarmHunter hunter, Instant now)
            {
                hunter = hunter with { ScoredAt = now, CatchesAgainAt = now.Plus(Duration.FromTimeSpan(CatchCooldown)) };
                player.SheepFarm = hunter;
                await run.BroadcastAsync(new GuriPacket
                {
                    Type = GuriPacketType.CharacterAnimation,
                    Argument = (uint)VisualType.Player,
                    EntityId = player.CharacterId,
                    Value = CatchAnimation,
                    SecondValue = 0,
                });
                await run.BroadcastAsync(Score(player, hunter));
                await player.SendPacketAsync(new ShClosePacket());
            }

            private async Task FellAsync(ScriptedInstanceRun run, PlayerComponentBundle victim, SheepFarmHunter prey,
                PlayerComponentBundle killer, Instant now)
            {
                prey = prey with { Score = prey.Score - PlayerPoints, ScoredAt = now, RevivesAt = now.Plus(Duration.FromTimeSpan(DownTime)) };
                victim.SheepFarm = prey;
                await victim.OnMapAsync(() =>
                {
                    victim.Update(static (ref HealthComponent health) =>
                    {
                        health.Hp = 0;
                        health.IsAlive = false;
                    });
                    return Task.CompletedTask;
                });
                await run.BroadcastAsync(Score(victim, prey));
                await service.Buffs.ClearAsync(victim);
                await victim.SendPacketAsync(victim.GenerateStat());
                await victim.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.WillReviveInTwentySeconds));
                await run.BroadcastAsync(new NosCore.Packets.ServerPackets.Battle.DiePacket
                {
                    VisualType = victim.VisualType,
                    VisualId = victim.VisualId,
                    TargetVisualType = killer.VisualType,
                    TargetId = killer.VisualId,
                });
            }

            private async Task StandUpAsync(ClientSession session, PlayerComponentBundle player, SheepFarmHunter hunter)
            {
                player.SheepFarm = hunter with { RevivesAt = null };
                await player.ReviveAsync(fully: true);
                // Falling to anything but a catch takes a monster's look away.
                if (!player.InMonsterForm)
                {
                    await service.WearTheRaidsLookAsync(session);
                }

                if (player.MapInstance is { } room)
                {
                    var (x, y) = service.RandomCell(room);
                    await player.TeleportAsync(x, y);
                }

                await service.GiveRevivalCardAsync(player);
            }

            private static SrlstPacket Score(PlayerComponentBundle player, SheepFarmHunter hunter) => new()
            {
                Type = SrlstType.Score,
                CharacterId = player.CharacterId,
                Name = player.Name,
                Score = hunter.Score,
                Sheep = hunter.Sheep,
                Kills = hunter.Kills,
            };
        }
    }
}
