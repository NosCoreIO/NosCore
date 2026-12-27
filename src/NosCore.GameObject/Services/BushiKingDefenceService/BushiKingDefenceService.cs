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
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.TransformationService;
using NosCore.Instances.Abstractions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.PathFinder.Interfaces;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Lineup = System.Collections.Generic.IReadOnlyList<(NosCore.GameObject.Networking.ClientSession.ClientSession Session, NosCore.GameObject.Ecs.Components.BushiKingSide Side)>;

namespace NosCore.GameObject.Services.BushiKingDefenceService
{
    public class BushiKingDefenceService(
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
        ILogger<BushiKingDefenceService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, TimeProvider time,
        ISignUpService signUps, IEngagementService engagements)
        : IBushiKingDefenceService, ISingletonService
    {
        public const string Script = "bushi-king-defence";

        public const short King = 839;

        // The looks the players wore in the raid traced on 2026-12-23: one each, the same on both sides and for every
        // class. What picks a player's look is not in the trace; here it is drawn at random.
        public static readonly IReadOnlyList<int> PlayerLooks = [1000581, 1000752, 1000769, 1000815, 1001383, 1001505];
        public const short RedSoldier = 2201;
        public const short BlueSoldier = 2200;
        public const short Heavy = 2202;
        public const short Runner = 2203;

        // What a soldier drops, and the first of the soldiers a drop calls in for the side of whoever picks it up.
        public const short FirstDrop = 5952;
        public const short LastDrop = 5956;
        public const short FirstReinforcement = 2204;

        // No packet trace shows how few players are too few; two is what two sides need.
        public const int MinimumPlayers = 2;

        // A strike from further is answered "too far" with this number. In the trace of 2026-12-23 the strikes
        // landed from up to five cells along the row and four across it, and none from six along and four across.
        public const int StrikeRange = 6;

        // By the positions last reported, the skill of the first trace landed from 6 to 8 cells.
        public const int SkillRange = 8;

        // The share of their full HP a player loses to the raid's skill: one at 18180 HP was left 14616 a moment
        // after it, which is a fifth less and one tick of their own recovery more.
        public const int SkillDamagePercent = 20;

        // What felling a soldier adds to the count a player is shown.
        public const int PointsForASoldier = 10;

        // What the raid pays those who felled at least one soldier: the winners two of the first and ten of the
        // second, the others five of the second.
        public const short WinnersPrize = 5957;
        public const short Coin = 5947;
        public const short WinnersPrizeAmount = 2;
        public const short WinnersCoins = 10;
        public const short LosersCoins = 5;

        // The card a player struck by the raid's skill carries for two seconds.
        public const short SkillCard = 386;

        // The card every player is given on standing up again and on going home.
        public const short ArrivalCard = 635;

        // One soldier in this many drops something as it falls: five did among the fifty-odd of one trace and
        // sixteen among the hundred and six of another.
        public const int DropOdds = 8;

        public static readonly TimeSpan SignUpTime = TimeSpan.FromSeconds(29);

        // The attack button shuts with every strike that lands and opens again this long after: 0.3 s in about
        // two strikes of three of the trace, 0.6 s in the others.
        public static readonly TimeSpan StrikeCooldown = TimeSpan.FromMilliseconds(500);

        // A player whose last HP the skill takes is held in place this long, then falls, and stands up at their
        // side's end after as long again, with fewer points.
        public static readonly TimeSpan HeldTime = TimeSpan.FromSeconds(10);
        public static readonly TimeSpan DownTime = TimeSpan.FromSeconds(10);
        public const int PointsLostByFalling = 5;

        // The players of the traces used the skill 12.4 s apart at the fastest.
        public static readonly TimeSpan SkillCooldown = TimeSpan.FromSeconds(12);

        public static readonly TimeSpan FirstWave = TimeSpan.FromSeconds(1);
        public static readonly TimeSpan WaveEvery = TimeSpan.FromSeconds(3);

        // "Time's up" is said this long after a king falls, and everyone leaves a second later.
        public static readonly TimeSpan TimesUpDelay = TimeSpan.FromSeconds(19);
        public static readonly TimeSpan ReturnDelay = TimeSpan.FromSeconds(20);

        public static readonly Spot RedArrival = new(35, 13);
        public static readonly Spot BlueArrival = new(38, 59);
        public static readonly Spot RedKingAt = new(6, 36);
        public static readonly Spot BlueKingAt = new(66, 36);
        public static readonly Spot RedGate = new(10, 35);
        public static readonly Spot BlueGate = new(62, 37);

        // A drop lies on the row beside the lane of the side whose player felled the soldier, between these columns.
        public const short RedDropRow = 33;
        public const short BlueDropRow = 39;
        private const short DropFrom = 30;
        private const short DropTo = 58;

        private const byte RedKingFacing = 1;
        private const byte BlueKingFacing = 3;
        private const byte SoldierFacing = 2;

        private static readonly int[] StartWarnings = [30, 10, 5, 3, 2, 1];

        // The client formats the delay line with the first two arguments and puts it before the message.
        private const byte DelayThenMessage = 10;

        // The client puts the number that follows into the line.
        private const byte NumberArgument = 4;

        // The client reads what follows as an item and an amount.
        private const byte ItemAndAmount = 2;

        private const uint StrikeAnimation = 11;
        private const int StrikeEffect = 201;
        private const int SkillEffect = 595;
        private const int SoldierCooldown = 10;
        private const int SoldierAnimation = 11;

        // The start's clock line carries this twice in every packet trace.
        private const int StartClock = -48000;

        private IInstanceScript? _script;
        private ActivityLobby<long, Lineup>? _lobby;

        private ActivityLobby<long, Lineup> Lobby => LazyInitializer.EnsureInitialized(ref _lobby,
            () => new ActivityLobby<long, Lineup>(new Activity(this), time, signUps));

        public bool IsRunning => Lobby.IsRunning;

        public static TimeSpan CountdownLength => EventCountdown.Length;

        // The part of a king's full HP a soldier takes when it reaches it: 1288 of 193262 for the two common
        // soldiers, and 6442, 19326, 12884, 10171, 5223, 3865 and 24157 for the others.
        public static int KingDamageDivisor(short vNum) => vNum switch
        {
            RedSoldier or BlueSoldier => 150,
            Heavy => 30,
            Runner => 10,
            2204 => 15,
            2206 => 37,
            2207 => 50,
            2208 => 8,
            _ => 19,
        };

        // What one strike takes from a soldier: 192 from the common ones, 25 and 77 from the two rarer kinds, and
        // 96, 64 and 48 from the first three of the called-in ones. Nobody struck the last two, which are given
        // the common figure.
        public static int StrikeDamage(short vNum) => vNum switch
        {
            Heavy => 25,
            Runner => 77,
            2204 => 96,
            2205 => 64,
            2206 => 48,
            _ => 192,
        };

        // The soldiers of the trace walk half as fast again as their own data says.
        public static byte MarchSpeed(byte speed) => (byte)(speed * 3 / 2);

        // The cells a soldier covers each second: 4 at speed 10 and 12, 5 at 13 and 15.
        public static int Stride(byte marchSpeed) => (marchSpeed + 2) / 3;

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
            await session.SendPacketAsync(new EsfPacket { Event = EsfEventType.BushiKingDefence });
            await session.SendPacketAsync(Waiting(BsInfoMode.Open, (short)left));
        }

