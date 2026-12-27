//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NodaTime;
using NosCore.Algorithm.GlacernonWarService;
using NosCore.Core.Configuration;
using NosCore.Core.Time;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.MapInstanceAccessService;
using NosCore.GameObject.Services.MapSpotService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.Portals;
using NosCore.Shared.Enumerations;
using Wolverine;

namespace NosCore.GameObject.Services.FactionWarService;

// Each channel runs its own war. Every enemy player killed on Act 4 moves the killer's side one
// percent closer to its raid, every monster a twentieth of that. At 100% Lord Mukraju appears in that side's camp, and killing him
// within five minutes opens one of the four Glacernon raids to that side for an hour.
public sealed class FactionWarService(IClock clock, ISessionRegistry sessionRegistry,
    IMapInstanceAccessorService mapInstanceAccessorService, INpcMonsterCatalog npcMonsters,
    IAggroService aggroService, IRandomProvider random, IMessageBus messageBus, IMapSpotCatalog mapSpots,
    IGlacernonWarService war, List<MapTypeMapDto> mapTypeMaps, IDao<FactionWarSideDto, Guid> sideDao,
    IOptions<WorldConfiguration> worldConfiguration)
    : IFactionWarService, ISingletonService
{
    public static readonly Duration GuardianTime = Duration.FromMinutes(5);
    public static readonly Duration RaidTime = Duration.FromHours(1);


    private static readonly Act4RaidType[] Raids = Enum.GetValues<Act4RaidType>();

    private readonly Lock _lock = new();
    private readonly SemaphoreSlim _saving = new(1, 1);
    private bool _unsaved;
    private readonly MapSpotDto? _gate = mapSpots.Find(MapSpotType.Act4RaidGate);
    private readonly HashSet<short> _unknownLand = mapTypeMaps.Where(m => m.MapTypeId == MapTypeType.Act42).Select(m => m.MapId).ToHashSet();
    private readonly Side _angel = new(FactionType.Angel, mapSpots.Find(MapSpotType.Act4GuardianAngel), Game18NConstString.LordMukrajuHasAppearedInThe, PortalType.BlueRaid);
    private readonly Side _demon = new(FactionType.Demon, mapSpots.Find(MapSpotType.Act4GuardianDemon), Game18NConstString.LordMukrajuHasAppearedInThe2, PortalType.DarkRaid);

    public int Progress(FactionType faction)
    {
        lock (_lock)
        {
            return SideOf(faction)?.Progress ?? 0;
        }
    }

    public Act4WarMode Mode(FactionType faction)
    {
        lock (_lock)
        {
            return SideOf(faction)?.Mode ?? Act4WarMode.Gathering;
        }
    }

    public Act4RaidType? OpenRaid(FactionType faction)
    {
        lock (_lock)
        {
            return SideOf(faction) is { Mode: Act4WarMode.RaidOpen } side ? side.Raid : null;
        }
    }

    public Instant? RaidClosesAt(FactionType faction)
    {
        lock (_lock)
        {
            return SideOf(faction) is { Mode: Act4WarMode.RaidOpen } side ? side.EndsAt : null;
        }
    }

    public Guid? RaidOpening(FactionType faction)
    {
        lock (_lock)
        {
            return SideOf(faction) is { Mode: Act4WarMode.RaidOpen } side ? side.RaidOpeningId : null;
        }
    }

    public FcPacket GenerateFc(PlayerComponentBundle player)
    {
        var now = clock.GetCurrentInstant();
        lock (_lock)
        {
            return new FcPacket
            {
                Faction = player.Faction,
                MinutesUntilReset = MinutesUntilReset(now),
                Angel = _angel.GenerateFcSubPacket(now),
                Demon = _demon.GenerateFcSubPacket(now),
            };
        }
    }

    public GpPacket? GenerateRaidGate(PlayerComponentBundle player) => GenerateRaidGate(player, player.Faction, isDisabled: false);

    public async Task ShowNewSideAsync(PlayerComponentBundle player, FactionType previous)
    {
        await player.SendPacketAsync(GenerateFc(player));
        if (GenerateRaidGate(player, previous, isDisabled: true) is { } oldGate)
        {
            await player.SendPacketAsync(oldGate);
        }

        if (GenerateRaidGate(player) is { } gate)
        {
            await player.SendPacketAsync(gate);
        }
    }

    private GpPacket? GenerateRaidGate(PlayerComponentBundle player, FactionType faction, bool isDisabled)
    {
        lock (_lock)
        {
            return _gate is { } gate && player.MapInstance?.Map.MapId == gate.MapId
                && SideOf(faction) is { Mode: Act4WarMode.RaidOpen } side
                ? side.GenerateGate(gate, isDisabled)
                : null;
        }
    }

    public async Task<bool> RecordKillAsync(PlayerComponentBundle killer, PlayerComponentBundle victim)
    {
        if (killer.Faction == FactionType.Neutral || killer.Faction == victim.Faction)
        {
            return false;
        }

        var guardianCalled = AddProgress(killer.Faction, war.PlayerKillProgress, out _);

        var now = clock.GetCurrentInstant();
        await killer.StartSeasonIfDueAsync(now);
        await victim.StartSeasonIfDueAsync(now);
        killer.Act4Kill++;
        victim.Act4Dead++;
        victim.Act4Points = Math.Max(0, victim.Act4Points - war.PointsLostPerDeath);
        killer.EarnContribution(war.GetPlayerKillPoints(killer.Level, killer.HeroLevel, victim.Level, victim.HeroLevel), now);

        await killer.SendPacketAsync(killer.GenerateScr());
        await victim.SendPacketAsync(victim.GenerateScr());
        await AnnounceKillAsync(killer, victim);

        if (guardianCalled != null)
        {
            await SummonGuardianAsync(guardianCalled);
        }

        await RefreshAsync();

        if (killer.Family is { } family)
        {
            await messageBus.PublishAsync(new GlacernonEnemyDefeatedEvent(family.FamilyId, killer.CharacterId));
        }

        return true;
    }

    // Each side reads about its own player only, and never learns the enemy's name.
    private Task AnnounceKillAsync(PlayerComponentBundle killer, PlayerComponentBundle victim)
    {
        var (defeated, stolen) = killer.Faction == FactionType.Angel
            ? (Game18NConstString.SomeoneDefeatDemon, Game18NConstString.SomeonePowerStolenByAngel)
            : (Game18NConstString.SomeoneDefeatAngel, Game18NConstString.SomeonePowerStolenByDevil);
        var forKillers = killer.GenerateSayi2(SayColorType.Green, defeated, 1, killer.Name);
        var forVictims = victim.GenerateSayi2(SayColorType.Red, stolen, 1, victim.Name);
        var killerFaction = killer.Faction;
        var victimFaction = victim.Faction;
        return Act4Players().ForEachPlayerAsync(p => p.Faction == killerFaction ? p.SendPacketAsync(forKillers)
            : p.Faction == victimFaction ? p.SendPacketAsync(forVictims)
            : Task.CompletedTask);
    }

    public async Task<bool> RecordMonsterKillAsync(PlayerComponentBundle killer)
    {
        if (killer.Faction == FactionType.Neutral)
        {
            return false;
        }

        var now = clock.GetCurrentInstant();
        await killer.StartSeasonIfDueAsync(now);
        killer.EarnContribution(war.GetMonsterKillPoints(AreaOf(killer.MapInstance.Map.MapId)), now);
        await killer.SendPacketAsync(killer.GenerateScr());
        var guardianCalled = AddProgress(killer.Faction, war.MonsterKillProgress, out var percentageChanged);
        if (guardianCalled != null)
        {
            await SummonGuardianAsync(guardianCalled);
        }

        if (percentageChanged)
        {
            await RefreshAsync();
        }

        return true;
    }

    // Returns the side whose bar just filled, so its guardian can be summoned outside the lock.
    private Side? AddProgress(FactionType faction, int amount, out bool percentageChanged)
    {
        percentageChanged = false;
        lock (_lock)
        {
            if (SideOf(faction) is not { Mode: Act4WarMode.Gathering } side)
            {
                return null;
            }

            _unsaved = true;
            var before = side.Progress / 100;
            side.Progress = Math.Min(war.FullProgress, side.Progress + amount);
            percentageChanged = side.Progress / 100 != before;
            if (side.Progress != war.FullProgress)
            {
                return null;
            }

            side.Progress = 0;
            side.Mode = Act4WarMode.Guardian;
            side.EndsAt = clock.GetCurrentInstant() + GuardianTime;
            return side;
        }
    }

    public async Task<bool> GuardianDiedAsync(MonsterComponentBundle monster)
    {
        Side? opened;
        lock (_lock)
        {
            opened = new[] { _angel, _demon }.FirstOrDefault(s => s.Mode == Act4WarMode.Guardian
                && s.Guardian is { } guardian && guardian.MapInstanceId == monster.MapInstance.MapInstanceId
                && guardian.MonsterId == monster.VisualId);
            if (opened == null)
            {
                return false;
            }

            opened.Guardian = null;
            opened.Mode = Act4WarMode.RaidOpen;
            opened.Raid = Raids[random.Next(0, Raids.Length)];
            opened.RaidOpeningId = Guid.NewGuid();
            opened.EndsAt = clock.GetCurrentInstant() + RaidTime;
            _unsaved = true;
        }

        await SendGateAsync(opened, isDisabled: false);
        await RefreshAsync();
        return true;
    }

    public async Task TickAsync()
    {
        var now = clock.GetCurrentInstant();
        var ended = new List<(Side Side, Act4WarMode Mode, (Guid MapInstanceId, long MonsterId)? Guardian)>();
        lock (_lock)
        {
            foreach (var side in new[] { _angel, _demon })
            {
                if (side.Mode == Act4WarMode.Gathering || side.EndsAt > now)
                {
                    continue;
                }

                ended.Add((side, side.Mode, side.Guardian));
                side.Mode = Act4WarMode.Gathering;
                side.Guardian = null;
                side.Raid = null;
                side.RaidOpeningId = null;
                side.EndsAt = null;
                _unsaved = true;
            }
        }

        if (ended.Count > 0)
        {
            await CloseAsync(ended);
        }

        await SaveAsync();
    }

    public async Task RestoreAsync()
    {
        if (!worldConfiguration.Value.Act4Channel)
        {
            return;
        }

        var serverId = worldConfiguration.Value.ServerId;
        var rows = await sideDao.Where(s => s.ServerId == serverId).ToListAsync();
        var now = clock.GetCurrentInstant();
        var called = new List<Side>();
        lock (_lock)
        {
            foreach (var row in rows)
            {
                if (SideOf(row.Faction) is not { } side)
                {
                    continue;
                }

                side.Restore(row, now);
                if (side.Mode == Act4WarMode.Guardian)
                {
                    called.Add(side);
                }
            }
        }

        foreach (var side in called)
        {
            await SummonGuardianAsync(side);
        }
    }

    public async Task SaveAsync()
    {
        if (!worldConfiguration.Value.Act4Channel)
        {
            return;
        }

        await _saving.WaitAsync();
        try
        {
            FactionWarSideDto[] rows;
            lock (_lock)
            {
                if (!_unsaved)
                {
                    return;
                }

                _unsaved = false;
                rows = [_angel.ToDto(worldConfiguration.Value.ServerId), _demon.ToDto(worldConfiguration.Value.ServerId)];
            }

            try
            {
                foreach (var row in rows)
                {
                    await sideDao.TryInsertOrUpdateAsync(row).OrThrowAsync();
                }
            }
            catch
            {
                lock (_lock)
                {
                    _unsaved = true;
                }

                throw;
            }
        }
        finally
        {
            _saving.Release();
        }
    }

    private async Task CloseAsync(List<(Side Side, Act4WarMode Mode, (Guid MapInstanceId, long MonsterId)? Guardian)> ended)
    {
        foreach (var (side, mode, guardian) in ended)
        {
            if (mode == Act4WarMode.RaidOpen)
            {
                await SendGateAsync(side, isDisabled: true);
            }
            else if (guardian is { } left)
            {
                await DismissGuardianAsync(left.MapInstanceId, left.MonsterId);
            }
        }

        await RefreshAsync();
    }

    private async Task SummonGuardianAsync(Side side)
    {
        if (side.Camp is not { } spot
            || mapInstanceAccessorService.GetBaseMapById(spot.MapId) is not { } camp
            || npcMonsters.GetNpcMonster(MonsterRole.FactionGuardian) is not { } mukraju)
        {
            return;
        }

        var guardian = camp.SpawnMonster(mukraju, spot.MapX, spot.MapY, true);
        lock (_lock)
        {
            side.Guardian = (camp.MapInstanceId, guardian.VisualId);
        }

        await camp.SendPacketAsync(guardian.GenerateIn());
        await Task.WhenAll(Act4Players().Select(p => p.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, side.GuardianMessage))));
    }

    private async Task DismissGuardianAsync(Guid mapInstanceId, long monsterId)
    {
        if (mapInstanceAccessorService.GetMapInstance(mapInstanceId) is not { } camp
            || camp.GetMonsterById((int)monsterId) is not { IsAlive: true } guardian)
        {
            return;
        }

        guardian.IsAlive = false;
        aggroService.Clear(guardian);
        await camp.SendPacketAsync(new OutPacket { VisualType = VisualType.Monster, VisualId = guardian.VisualId });
    }

    private Task SendGateAsync(Side side, bool isDisabled)
    {
        if (_gate is not { } spot)
        {
            return Task.CompletedTask;
        }

        GpPacket gate;
        lock (_lock)
        {
            gate = side.GenerateGate(spot, isDisabled);
        }

        return Task.WhenAll(sessionRegistry
            .GetCharacters(p => p.Faction == side.Faction && p.MapInstance is { Kind.IsOpenWorld: true } map
                && map.Map.MapId == spot.MapId)
            .Select(p => p.SendPacketAsync(gate)));
    }

    private Task RefreshAsync() => Act4Players().ForEachPlayerAsync(p => p.SendPacketAsync(GenerateFc(p)));

    private IEnumerable<PlayerComponentBundle> Act4Players() => sessionRegistry.GetCharacters(p => p.MapInstance is { IsAct4: true });

    // The raid gate stands in Bitoren Tundra.
    private GlacernonArea AreaOf(short mapId) =>
        _unknownLand.Contains(mapId) ? GlacernonArea.UnknownLand
        : mapId == _gate?.MapId ? GlacernonArea.BitorenTundra
        : GlacernonArea.Other;

    private Side? SideOf(FactionType faction) => faction switch
    {
        FactionType.Angel => _angel,
        FactionType.Demon => _demon,
        _ => null,
    };

    private static int MinutesUntilReset(Instant now) => (int)(ServerCalendar.Local.StartOfNextMonth(now) - now).TotalMinutes;

    private sealed class Side(FactionType faction, MapSpotDto? camp,
        Game18NConstString guardianMessage, PortalType gateType)
    {
        public FactionType Faction { get; } = faction;
        public MapSpotDto? Camp { get; } = camp;
        public Game18NConstString GuardianMessage { get; } = guardianMessage;

        public int Progress { get; set; }
        public Act4WarMode Mode { get; set; } = Act4WarMode.Gathering;
        public Instant? EndsAt { get; set; }
        public Act4RaidType? Raid { get; set; }
        public Guid? RaidOpeningId { get; set; }
        public (Guid MapInstanceId, long MonsterId)? Guardian { get; set; }

        private Guid _rowId = Guid.NewGuid();

        public void Restore(FactionWarSideDto row, Instant now)
        {
            _rowId = row.Id;
            Progress = row.Progress;
            Mode = row.Mode;
            Raid = row.Raid;
            RaidOpeningId = row.RaidOpeningId;
            EndsAt = Mode switch
            {
                Act4WarMode.Guardian => now + GuardianTime,
                Act4WarMode.RaidOpen => now + RaidTime,
                _ => null,
            };
        }

        public FactionWarSideDto ToDto(byte serverId) => new()
        {
            Id = _rowId,
            ServerId = serverId,
            Faction = Faction,
            Progress = Progress,
            Mode = Mode,
            Raid = Raid,
            RaidOpeningId = RaidOpeningId,
        };

        public FcSubPacket GenerateFcSubPacket(Instant now) => new()
        {
            Percentage = (byte)(Progress / 100),
            Mode = Mode,
            SecondsLeft = EndsAt is { } endsAt ? (short)Math.Max(0, (endsAt - now).TotalSeconds) : (short)0,
            TotalSeconds = Mode switch
            {
                Act4WarMode.Guardian => (short)GuardianTime.TotalSeconds,
                Act4WarMode.RaidOpen => (short)RaidTime.TotalSeconds,
                _ => 0,
            },
            IsMorcos = Raid == Act4RaidType.Morcos,
            IsHatus = Raid == Act4RaidType.Hatus,
            IsCalvina = Raid == Act4RaidType.Calvina,
            IsBerios = Raid == Act4RaidType.Berios,
        };

        // Both sides' gates stand on the same spot; each player is only shown their own side's.
        public GpPacket GenerateGate(MapSpotDto gate, bool isDisabled) => new()
        {
            SourceX = gate.MapX,
            SourceY = gate.MapY,
            PortalType = gateType,
            PortalId = (int)(Raid ?? 0),
            IsDisabled = isDisabled,
        };
    }
}
