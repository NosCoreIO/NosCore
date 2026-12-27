//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Algorithm.GlacernonWarService;
using NosCore.Core.Configuration;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FactionWarService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MapSpotService;
using NosCore.GameObject.Services.RaidService;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NosCore.GameObject.Services.PenaltyService;

namespace NosCore.GameObject.Services.Act4RaidService
{
    // While a side's raid is open, each family of that side gets its own run of it through the gate
    // on the Glacernon raid map. A family that has beaten the boss waits for the next opening.
    public class Act4RaidService(
        IFactionWarService factionWarService,
        IScriptedInstanceService scriptedInstanceService,
        IMapChangeService mapChangeService,
        IItemGenerationService itemProvider,
        IClock clock,
        IRandomProvider random,
        IMapSpotCatalog mapSpots,
        Wolverine.IMessageBus messageBus,
        IPenaltyService penaltyService, IItemDeliveryService itemDelivery, IGlacernonWarService war,
        IDao<Act4RaidWinDto, Guid> winDao, ISaveService saveService, IOptions<WorldConfiguration> worldConfiguration) : IAct4RaidService, ISingletonService
    {
        public const int Reputation = 10000;
        private const int GateReach = 2;
        private static readonly Duration AnswerTimeout = Duration.FromTimeSpan(PlayerRevivalService.AnswerTimeout);
        private static readonly Duration ReviveDelay = Duration.FromSeconds(20);
        private static readonly Duration UrgentFrom = Duration.FromMinutes(30);
        private static readonly Duration QuickWin = Duration.FromMinutes(10);

        private readonly ConcurrentDictionary<(long FamilyId, FactionType Faction), ScriptedInstanceRun> _runs = new();
        private readonly ConcurrentDictionary<Act4RaidType, IInstanceScript> _scripts = new();
        private readonly SemaphoreSlim _runLock = new(1, 1);
        private readonly ConcurrentQueue<(RaidHost Host, List<ClientSession> Winners)> _unstoredWins = new();

        public static string Script(Act4RaidType raid) => $"act4-{raid.ToString().ToLowerInvariant()}";

        public async Task<bool> UseGateAsync(ClientSession session, bool confirmed)
        {
            var character = session.Character;
            if (character.MapInstance is not { Kind.IsOpenWorld: true } map
                || mapSpots.Find(MapSpotType.Act4RaidGate) is not { } gate
                || map.Map.MapId != gate.MapId
                || Math.Abs(character.PositionX - gate.MapX) > GateReach
                || Math.Abs(character.PositionY - gate.MapY) > GateReach
                || factionWarService.OpenRaid(character.Faction) is not { } raid
                || factionWarService.RaidClosesAt(character.Faction) is not { } closesAt
                || factionWarService.RaidOpening(character.Faction) is not { } opening)
            {
                return false;
            }

            if (character.Family is not { } family)
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.FamilyMemberOnlyEnterDungeon));
                return true;
            }

            if (await LoadScriptAsync(raid) is not { } script)
            {
                return true;
            }

            if (character.Level < script.Definition.LevelMinimum)
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.TooLowLevelToEntry,
                    4, script.Definition.LevelMinimum));
                return true;
            }

            await character.StartSeasonIfDueAsync(clock.GetCurrentInstant());
            if (character.Act4Points < war.RaidEntryCost)
            {
                await RefuseEntryAsync(character);
                return true;
            }

            if (!confirmed)
            {
                await character.SendPacketAsync(new QnaiPacket
                {
                    YesPacket = new PreqPacket { Parameter = 1 },
                    Question = Game18NConstString.ReputationPointsRequiredToEnter,
                    ArgumentType = 4,
                    Game18NArguments = { war.RaidEntryCost },
                });
                return true;
            }

            var openedAt = closesAt - FactionWarService.FactionWarService.RaidTime;
            if (await MapExecutor.StepAwayAsync(() =>
                    GetOrCreateRunAsync(family.FamilyId, character.Faction, raid, script, opening, openedAt)) is not { } place)
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.PortalHasClosed));
                return true;
            }

            using var held = place.Held;
            if (!character.IsAlive)
            {
                return true;
            }

            if (character.Family?.FamilyId != family.FamilyId)
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.FamilyMemberOnlyEnterDungeon));
                return true;
            }

            if (!character.TrySpendContribution(war.RaidEntryCost))
            {
                await RefuseEntryAsync(character);
                return true;
            }

            await character.SendPacketAsync(character.GenerateScr());
            // The way out stands on the arrival cell and must not take the player before their first step.
            character.LastPortal = clock.GetCurrentInstant();
            await mapChangeService.ChangeMapInstanceAsync(session, place.Room, script.Definition.StartX, script.Definition.StartY);
            var left = closesAt - clock.GetCurrentInstant();
            await character.SendPacketAsync(new DgPacket
            {
                RaidType = raid,
                Urgency = (byte)(left > UrgentFrom ? 1 : 2),
                Seconds = (int)Math.Max(0, left.TotalSeconds),
            });
            return true;
        }

        private static Task RefuseEntryAsync(PlayerComponentBundle character) =>
            character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughContributionToEnterRaid));

        private async Task<IInstanceScript?> LoadScriptAsync(Act4RaidType raid)
        {
            if (_scripts.TryGetValue(raid, out var loaded))
            {
                return loaded;
            }

            if (await scriptedInstanceService.LoadScriptAsync(Script(raid)) is not { } script)
            {
                return null;
            }

            return _scripts.GetOrAdd(raid, script);
        }

        // A run whose last player has left is closed and the family's next arrival opens a new one,
        // unless the family has already beaten this opening's boss. The run is held open for the player coming in,
        // who pays before they are inside.
        private async Task<(Guid Room, IDisposable Held)?> GetOrCreateRunAsync(long familyId, FactionType faction, Act4RaidType raid,
            IInstanceScript script, Guid opening, Instant openedAt)
        {
            await _runLock.WaitAsync();
            try
            {
                if (_runs.TryGetValue((familyId, faction), out var existing) && existing.Host is RaidHost host
                    && host.Opening == opening)
                {
                    if (existing.EndState == EndStateType.Success)
                    {
                        return null;
                    }

                    var room = existing.Rooms.Values.First();
                    if (existing.EndState == null && scriptedInstanceService.GetRun(room) == existing
                        && existing.TryHoldOpen() is { } held)
                    {
                        return (room, held);
                    }
                }

                if (await winDao.FirstOrDefaultAsync(w => w.RaidOpeningId == opening && w.FamilyId == familyId) != null)
                {
                    return null;
                }

                var run = await scriptedInstanceService.InstantiateAsync(script, MapInstanceType.Act4Instance,
                    new RaidHost(this, clock, familyId, faction, raid, opening, openedAt, script.Definition));
                if (run?.TryHoldOpen() is not { } heldNew)
                {
                    return null;
                }

                _runs[(familyId, faction)] = run;
                return (run.Rooms.Values.First(), heldNew);
            }
            finally
            {
                _runLock.Release();
            }
        }

        private async Task WonAsync(RaidHost host, ScriptedInstanceRun run, ScriptedInstanceDefinition definition)
        {
            var winners = run.Players().ToList();
            try
            {
                await RewardAsync(host, run, definition);
            }
            finally
            {
                // Not stored, the family could win the same raid again.
                _unstoredWins.Enqueue((host, winners));
            }
        }

        // The win is stored in the same save as the first winner's reward, so a server that stops in between keeps
        // both or neither.
        public async Task StoreWinsAsync()
        {
            while (_unstoredWins.TryDequeue(out var win))
            {
                var stored = false;
                try
                {
                    await win.Winners.ForEachPlayerAsync(async (winner, _) =>
                    {
                        stored |= await saveService.SaveIfLiveAsync(winner, async () => stored || await StoreWinAsync(win.Host));
                    });

                    stored = stored || await StoreWinAsync(win.Host);
                }
                finally
                {
                    if (!stored)
                    {
                        _unstoredWins.Enqueue(win);
                    }
                }

                if (!stored)
                {
                    return;
                }

                await ForgetEarlierWinsAsync(win.Host);
            }
        }

        private async Task<bool> StoreWinAsync(RaidHost host) => !worldConfiguration.Value.Act4Channel || await winDao.TryInsertOrUpdateAsync(new Act4RaidWinDto
        {
            Id = host.WinId,
            ServerId = worldConfiguration.Value.ServerId,
            Faction = host.Faction,
            RaidOpeningId = host.Opening,
            FamilyId = host.FamilyId,
        }) != null;

        private async Task ForgetEarlierWinsAsync(RaidHost host)
        {
            if (!worldConfiguration.Value.Act4Channel)
            {
                return;
            }

            var serverId = worldConfiguration.Value.ServerId;
            await _runLock.WaitAsync();
            try
            {
                var earlier = await winDao.Where(w => w.ServerId == serverId && w.Faction == host.Faction && w.RaidOpeningId != host.Opening)
                    .Select(w => w.Id).ToListAsync();
                if (earlier.Count > 0)
                {
                    await winDao.TryDeleteAsync(earlier).OrThrowAsync();
                }
            }
            finally
            {
                _runLock.Release();
            }
        }

        private async Task RewardAsync(RaidHost host, ScriptedInstanceRun run, ScriptedInstanceDefinition definition)
        {
            await messageBus.PublishAsync(new GlacernonRaidWonEvent(host.FamilyId, host.Raid,
                clock.GetCurrentInstant() - host.StartedAt <= QuickWin, !host.LostSomeone));
            await run.Players().PayBeforeTheyLeaveAsync(winners => winners.ForEveryPlayerAtOnceAsync(async (_, character) =>
            {
                await character.GainReputationAsync(penaltyService, Reputation);
                foreach (var gift in definition.GiftItems)
                {
                    await itemDelivery.GiveAsync(character, itemProvider.Create(gift.VNum, gift.Amount, random.Roll(gift), 0, gift.Design));
                }
            }));
        }

        private Task AskToReviveAsync(PlayerComponentBundle player) => player.SendPacketAsync(new DlgiPacket
        {
            YesPacket = new RevivalPacket { Type = RevivalType.InPlace },
            NoPacket = new RevivalPacket { Type = RevivalType.AtSavePoint },
            Question = Game18NConstString.AmountOfReputationNeededToRevive,
            ArgumentType = 4,
            Game18NArguments = { war.RaidRevivalCost },
        });

        // Whoever does not pay for the revival is out of the raid.
        private async Task AnswerRevivalAsync(RaidHost host, ScriptedInstanceRun run, PlayerComponentBundle player, RevivalType answer)
        {
            if (!host.FellAt.TryRemove(player.CharacterId, out _))
            {
                return;
            }

            run.StoodUp(player.CharacterId);
            await player.StartSeasonIfDueAsync(clock.GetCurrentInstant());
            if (answer == RevivalType.InPlace && player.TrySpendContribution(war.RaidRevivalCost))
            {
                await player.SendPacketAsync(player.GenerateScr());
                await player.ReviveAsync(fully: true);
                return;
            }

            if (Fallen(run, player.CharacterId) is not { } session)
            {
                return;
            }

            await ReturnAsync(session);
            // The client drops the message when it changes map, so it follows the return.
            if (answer == RevivalType.InPlace)
            {
                await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughReputationToRevived));
            }
        }

        // An unanswered question counts as a no. Once the boss has fallen nobody pays any more.
        private async Task ReviveDueAsync(RaidHost host, ScriptedInstanceRun run)
        {
            var won = run.EndState == EndStateType.Success;
            var due = clock.GetCurrentInstant() - (won ? ReviveDelay : AnswerTimeout);
            foreach (var (characterId, _) in host.FellAt.Where(s => s.Value <= due).ToList())
            {
                if (Fallen(run, characterId) is not { } session)
                {
                    host.FellAt.TryRemove(characterId, out _);
                }
                else if (!won)
                {
                    await AnswerRevivalAsync(host, run, session.Character, RevivalType.AtSavePoint);
                }
                else if (host.FellAt.TryRemove(characterId, out _))
                {
                    run.StoodUp(characterId);
                    await session.Character.ReviveAsync(fully: true);
                }
            }
        }

        private static ClientSession? Fallen(ScriptedInstanceRun run, long characterId) => run.Players()
            .WherePlayer(p => p.CharacterId == characterId && !p.IsAlive).FirstOrDefault();

        private async Task ReturnAsync(ClientSession session)
        {
            if (mapSpots.Find(MapSpotType.Act4RaidReturn) is { } spot)
            {
                await mapChangeService.BringBackAsync(session, spot.MapId, spot.MapX, spot.MapY);
                return;
            }

            await mapChangeService.BringHomeAsync(session);
        }

        private sealed class RaidHost(Act4RaidService service, IClock clock, long familyId, FactionType faction, Act4RaidType raid,
            Guid opening, Instant openedAt,
            ScriptedInstanceDefinition definition) : IInstanceRunHost
        {
            public Instant OpenedAt { get; } = openedAt;

            public Instant StartedAt { get; } = clock.GetCurrentInstant();

            public long FamilyId { get; } = familyId;

            public FactionType Faction { get; } = faction;

            public Act4RaidType Raid { get; } = raid;

            public Guid Opening { get; } = opening;

            public Guid WinId { get; } = Guid.NewGuid();

            public bool LostSomeone { get; private set; }

            public ConcurrentDictionary<long, Instant> FellAt { get; } = new();

            public string Name => Script(Raid);

            // Long enough to pick up what the boss threw, as in a raid opened with a seal.
            public TimeSpan ReturnDelay => TimeSpan.FromSeconds(30);

            public TimeSpan AlreadyElapsed => (clock.GetCurrentInstant() - OpenedAt).ToTimeSpan();

            public Task EndedAsync(ScriptedInstanceRun run, EndStateType state) =>
                state == EndStateType.Success ? service.WonAsync(this, run, definition) : Task.CompletedTask;

            public Task ReturnAsync(ClientSession session) => service.ReturnAsync(session);

            public Task PlayerDownAsync(ScriptedInstanceRun run, PlayerComponentBundle player)
            {
                LostSomeone = true;
                FellAt[player.CharacterId] = clock.GetCurrentInstant();
                return service.AskToReviveAsync(player);
            }

            public Task RevivalAnsweredAsync(ScriptedInstanceRun run, PlayerComponentBundle player, RevivalType answer) =>
                service.AnswerRevivalAsync(this, run, player, answer);

            // A player down when the boss falls still stands up in time for the loot.
            public Task HudTickAsync(ScriptedInstanceRun run) =>
                run.EndState is null or EndStateType.Success ? service.ReviveDueAsync(this, run) : Task.CompletedTask;
        }
    }
}