        public async Task CancelAsync(ClientSession session)
        {
            if (session.HasPlayerEntity && Lobby.TryWithdraw(session.Character.CharacterId))
            {
                await session.SendPacketAsync(Waiting(BsInfoMode.Close, 0));
            }
        }

        public Task StrikeAsync(ClientSession session, VisualType targetType, long targetId) =>
            targetType == VisualType.Monster && Raid(session) is { } raid
                ? raid.Run.RunHostAsync(() => raid.Host.StrikeAsync(raid.Run, session.Character, targetId))
                : Task.CompletedTask;

        public Task UseSkillAsync(ClientSession session, VisualType targetType, long targetId) =>
            targetType == VisualType.Player && Raid(session) is { } raid
                ? raid.Run.RunHostAsync(() => raid.Host.UseSkillAsync(raid.Run, session.Character, targetId))
                : Task.CompletedTask;

        public Task CollectAsync(ClientSession session, short itemVNum) =>
            itemVNum is >= FirstDrop and <= LastDrop && Raid(session) is { } raid && session.Character.BushiKing is { } defender
                ? raid.Run.RunHostAsync(() => raid.Host.ReinforceAsync(defender.Side, (short)(FirstReinforcement + itemVNum - FirstDrop)))
                : Task.CompletedTask;

        private (ScriptedInstanceRun Run, RunHost Host)? Raid(ClientSession session) =>
            session.HasPlayerEntity
            && session.Character.MapInstance is { MapInstanceType: MapInstanceType.BushiKingDefenceInstance } room
            && scriptedInstanceService.GetRun(room.MapInstanceId) is { Host: RunHost host } run
                ? (run, host)
                : null;

