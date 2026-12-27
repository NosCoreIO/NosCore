//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NosCore.Algorithm.InstantCombatRewardService;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EngagementService;
using NosCore.GameObject.Services.EventService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.LobbyService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.SpecialistCardService;
using NosCore.Instances.Abstractions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.UI;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;
using NosCore.GameObject.Services.PenaltyService;

namespace NosCore.GameObject.Services.InstantCombatService
{
    public class InstantCombatService(
        List<InstantCombatMonsterDto> monsters,
        List<InstantCombatDropDto> drops,
        List<InstantCombatPrizeRequirementDto> prizeRequirements,
        IMapChangeService mapChangeService,
        IScriptedInstanceService scriptedInstanceService,
        ISessionRegistry sessionRegistry,
        IItemGenerationService itemGenerationService,
        IInstantCombatRewardService rewardService,
        IFamilyContributionService familyContributionService,
        IOptions<WorldConfiguration> worldConfiguration,
        ILogger<InstantCombatService> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, TimeProvider time,
        ISignUpService signUps, IEngagementService engagements,
        IPenaltyService penaltyService, IItemDeliveryService itemDelivery, IRandomProvider random) : IInstantCombatService, ISingletonService
    {
        public const int PlayersPerRoom = 50;
        public const string Script = "instant-combat";

        private const int ChanceScale = 100_000;

        // The client formats the delay line with the first two arguments and puts it before the message.
        private const byte DelayThenMessage = 10;

        // The client shows the message followed by the text of the const string in the first argument.
        private const byte MessageThenReason = 11;

        // The sign-up closes 29 s after the start.
        public static readonly TimeSpan SignUpTime = TimeSpan.FromSeconds(29);

        // Who has not answered yet is shown the start again this often until the sign-up closes.
        private static readonly TimeSpan SignUpReminder = TimeSpan.FromSeconds(7);


        // A whole room lands on a ten by ten square around the script's start cell.
        public const short ArrivalSpread = 5;

        private IInstanceScript? _script;
        private List<byte> _brackets = [];

        private ActivityLobby<long, InstantCombatRoom>? _lobby;

        private ActivityLobby<long, InstantCombatRoom> Lobby => LazyInitializer.EnsureInitialized(ref _lobby,
            () => new ActivityLobby<long, InstantCombatRoom>(new Activity(this), time, signUps));

        public bool IsRunning => Lobby.IsRunning;

        public static TimeSpan CountdownLength => EventCountdown.Length;

        public bool TryStart(bool withCountdown) => Lobby.TryStart(withCountdown);

        public async Task SignUpAsync(ClientSession session)
        {
            if (!session.HasPlayerEntity || !await engagements.MaySignUpAsync(session, Undertaking.SignUpForBattle))
            {
                return;
            }

            Lobby.TrySignUp(session.Character.CharacterId, session.Character.CharacterId);
            // They hear of it again when the battle starts.
            RequestInProgress.Settle();
        }

        public bool IsSignedUp(ClientSession session) => session.HasPlayerEntity && Lobby.IsSignedUp(session.Character.CharacterId);

        public static IEnumerable<InstantCombatRoom> GroupIntoRooms(IEnumerable<ClientSession> players,
            IReadOnlyCollection<byte> brackets)
        {
            return players
                .Select(s => (Session: s, Level: s.TryGetCharacter(out var player) ? player.Level : (byte?)null))
                .Where(p => p.Level != null)
                .GroupBy(p => brackets.Where(b => b <= p.Level).DefaultIfEmpty(brackets.Min()).Max())
                .OrderBy(g => g.Key)
                .SelectMany(g => g.OrderBy(p => p.Level)
                    .Select(p => p.Session)
                    .Chunk(PlayersPerRoom)
                    .Select(chunk => new InstantCombatRoom(g.Key, chunk)));
        }

        private sealed class Activity(InstantCombatService service) : ILobbyActivity<long, InstantCombatRoom>
        {
            public TimeSpan SignUpTime => InstantCombatService.SignUpTime;

            public Engagement SignedUpAs => Engagement.SignedUpForBattle;

            public Task<bool> PrepareAsync() => service.PrepareAsync();

            public Task AnnounceAsync(Game18NConstString delay, int amount) => service.AnnounceAsync(delay, amount);

            public Task<bool> OpenAsync(DateTimeOffset closesAt) => service.InviteAsync();

            public Task WhileOpenAsync(ActivityLobby<long, InstantCombatRoom> lobby, DateTimeOffset closesAt) =>
                service.RemindAsync(lobby, closesAt);

            public Task<IReadOnlyList<InstantCombatRoom>> MatchAsync(IReadOnlyCollection<long> entrants) =>
                service.MatchAsync(entrants);

            public Task<bool> LaunchAsync(InstantCombatRoom room) => service.LaunchAsync(room);

            public void Failed(Exception exception) => service.Failed(exception);
        }

        private void Failed(Exception exception) => logger.LogError(exception, logLanguage[LogLanguageKey.INSTANT_COMBAT_FAILED]);

        private async Task<bool> PrepareAsync()
        {
            _brackets = monsters.Select(m => m.LevelMinimum).Distinct().ToList();
            _script ??= await scriptedInstanceService.LoadScriptAsync(Script);
            return _script != null && _brackets.Count > 0;
        }

        private async Task AnnounceAsync(Game18NConstString delay, int amount)
        {
            foreach (var type in new[] { MessageType.Notification, MessageType.Default })
            {
                await sessionRegistry.BroadcastPacketAsync(I18NPackets.Msgi(type, Game18NConstString.InstantCombatWillBegin,
                    DelayThenMessage, (int)delay, amount));
            }
        }

        private async Task<bool> InviteAsync()
        {
            await sessionRegistry.BroadcastPacketAsync(Started);
            // Only players on a world map are asked, and reminded; one inside a time-space just sees the start.
            await sessionRegistry.GetSessions(EventCountdown.OnABaseMap).ForEachPlayerAsync((session, _) =>
                session.SendPacketAsync(new QnamliPacket
                {
                    Type = QnamlType.InstantCombat,
                    YesPacket = new NosCore.Packets.ClientPackets.UI.GuriPacket { Type = GuriPacketType.EventInWaiting },
                    Question = Game18NConstString.JoinInstantCombatQuestion,
                }));

            return true;
        }

        // Reminders at 7, 14 and 21 s: none comes less than 7 s before the sign-up closes.
        private async Task RemindAsync(ActivityLobby<long, InstantCombatRoom> lobby, DateTimeOffset closesAt)
        {
            for (var reminder = closesAt - SignUpTime + SignUpReminder; reminder + SignUpReminder <= closesAt; reminder += SignUpReminder)
            {
                await lobby.DelayUntilAsync(reminder);
                await sessionRegistry.GetSessions(EventCountdown.OnABaseMap).WherePlayer(p => !lobby.IsSignedUp(p.CharacterId))
                    .ForEachPlayerAsync((session, _) =>
                    session.SendPacketAsync(Started));
            }
        }

        private async Task<IReadOnlyList<InstantCombatRoom>> MatchAsync(IReadOnlyCollection<long> entrants)
        {
            var players = sessionRegistry.GetSessions(s => s.HasPlayerEntity).ToList();
            var signedUp = players.WherePlayer(p => entrants.Contains(p.CharacterId)).ToList();
            await players.Except(signedUp).ForEachPlayerAsync((session, _) =>
                session.SendPacketAsync(new EsfPacket { Event = EsfEventType.AsgobasInstantCombat }));

            var joining = await engagements.WhoMayPlayAsync(signedUp.Where(s => s.IsInGame), Undertaking.PlayBattle);
            return GroupIntoRooms(joining, _brackets).ToList();
        }

        private async Task<bool> LaunchAsync(InstantCombatRoom room)
        {
            if (_script is not { } script
                || await scriptedInstanceService.InstantiateAsync(script, MapInstanceType.InstantCombatInstance,
                    new RoomHost(this, room.LevelMinimum)) is not { } run)
            {
                return false;
            }

            var arenaKey = script.Definition.Rooms[0].Key;
            var arena = run.Rooms[arenaKey];
            var start = new Spot(script.Definition.StartX, script.Definition.StartY);
            await run.TakeInAndStartAsync(session => engagements.Allows(session, Undertaking.PlayBattle), room.Players, async (session, _) =>
            {
                var cell = run.RandomCell(arenaKey, start, ArrivalSpread);
                await mapChangeService.ChangeMapInstanceAsync(session, arena, cell.X, cell.Y);
            }, turnedAway: (session, _) => engagements.TellWhyNotAsync(session, Undertaking.PlayBattle));

            return true;
        }

        private IEnumerable<WaveMonster> WaveMonsters(byte levelMinimum, byte wave) => monsters
            .Where(m => m.LevelMinimum == levelMinimum && m.Wave == wave)
            .Select(m => new WaveMonster(m.NpcMonsterVNum, m.Amount, m.IsMoving));

        // A player earns a wave's prize by the damage dealt to the room's monsters during that wave. A bracket with no
        // measured requirement asks only for one blow that hurt.
        public async Task GiveWavePrizeAsync(MapInstance room, byte levelMinimum, byte wave,
            IReadOnlyDictionary<long, long> damageDealt)
        {
            var prize = drops.Where(d => d.LevelMinimum == levelMinimum && d.Wave == wave).ToList();
            var requirement = prizeRequirements.FirstOrDefault(p => p.LevelMinimum == levelMinimum && p.Wave == wave);
            var required = requirement?.RequiredDamage ?? 1;
            var gold = requirement?.Gold ?? 0;
            await sessionRegistry.GetClientSessionsByMapInstance(room.MapInstanceId).PayBeforeTheyLeaveAsync(players => players.ForEveryPlayerAtOnceAsync(async (session, character) =>
            {
                if (damageDealt.GetValueOrDefault(character.CharacterId) < required)
                {
                    await session.SendPacketAsync(character.GenerateSayi(SayColorType.Red, Game18NConstString.NotEnoughActionPoints));
                    return;
                }

                await session.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, Game18NConstString.LevelRewardInInventory, 4, wave + 1));
                if (gold > 0)
                {
                    var earned = await character.EarnGoldAsync(gold, worldConfiguration.Value.MaxGoldAmount);
                    if (earned > 0)
                    {
                        await session.SendPacketAsync(character.GenerateSayi(SayColorType.Green, Game18NConstString.VictoryReceivedGold, 4, earned));
                    }
                }

                foreach (var line in prize.Where(l => l.Chance is not { } chance || random.Next(0, ChanceScale) < chance))
                {
                    await itemDelivery.GiveAsync(character, itemGenerationService.Create(line.ItemVNum, line.Amount));
                }
            }));
        }

        private Task SendEveryoneBackAsync(ScriptedInstanceRun run) => run.ReturnEveryoneAsync(async session =>
        {
            await ReturnAsync(session);
            await session.SendPacketAsync(run.FailReason is { } reason
                ? I18NPackets.Msgi(MessageType.Default, reason)
                : I18NPackets.Msgi(MessageType.Default, Game18NConstString.InstantCombatOver, MessageThenReason,
                    (int)Game18NConstString.TimeLimitExceeded));
        });

        private Task RewardSurvivorsAsync(ScriptedInstanceRun run) => run.Players()
            .WherePlayer(player => player.IsAlive)
            .PayBeforeTheyLeaveAsync(survivors => survivors.ForEveryPlayerAtOnceAsync((_, player) => RewardAsync(player)));

        public async Task ReturnAsync(ClientSession session)
        {
            await session.SendPacketAsync(new EventPacket { Type = EventPacketType.ClearTimeSpaceUI });
            await mapChangeService.BringHomeAsync(session);
        }

        private sealed class RoomHost(InstantCombatService service, byte levelMinimum) : IInstanceRunHost
        {
            public RoomMarker RoomMarker => RoomMarker.Cleared;

            // The damage each player has dealt to the room's monsters since the last prize was handed out.
            private readonly ConcurrentDictionary<long, long> _damageDealt = new();

            public string Name => $"Instant Combat {levelMinimum}+";

            public IEnumerable<WaveMonster> WaveMonsters(byte wave) => service.WaveMonsters(levelMinimum, wave);

            public void PlayerHitMonster(long characterId, int damage) =>
                _damageDealt.AddOrUpdate(characterId, damage, (_, dealt) => dealt + damage);

            public Task DropWaveAsync(MapInstance room, byte wave)
            {
                var damageDealt = new Dictionary<long, long>();
                foreach (var characterId in _damageDealt.Keys)
                {
                    if (_damageDealt.TryRemove(characterId, out var dealt))
                    {
                        damageDealt[characterId] = dealt;
                    }
                }

                return service.GiveWavePrizeAsync(room, levelMinimum, wave, damageDealt);
            }

            public Task EndedAsync(ScriptedInstanceRun run, EndStateType state) => state switch
            {
                EndStateType.Success => service.RewardSurvivorsAsync(run),
                EndStateType.Fail => service.SendEveryoneBackAsync(run),
                _ => Task.CompletedTask,
            };

            public Task ReturnAsync(ClientSession session) => service.ReturnAsync(session);
        }

        public async Task RewardAsync(PlayerComponentBundle character)
        {
            var gold = 0L;
            await character.OnPlayersMapAsync(async () =>
                gold = await character.EarnGoldAsync(rewardService.GetGold(character.Level), worldConfiguration.Value.MaxGoldAmount));
            var reputation = rewardService.GetReputation(character.Level);
            await character.GainReputationAsync(penaltyService, reputation);
            if (character.Family is { } family)
            {
                await familyContributionService.InstantCombatWonAsync(family.FamilyId, character.CharacterId);
            }

            var spPoints = 0;
            await character.OnPlayersMapAsync(() =>
            {
                spPoints = character.AddAdditionalSpPoints(rewardService.GetSpAdditionPoints(character.Level), worldConfiguration);
                return character.SendPacketAsync(character.GenerateSpPoint(worldConfiguration));
            });
            foreach (var (message, amount) in new[]
                     {
                         (Game18NConstString.VictoryReceivedGold, gold),
                         (Game18NConstString.VictoryReceivedFame, reputation),
                         (Game18NConstString.VictoryReceivedAdditionalSP, (long)spPoints),
                     })
            {
                if (amount > 0)
                {
                    await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow, message, 4, amount));
                }
            }
        }

        private static MsgiPacket Started => new() { Type = MessageType.Notification, Message = Game18NConstString.InstantCombatStarted };
    }
}