        private sealed class Activity(BushiKingDefenceService service) : ILobbyActivity<long, Lineup>
        {
            public TimeSpan SignUpTime => BushiKingDefenceService.SignUpTime;

            public Engagement SignedUpAs => Engagement.SignedUpForMiniGame;

            public Task<bool> PrepareAsync() => service.PrepareAsync();

            public Task AnnounceAsync(Game18NConstString delay, int amount) => service.AnnounceAsync(delay, amount);

            public Task<bool> OpenAsync(DateTimeOffset closesAt) => service.InviteAsync();

            public Task<IReadOnlyList<Lineup>> MatchAsync(IReadOnlyCollection<long> entrants) =>
                service.MatchAsync(entrants);

            public Task<bool> LaunchAsync(Lineup match) => service.LaunchAsync(match);

            public void Failed(Exception exception) => service.Failed(exception);
        }

        private void Failed(Exception exception) => logger.LogError(exception, logLanguage[LogLanguageKey.BUSHI_KING_DEFENCE_FAILED]);

        private async Task<bool> PrepareAsync()
        {
            _script ??= await scriptedInstanceService.LoadScriptAsync(Script);
            return _script != null;
        }

        private async Task AnnounceAsync(Game18NConstString delay, int amount)
        {
            var line = I18NPackets.Msgi(MessageType.EventCountdown, Game18NConstString.TheBushiKingDefenceRaidStartsSoon,
                DelayThenMessage, (int)delay, amount);
            await sessionRegistry.GetSessions(EventCountdown.OnABaseMap).ForEachPlayerAsync((session, _) =>
                session.SendPacketAsync(line));
        }

        private async Task<bool> InviteAsync()
        {
            await sessionRegistry.GetSessions(EventCountdown.OnABaseMap).ForEachPlayerAsync(async (session, _) =>
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.EventRegistration,
                    Game18NConstString.CannowRegisterForTheBushiKingDefenceRaid));
                await session.SendPacketAsync(new BushiKingQuestionPacket());
            });

            return true;
        }

        private async Task<IReadOnlyList<Lineup>> MatchAsync(IReadOnlyCollection<long> entrants)
        {
            await sessionRegistry.GetSessions().ForEachPlayerAsync((session, _) =>
                session.SendPacketAsync(new EsfPacket { Event = EsfEventType.BushiKingDefence }));

            // Read again: someone may have cancelled while the others were told.
            var joining = await engagements.WhoMayPlayAsync(sessionRegistry.GetSessionsOf(Lobby.Entrants), Undertaking.PlayMiniGame);
            var enough = joining.Count >= MinimumPlayers;
            await sessionRegistry.GetSessionsOf(entrants).Where(s => !(enough && joining.Contains(s))).ForEachPlayerAsync(async (session, player) =>
            {
                if (!enough)
                {
                    await session.SendPacketsAsync(player.GenerateRefusal(Game18NConstString.NotEnoughPlayersRegistered));
                }

                await session.SendPacketAsync(Waiting(BsInfoMode.Close, 0));
            });

            // Dealt out in turn, so the sides differ by one player at most.
            return enough
                ? [joining.Select((session, i) => (session, i % 2 == 0 ? BushiKingSide.Red : BushiKingSide.Blue)).ToList()]
                : [];
        }

        private async Task<bool> LaunchAsync(Lineup players)
        {
            if (_script is not { } script)
            {
                return false;
            }

            var host = new RunHost(this);
            var run = await scriptedInstanceService.InstantiateAsync(script, MapInstanceType.BushiKingDefenceInstance, host);
            if (run == null || mapInstanceRegistry.GetById(run.Rooms[script.Definition.Rooms[0].Key]) is not { } room)
            {
                return false;
            }

            var sides = players.ToDictionary(p => p.Session, p => p.Side);
            await run.TakeInAndStartAsync(session => engagements.Allows(session, Undertaking.PlayMiniGame), sides.Keys, async (session, player) =>
            {
                var side = sides[session];
                if (player.UseSp)
                {
                    await transformationService.RemoveSpAsync(session);
                }

                if (player.IsVehicled)
                {
                    await transformationService.RemoveVehicleAsync(session);
                }

                player.BushiKing = new BushiKingDefender(side);
                await transformationService.ChangeMonsterFormAsync(session, PlayerLooks[random.Next(0, PlayerLooks.Count)]);
                var arrival = Arrival(side);
                await mapChangeService.ChangeMapInstanceAsync(session, room.MapInstanceId, arrival.X, arrival.Y);
            }, (session, _) => session.SendPacketAsync(Waiting(BsInfoMode.Close, 0)), TurnedAwayAsync);

            return true;
        }

        private async Task TurnedAwayAsync(ClientSession session, PlayerComponentBundle? turnedAway)
        {
            await session.SendPacketAsync(Waiting(BsInfoMode.Close, 0));
            await engagements.TellWhyNotAsync(session, Undertaking.PlayMiniGame);
            if (turnedAway is { } player && player.BushiKing != null)
            {
                player.BushiKing = null;
                await transformationService.RemoveMonsterFormAsync(session);
            }
        }

        private static Spot Arrival(BushiKingSide side) => side == BushiKingSide.Red ? RedArrival : BlueArrival;

        private IClock Clock => clock;

        private IBuffService Buffs => buffService;

        private IGameEventDispatcher GameEvents => gameEvents;

        private ISessionRegistry Sessions => sessionRegistry;

        private IHeuristic Distance => distanceCalculator;

        private ICardCatalog Cards => cardCatalog;

        private INpcMonsterCatalog Monsters => npcMonsters;

        private IItemThrowService Items => itemThrowService;

        private IRandomProvider Random => random;

        private async Task ReturnAsync(ClientSession session)
        {
            var player = session.Character;
            player.BushiKing = null;
            player.NoMove = false;
            player.NoAttack = false;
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
            await session.SendPacketAsync(new ToriaClosePacket());
            await session.SendPacketAsync(new TorisClosePacket());
        }

        // The button opens again on its own; a player who has left the raid by then is not sent it.
        private async Task OpenStrikeLaterAsync(PlayerComponentBundle player)
        {
            try
            {
                await Task.Delay(StrikeCooldown, time);
                if (player.BushiKing != null)
                {
                    await player.SendPacketAsync(new ToriaOpenPacket());
                }
            }
            catch (Exception exception)
            {
                Failed(exception);
            }
        }

        private Task PayAsync(PlayerComponentBundle player, short vNum, short amount, Game18NConstString line) =>
            itemDelivery.GiveAsync(player, itemGenerationService.Create(vNum, amount),
                player.GenerateSayi(SayColorType.Yellow, line, ItemAndAmount, vNum, amount));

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
            Title = BscPacketType.BushiKingDefence,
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

        private sealed class Soldier(MonsterComponentBundle monster, BushiKingSide side)
        {
            public MonsterComponentBundle Monster => monster;

            public BushiKingSide Side => side;
        }

        // One raid: its start, its kings, the soldiers on their way and the strikes against them. Every hook runs
        // on the run's own queue, one at a time.
        private sealed class RunHost(BushiKingDefenceService service) : IInstanceRunHost
        {
            private readonly List<Soldier> _soldiers = [];
            private MapInstance? _field;
            private MonsterComponentBundle? _redKing;
            private MonsterComponentBundle? _blueKing;
            private Instant? _opensAt;
            private Instant _nextWave;
            private Instant? _endedAt;
            private bool _open;
            private bool _timesUpSaid;
            private int _warned;

            public string Name => Script;

            public bool StartsOnFirstEntry => false;

            public TimeSpan ReturnDelay => BushiKingDefenceService.ReturnDelay;

            // The script's countdown is the wait before the kings appear.
            public Task CountdownAsync(ScriptedInstanceRun run, MapInstance room, TimeSpan length)
            {
                _field = room;
                _opensAt = service.Clock.GetCurrentInstant().Plus(Duration.FromTimeSpan(length));
                return Task.CompletedTask;
            }

            public async Task TickAsync(ScriptedInstanceRun run)
            {
                if (_field is not { } field || _opensAt is not { } opensAt)
                {
                    return;
                }

                var now = service.Clock.GetCurrentInstant();
                if (_open)
                {
                    await MarchAsync(run, field);
                    if (_endedAt != null)
                    {
                        return;
                    }

                    while (now >= _nextWave)
                    {
                        _nextWave = _nextWave.Plus(Duration.FromTimeSpan(WaveEvery));
                        await SendWaveAsync(field, BushiKingSide.Red);
                        await SendWaveAsync(field, BushiKingSide.Blue);
                    }

                    await ShowKingsAsync(run);
                    return;
                }

                var left = (opensAt - now).TotalSeconds;
                if (left <= 0)
                {
                    await OpenAsync(run, field, now);
                    return;
                }

                // A tick that comes late says only the warning it has reached.
                var due = Array.FindLastIndex(StartWarnings, seconds => left <= seconds);
                if (due < _warned)
                {
                    return;
                }

                _warned = due + 1;
                var warning = Announcement(Game18NConstString.TheBushiKingDefenceRaidStartsSoon);
                warning.ArgumentType = DelayThenMessage;
                warning.Game18NArguments.Add((int)Game18NConstString.InSeconds);
                warning.Game18NArguments.Add(StartWarnings[due]);
                await run.BroadcastAsync(warning);
            }

            public async Task HudTickAsync(ScriptedInstanceRun run)
            {
                await run.Players().ForEachPlayerAsync((_, player) => FallOrStandUpAsync(run, player));

                if (_timesUpSaid || _endedAt is not { } endedAt
                    || service.Clock.GetCurrentInstant() < endedAt.Plus(Duration.FromTimeSpan(TimesUpDelay)))
                {
                    return;
                }

                _timesUpSaid = true;
                await run.BroadcastAsync(Announcement(Game18NConstString.Timesup));
            }

            // The script ends a raid in which neither king fell: the king with more HP left has won it.
            public async Task EndedAsync(ScriptedInstanceRun run, EndStateType state)
            {
                if (_endedAt != null || _field is not { } field)
                {
                    return;
                }

                var red = _redKing?.Hp ?? 0;
                var blue = _blueKing?.Hp ?? 0;
                await AnnounceAsync(run, red == blue ? null : red > blue ? BushiKingSide.Red : BushiKingSide.Blue);
                await ClearFieldAsync(run, field, null);
            }

            public Task ReturnAsync(ClientSession session) => service.ReturnAsync(session);

            public async Task StrikeAsync(ScriptedInstanceRun run, PlayerComponentBundle player, long targetId)
            {
                var now = service.Clock.GetCurrentInstant();
                if (!_open || _endedAt != null || !player.IsAlive || player.BushiKing is not { FallsAt: null } defender
                    || defender.StrikesAgainAt is { } again && now < again
                    || _soldiers.Find(s => s.Monster.VisualId == targetId) is not { } target
                    || !target.Monster.IsAlive || target.Side == defender.Side)
                {
                    return;
                }

                if (TooFar(player, target.Monster, StrikeRange))
                {
                    await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Center, Game18NConstString.ToFarAway,
                        NumberArgument, StrikeRange));
                    return;
                }

                var soldier = target.Monster;
                var before = soldier.Hp;
                var left = Math.Max(0, before - StrikeDamage(soldier.VNum));
                // The strike that kills is shown leaving 1%, and a soldier left with that little falls to it.
                var falls = (long)left * 100 <= soldier.MaxHp;
                if (!falls)
                {
                    soldier.Hp = left;
                }

                defender = defender with
                {
                    ActionPoints = defender.ActionPoints + (falls ? PointsForASoldier : 0),
                    StrikesAgainAt = now.Plus(Duration.FromTimeSpan(StrikeCooldown)),
                };
                player.BushiKing = defender;
                await run.BroadcastAsync(new SuPacket
                {
                    VisualType = VisualType.Player,
                    VisualId = player.CharacterId,
                    TargetVisualType = VisualType.Monster,
                    TargetId = soldier.VisualId,
                    SkillVnum = null,
                    SkillCooldown = 0,
                    AttackAnimation = null,
                    SkillEffect = StrikeEffect,
                    PositionX = -1,
                    PositionY = -1,
                    TargetIsAlive = true,
                    HpPercentage = BarPercentages.StruckHp(left, soldier.MaxHp, true),
                    Damage = (uint)(before - left),
                    HitMode = SuPacketHitMode.SuccessAttack,
                    SkillTypeMinusOne = 0,
                });
                if (falls)
                {
                    await player.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.ActionPoints,
                        NumberArgument, defender.ActionPoints));
                }

                await run.BroadcastAsync(Swing(player));
                await player.SendPacketAsync(new ToriaClosePacket());
                _ = service.OpenStrikeLaterAsync(player);
                if (!falls)
                {
                    return;
                }

                _soldiers.Remove(target);
                if (_field is { } field && service.Random.Next(0, DropOdds) == 0)
                {
                    await service.Items.PlaceAsync(field,
                        new Spot((short)service.Random.Next(DropFrom, DropTo + 1),
                            defender.Side == BushiKingSide.Red ? RedDropRow : BlueDropRow),
                        (short)service.Random.Next(FirstDrop, LastDrop + 1));
                }

                await soldier.DieByOwnHandAsync(service.Buffs, service.GameEvents);
            }

            public async Task UseSkillAsync(ScriptedInstanceRun run, PlayerComponentBundle player, long targetId)
            {
                var now = service.Clock.GetCurrentInstant();
                if (!_open || _endedAt != null || !player.IsAlive || player.BushiKing is not { FallsAt: null } defender
                    || defender.SkillAgainAt is { } again && now < again
                    || service.Sessions.GetSessionByCharacterId(targetId) is not { HasPlayerEntity: true } session
                    || session.Character is not { IsAlive: true, BushiKing: { FallsAt: null } enemy } target
                    || enemy.Side == defender.Side
                    || target.MapInstance?.MapInstanceId != player.MapInstance?.MapInstanceId
                    || TooFar(player, target, SkillRange))
                {
                    return;
                }

                player.BushiKing = defender with { SkillAgainAt = now.Plus(Duration.FromTimeSpan(SkillCooldown)) };
                var left = target.Hp - target.MaxHp * SkillDamagePercent / 100;
                var beaten = left <= 0;
                // A beaten player is shown with full HP again until the fall.
                target.Hp = beaten ? target.MaxHp : left;
                if (beaten)
                {
                    target.BushiKing = enemy with { FallsAt = now.Plus(Duration.FromTimeSpan(HeldTime)) };
                    target.NoMove = true;
                    target.NoAttack = true;
                    await target.SendPacketAsync(target.GenerateCond());
                }

                await target.SendPacketAsync(target.GenerateStat());
                await run.BroadcastAsync(new SuPacket
                {
                    VisualType = VisualType.Player,
                    VisualId = player.CharacterId,
                    TargetVisualType = VisualType.Player,
                    TargetId = target.CharacterId,
                    SkillVnum = null,
                    SkillCooldown = 0,
                    AttackAnimation = null,
                    SkillEffect = SkillEffect,
                    PositionX = -1,
                    PositionY = -1,
                    TargetIsAlive = true,
                    HpPercentage = BarPercentages.StruckHp(Math.Max(0, left), target.MaxHp, true),
                    Damage = 0,
                    HitMode = SuPacketHitMode.SuccessAttack,
                    SkillTypeMinusOne = 0,
                });
                if (!beaten && service.Cards.GetCard(SkillCard) is { } card)
                {
                    await service.Buffs.ApplyAsync(target, card, service.Cards.GetCardBCards(card.CardId), player);
                }

                await run.BroadcastAsync(Swing(player));
            }

            private async Task FallOrStandUpAsync(ScriptedInstanceRun run, PlayerComponentBundle player)
            {
                var now = service.Clock.GetCurrentInstant();
                if (player.BushiKing is { FallsAt: { } fallsAt } held)
                {
                    if (now < fallsAt)
                    {
                        await run.BroadcastAsync(player.GenerateEff(IceBreakerService.IceBreakerService.FrozenEffect));
                        return;
                    }

                    await FallAsync(run, player, held with { FallsAt = null, RevivesAt = now.Plus(Duration.FromTimeSpan(DownTime)) });
                }
                else if (player.BushiKing is { RevivesAt: { } revivesAt } down && now >= revivesAt)
                {
                    await StandUpAsync(player, down with
                    {
                        RevivesAt = null,
                        ActionPoints = Math.Max(0, down.ActionPoints - PointsLostByFalling),
                    });
                }
            }

            private async Task FallAsync(ScriptedInstanceRun run, PlayerComponentBundle player, BushiKingDefender down)
            {
                await player.OnMapAsync(() =>
                {
                    player.BushiKing = down;
                    player.NoMove = false;
                    player.NoAttack = false;
                    player.Update(static (ref HealthComponent health) =>
                    {
                        health.Hp = 0;
                        health.IsAlive = false;
                    });
                    return Task.CompletedTask;
                });
                await run.BroadcastAsync(new DiePacket
                {
                    VisualType = player.VisualType,
                    VisualId = player.VisualId,
                    TargetVisualType = player.VisualType,
                    TargetId = player.VisualId,
                });
                await service.Buffs.ClearAsync(player);
                await player.SendPacketAsync(player.GenerateStat());
                await player.SendPacketAsync(I18NPackets.Infoi(Game18NConstString.ReviveInTenSeconds));
                await player.SendPacketAsync(I18NPackets.Msgi(MessageType.Center, Game18NConstString.YouHaveBeenDefeated));
            }

            private async Task StandUpAsync(PlayerComponentBundle player, BushiKingDefender defender)
            {
                player.BushiKing = defender;
                await player.ReviveAsync(fully: true);
                await player.SendPacketAsync(player.GenerateCond());
                await player.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.ActionPoints,
                    NumberArgument, defender.ActionPoints));
                var arrival = Arrival(defender.Side);
                await player.TeleportAsync(arrival.X, arrival.Y);
                await service.GiveArrivalCardAsync(player);
            }

            public Task ReinforceAsync(BushiKingSide side, short vNum) =>
                _open && _endedAt == null && _field is { } field ? SummonSoldierAsync(field, side, vNum) : Task.CompletedTask;

            private async Task OpenAsync(ScriptedInstanceRun run, MapInstance field, Instant now)
            {
                _open = true;
                _nextWave = now.Plus(Duration.FromTimeSpan(FirstWave));
                await run.BroadcastAsync(new EventPacket
                {
                    Type = EventPacketType.TSTimer,
                    Parameter = StartClock,
                    SecondParameter = StartClock,
                });
                await run.BroadcastAsync(new ToriaOpenPacket());
                await run.BroadcastAsync(new TorisOpenPacket());
                _blueKing = await SummonAsync(field, King, BlueKingAt, BlueKingFacing, BushiKingSide.Blue);
                _redKing = await SummonAsync(field, King, RedKingAt, RedKingFacing, BushiKingSide.Red);
            }

            // Every three seconds each side sends one of its common soldiers, two of them, or one of the two
            // rarer kinds: of the eighty sendings of the trace about forty, twenty-six, eight and six.
            private async Task SendWaveAsync(MapInstance field, BushiKingSide side)
            {
                var common = side == BushiKingSide.Red ? RedSoldier : BlueSoldier;
                var roll = service.Random.Next(0, 100);
                if (roll >= 82)
                {
                    await SummonSoldierAsync(field, side, roll >= 92 ? Heavy : Runner);
                    return;
                }

                await SummonSoldierAsync(field, side, common);
                if (roll >= 50)
                {
                    await SummonSoldierAsync(field, side, common);
                }
            }

            private async Task SummonSoldierAsync(MapInstance field, BushiKingSide side, short vNum)
            {
                if (await SummonAsync(field, vNum, side == BushiKingSide.Red ? RedGate : BlueGate, SoldierFacing, side) is not { } soldier)
                {
                    return;
                }

                soldier.Speed = MarchSpeed(soldier.NpcMonster.Speed);
                _soldiers.Add(new Soldier(soldier, side));
            }

            private async Task<MonsterComponentBundle?> SummonAsync(MapInstance field, short vNum, Spot at, byte facing, BushiKingSide side)
            {
                if (service.Monsters.GetNpcMonster(vNum) is not { } data)
                {
                    return null;
                }

                // Neither hostile nor wandering: nothing here fights a player, and the raid walks its soldiers itself.
                var monster = field.SummonMonster(data, at.X, at.Y, false, facing);
                monster.IsMoving = false;
                await field.SendPacketAsync(new SidedMonsterInPacket
                {
                    VNum = vNum,
                    VisualId = monster.VisualId,
                    PositionX = at.X,
                    PositionY = at.Y,
                    Direction = facing,
                    Side = (byte)side,
                    SpawnEffect = SpawnEffectType.Summon,
                });
                return monster;
            }

            // Each soldier walks straight along its row to the cell before the other side's king, and takes its
            // one blow at the king on the tick after it gets there.
            private async Task MarchAsync(ScriptedInstanceRun run, MapInstance field)
            {
                foreach (var marching in _soldiers.ToList())
                {
                    var soldier = marching.Monster;
                    if (!soldier.IsAlive)
                    {
                        _soldiers.Remove(marching);
                        continue;
                    }

                    if ((marching.Side == BushiKingSide.Red ? _blueKing : _redKing) is not { } king)
                    {
                        continue;
                    }

                    var goalX = (short)(king.PositionX + (marching.Side == BushiKingSide.Red ? -1 : 1));
                    if (soldier.PositionX == goalX && soldier.PositionY == king.PositionY)
                    {
                        _soldiers.Remove(marching);
                        await HitKingAsync(run, field, soldier, king, marching.Side);
                        if (_endedAt != null)
                        {
                            return;
                        }

                        continue;
                    }

                    var stride = Stride(soldier.Speed);
                    soldier.PositionX = (short)(soldier.PositionX + Math.Clamp(goalX - soldier.PositionX, -stride, stride));
                    if (soldier.PositionX == goalX)
                    {
                        soldier.PositionY = king.PositionY;
                    }

                    await field.SendPacketAsync(soldier.GenerateMove());
                }
            }

            private async Task HitKingAsync(ScriptedInstanceRun run, MapInstance field, MonsterComponentBundle soldier,
                MonsterComponentBundle king, BushiKingSide side)
            {
                var damage = king.MaxHp / KingDamageDivisor(soldier.VNum);
                var left = Math.Max(0, king.Hp - damage);
                king.Hp = left;
                await field.SendPacketAsync(new CtPacket
                {
                    VisualType = VisualType.Monster,
                    VisualId = soldier.VisualId,
                    TargetVisualType = VisualType.Monster,
                    TargetId = king.VisualId,
                    CastAnimationId = -1,
                    CastEffect = -1,
                    SkillId = 0,
                });
                if (left == 0)
                {
                    await AnnounceAsync(run, side);
                }

                await field.SendPacketAsync(new SuPacket
                {
                    VisualType = VisualType.Monster,
                    VisualId = soldier.VisualId,
                    TargetVisualType = VisualType.Monster,
                    TargetId = king.VisualId,
                    SkillVnum = 0,
                    SkillCooldown = SoldierCooldown,
                    AttackAnimation = SoldierAnimation,
                    SkillEffect = 0,
                    PositionX = 0,
                    PositionY = 0,
                    TargetIsAlive = left > 0,
                    HpPercentage = BarPercentages.StruckHp(left, king.MaxHp, left > 0),
                    Damage = (uint)damage,
                    HitMode = SuPacketHitMode.SuccessAttack,
                    SkillTypeMinusOne = 0,
                    TargetCurrentHp = left,
                    TargetMaxHp = king.MaxHp,
                });
                if (left == 0)
                {
                    await ClearFieldAsync(run, field, soldier);
                    run.Succeed();
                }

                await soldier.DieByOwnHandAsync(service.Buffs, service.GameEvents);
            }

            // The winner is told to the whole field. Each player who felled a soldier is paid, more on the side
            // that won, and each who felled none is told they did too little.
            private async Task AnnounceAsync(ScriptedInstanceRun run, BushiKingSide? winner)
            {
                _endedAt = service.Clock.GetCurrentInstant();
                await run.BroadcastAsync(I18NPackets.Msgi(MessageType.Default, winner switch
                {
                    BushiKingSide.Red => Game18NConstString.RedTeamWon,
                    BushiKingSide.Blue => Game18NConstString.BlueTeamWon,
                    _ => Game18NConstString.Draw,
                }));
                await run.Players().PayBeforeTheyLeaveAsync(players => players.ForEachPlayerAsync(async (session, player) =>
                {
                    if (player.BushiKing is not { } defender)
                    {
                        return;
                    }

                    if (defender.ActionPoints == 0)
                    {
                        await session.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotEnoughActionPoints));
                        return;
                    }

                    var won = defender.Side == winner;
                    if (won)
                    {
                        await service.PayAsync(player, WinnersPrize, WinnersPrizeAmount, Game18NConstString.ReceivedThisItem);
                    }

                    await service.PayAsync(player, Coin, won ? WinnersCoins : LosersCoins,
                        Game18NConstString.YouWillReceiveTheFollowingObjectX);
                }));
            }

            // Everything on the field goes at once, but for the soldier whose blow ended the raid: it falls.
            private async Task ClearFieldAsync(ScriptedInstanceRun run, MapInstance field, MonsterComponentBundle? spared)
            {
                foreach (var monster in field.EnumerateMonsters().Where(m => m.IsAlive && m.VisualId != spared?.VisualId).ToList())
                {
                    monster.IsAlive = false;
                    await field.SendPacketAsync(new OutPacket { VisualType = VisualType.Monster, VisualId = monster.VisualId });
                }

                _soldiers.Clear();
                await ShowKingsAsync(run);
            }

            private async Task ShowKingsAsync(ScriptedInstanceRun run)
            {
                if (_redKing is { } red)
                {
                    await run.BroadcastAsync(new TrbossPacket { VisualId = red.VisualId, Hp = red.Hp, MaxHp = red.MaxHp });
                }

                if (_blueKing is { } blue)
                {
                    await run.BroadcastAsync(new TbbossPacket { VisualId = blue.VisualId, Hp = blue.Hp, MaxHp = blue.MaxHp });
                }
            }

            private bool TooFar(PlayerComponentBundle player, IAliveEntity target, int range) =>
                (int)service.Distance.GetDistance((player.PositionX, player.PositionY),
                    (target.PositionX, target.PositionY)) > range;

            private static GuriPacket Swing(PlayerComponentBundle player) => new()
            {
                Type = GuriPacketType.CharacterAnimation,
                Argument = (uint)VisualType.Player,
                EntityId = player.CharacterId,
                Value = StrikeAnimation,
                SecondValue = 0,
            };
        }
    }
}
