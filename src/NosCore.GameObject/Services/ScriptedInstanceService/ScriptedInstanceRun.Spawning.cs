//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Instances.Abstractions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    // Monsters, NPCs, waves and items placed in the rooms, and the cells they are placed on.
    public partial class ScriptedInstanceRun
    {
        private static readonly Duration ProtectedNpcFailDelay = Duration.FromMilliseconds(1500);
        private const int EscortReach = 4;
        private const int EscortJoinedEffect = 5004;
        private const byte EscortJoinedAction = 3;

        public void SummonWave(int room, byte wave)
        {
            var mapInstance = _rooms[room];
            foreach (var line in _host.WaveMonsters(wave))
            {
                if (_npcMonsters.GetNpcMonster(line.VNum) is not { } npcMonster)
                {
                    _logger.LogError(_logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_MONSTER_MISSING], Name, line.VNum);
                    continue;
                }

                for (var i = 0; i < line.Amount; i++)
                {
                    var (x, y) = mapInstance.Map.RandomWalkableCell(_random, 100) ?? (0, 0);
                    Counted(room);
                    _pending.Add(() => OnRoom(mapInstance, () =>
                    {
                        var monster = mapInstance.SpawnMonster(npcMonster, x, y, line.IsMoving, isHostile: true);
                        return mapInstance.SendPacketAsync(monster.GenerateIn());
                    }));
                }
            }
        }

        public void DropWave(int room, byte wave)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () => _host.DropWaveAsync(mapInstance, wave)));
        }

        public void Throw(int room, Spot around, int spread, params ItemPile[] piles)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () => _itemThrowService.ThrowAsync(mapInstance, around, spread, piles)));
        }

        public int MonstersAlive(int room) => _aliveByRoom.GetValueOrDefault(room);

        public bool WasCleared(int room) => _cleared.Contains(room);

        public int PlayersIn(int room) => PlayersOf(_rooms[room]).Count();

        public int KillsIn(int room) => _killedByRoom.GetValueOrDefault(room);

        public bool OneSideStanding(int room)
        {
            var standing = PlayersOf(_rooms[room]).Where(p => !_down.Contains(p.CharacterId)).ToList();
            return standing.All(p => standing.All(o => o.CharacterId == p.CharacterId
                || p.Group.ContainsKey(new Tuple<VisualType, long>(VisualType.Player, o.VisualId))));
        }

        public void SetPvp(int room, bool isPvp)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () =>
            {
                mapInstance.IsPvp = isPvp;
                return Task.CompletedTask;
            }));
        }

        internal IEnumerable<PlayerComponentBundle> PlayersOf(MapInstance room) =>
            _sessionRegistry.GetClientSessionsByMapInstance(room.MapInstanceId)
                .Where(s => s.HasPlayerEntity)
                .Select(s => s.Character);

        private void Counted(int room)
        {
            MonstersSummoned++;
            _aliveByRoom[room] = _aliveByRoom.GetValueOrDefault(room) + 1;
        }

        public void Summon(int room, params MonsterSpawn[] monsters)
        {
            var mapInstance = _rooms[room];
            foreach (var spawn in monsters)
            {
                if (_npcMonsters.GetNpcMonster(spawn.VNum) is not { } npcMonster)
                {
                    _logger.LogError(_logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_MONSTER_MISSING], Name, spawn.VNum);
                    continue;
                }

                Counted(room);
                _pending.Add(() => OnRoom(mapInstance, () =>
                {
                    var monster = mapInstance.SummonMonster(npcMonster, spawn.At.X, spawn.At.Y, spawn.IsHostile);
                    monster.DeathStep = spawn.OnDeath;
                    monster.IsTarget = spawn.IsTarget;
                    if (spawn.Dialog != 0)
                    {
                        monster.Dialog = spawn.Dialog;
                    }

                    if (spawn.OnHit != null || spawn.OnHpBelow is { Count: > 0 })
                    {
                        monster.HitStep = spawn.OnHit;
                        monster.HpThresholds = spawn.OnHpBelow ?? [];
                    }

                    if (spawn.Hatches is { } hatching)
                    {
                        Hatch(mapInstance, monster, hatching, spawn.IsHostile);
                    }

                    var markAwaited = _markAwaited.TryRemove(room, out _);
                    if (spawn.IsBonus || markAwaited)
                    {
                        Mark(monster);
                    }

                    List<IPacket> appearing = [monster.GenerateIn()];
                    if (spawn.IsBoss)
                    {
                        _bosses.TryAdd((mapInstance, (int)monster.VisualId), 0);
                        BossVNum ??= spawn.VNum;
                        appearing.Add(monster.GenerateRboss());
                    }

                    if (spawn.Says is { } line)
                    {
                        appearing.Add(monster.GenerateSayi(SayColorType.Default, line));
                    }

                    return mapInstance.SendPacketsAsync(appearing);
                }));
            }
        }

        private void Hatch(MapInstance mapInstance, MonsterComponentBundle monster, Hatching hatching, bool isHostile)
        {
            if (_npcMonsters.GetNpcMonster(hatching.Into) is not { } into)
            {
                _logger.LogError(_logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_MONSTER_MISSING], Name, hatching.Into);
                return;
            }

            Later(Duration.FromTimeSpan(hatching.After), () => _pending.Add(() => OnRoom(mapInstance, async () =>
            {
                if (!monster.IsAlive)
                {
                    return;
                }

                monster.IsAlive = false;
                _aggroService.Clear(monster);
                await mapInstance.SendPacketAsync(new OutPacket { VisualType = VisualType.Monster, VisualId = monster.VisualId });
                MonstersSummoned++;
                var hatched = mapInstance.SummonMonster(into, monster.PositionX, monster.PositionY, isHostile);
                hatched.IsTarget = monster.IsTarget;
                await mapInstance.SendPacketAsync(hatched.GenerateIn());
            })));
        }

        public void SummonNpcs(int room, params NpcSpawn[] npcs)
        {
            var mapInstance = _rooms[room];
            foreach (var spawn in npcs)
            {
                if (_npcMonsters.GetNpcMonster(spawn.VNum) is not { } npcMonster)
                {
                    _logger.LogError(_logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_MONSTER_MISSING], Name, spawn.VNum);
                    continue;
                }

                NpcsSummoned++;
                _pending.Add(() => OnRoom(mapInstance, () =>
                {
                    var npc = mapInstance.SummonNpc(npcMonster, spawn.At.X, spawn.At.Y);
                    npc.IsHostile |= spawn.IsAlly;
                    npc.DeathStep = spawn.OnDeath;
                    npc.IsProtected = spawn.IsProtected;
                    if (spawn.IsEscort)
                    {
                        npc.IsEscort = true;
                        _escorts.Add((mapInstance, (int)npc.VisualId));
                    }
                    else
                    {
                        _livingNpcs.TryAdd((mapInstance.MapInstanceId, npc.VisualId), 0);
                    }

                    return spawn.Says is { } line
                        ? mapInstance.SendPacketsAsync([npc.GenerateIn(), npc.GenerateSayi(SayColorType.Default, line)])
                        : mapInstance.SendPacketAsync(npc.GenerateIn());
                }));
            }
        }

        private async Task RecruitEscortsAsync()
        {
            foreach (var (room, npcId) in _escorts)
            {
                if (room.GetNpcById(npcId) is not { IsAlive: true, LeaderId: 0 } escort)
                {
                    continue;
                }

                if (PlayersOf(room)
                        .Where(p => p.IsAlive && Math.Max(Math.Abs(p.PositionX - escort.PositionX),
                            Math.Abs(p.PositionY - escort.PositionY)) <= EscortReach)
                        .Select(p => (PlayerComponentBundle?)p)
                        .FirstOrDefault() is not { } leader)
                {
                    continue;
                }

                escort.LeaderId = leader.CharacterId;
                await room.SendPacketAsync(escort.GenerateEff(EscortJoinedEffect));
                await leader.SendPacketAsync(new CtlPacket
                {
                    Type = VisualType.Npc, PetId = escort.VisualId, Action = EscortJoinedAction, Unknown = 0
                });
                await room.SendPacketAsync(escort.GenerateCond());
            }
        }

        // A led escort is carried over beside its leader rather than walking, as the rooms are separate maps.
        private void BringEscorts(PlayerComponentBundle leader, int room)
        {
            var arrival = _rooms[room];
            for (var i = 0; i < _escorts.Count; i++)
            {
                var index = i;
                var (left, npcId) = _escorts[index];
                if (left == arrival)
                {
                    continue;
                }

                _pending.Add(() => OnRoom(left, async () =>
                {
                    if (left.GetNpcById(npcId) is not { IsAlive: true } npc || npc.LeaderId != leader.CharacterId)
                    {
                        return;
                    }

                    var (hp, mp, npcMonster, isHostile) = (npc.Hp, npc.Mp, npc.NpcMonster, npc.IsHostile);
                    left.RemoveNpc(npc);
                    await left.SendPacketAsync(new OutPacket { VisualType = VisualType.Npc, VisualId = npcId });
                    _pending.Add(() => OnRoom(arrival, () =>
                    {
                        var moved = arrival.SummonNpc(npcMonster, leader.PositionX, leader.PositionY);
                        moved.Hp = hp;
                        moved.Mp = mp;
                        moved.IsHostile = isHostile;
                        moved.IsEscort = true;
                        moved.LeaderId = leader.CharacterId;
                        _escorts[index] = (arrival, (int)moved.VisualId);
                        return arrival.SendPacketAsync(moved.GenerateIn());
                    }));
                }));
            }
        }

        // An escort or a protected NPC has fallen. The run fails about two seconds later: checked on the
        // one-second tick, a 1.5 s wait fails it between 1.5 and 2.5 s after the fall. Whether the failed-mission
        // line comes first is the script's choice.
        public Task ProtectedNpcFellAsync(Guid mapInstanceId)
        {
            return RunAsync(() =>
            {
                if (RoomOf(mapInstanceId) != null && EndState == null && !_abandoned && !_protectedNpcFell)
                {
                    _protectedNpcFell = true;
                    Later(ProtectedNpcFailDelay, () =>
                    {
                        if (_script.Definition.AnnouncesProtectedNpcFall)
                        {
                            _pending.Add(() => BroadcastAsync(I18NPackets.Msgi(MessageType.Notification, Game18NConstString.QuickMissionFailed)));
                        }

                        End(EndStateType.Fail);
                    });
                }

                return Task.CompletedTask;
            });
        }

        public Task NpcFellAsync(Guid mapInstanceId, long npcId)
        {
            return RunAsync(() =>
            {
                if (_livingNpcs.TryRemove((mapInstanceId, npcId), out _))
                {
                    NpcsLost++;
                }

                return Task.CompletedTask;
            });
        }

        public void Hunt(int room, short vNum)
        {
            if (_npcMonsters.GetNpcMonster(vNum) is not { } npcMonster)
            {
                _logger.LogError(_logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_MONSTER_MISSING], Name, vNum);
                return;
            }

            MonstersSummoned++;
            var mapInstance = _rooms[room];
            var preyId = _newestArrival.TryGetValue(room, out var characterId) ? characterId : (long?)null;
            _pending.Add(() => OnRoom(mapInstance, () =>
            {
                var prey = PlayersOf(mapInstance).FirstOrDefault(p => p.CharacterId == preyId && p.IsAlive);
                var (x, y) = prey is { } target
                    ? (target.PositionX, target.PositionY)
                    : mapInstance.Map.RandomWalkableCell(_random, 100) ?? ((short)0, (short)0);
                var monster = mapInstance.SpawnMonster(npcMonster, x, y, true, isHostile: true);
                if (prey is { } hunted)
                {
                    _aggroService.AddThreat(monster, hunted, 1);
                }

                return mapInstance.SendPacketAsync(monster.GenerateIn());
            }));
        }

        public void Dismiss(int room, short vNum)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, async () =>
            {
                foreach (var monster in mapInstance.EnumerateMonsters().Where(m => m.VNum == vNum && m.IsAlive).ToList())
                {
                    monster.IsAlive = false;
                    _aggroService.Clear(monster);
                    await mapInstance.SendPacketAsync(new OutPacket { VisualType = VisualType.Monster, VisualId = monster.VisualId });
                }
            }));
        }

        public void Dismiss(int room)
        {
            var mapInstance = _rooms[room];
            _aliveByRoom[room] = 0;
            _pending.Add(() => OnRoom(mapInstance, async () =>
            {
                foreach (var monster in mapInstance.EnumerateMonsters().Where(m => m.IsAlive).ToList())
                {
                    monster.IsAlive = false;
                    _aggroService.Clear(monster);
                    await mapInstance.SendPacketAsync(new OutPacket { VisualType = VisualType.Monster, VisualId = monster.VisualId });
                }
            }));
        }

        public void SetRates(int room, int experience, int drops)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () =>
            {
                mapInstance.XpRate = experience;
                mapInstance.DropRate = drops;
                return Task.CompletedTask;
            }));
        }

        private const short DoorMargin = 3;

        public Spot RandomCell(int room)
        {
            var map = _rooms[room].Map;
            var cells = WalkableCells(map, DoorMargin);
            if (cells.Count == 0)
            {
                cells = WalkableCells(map, 0);
            }

            var (x, y) = cells.Count == 0 ? ((short)0, (short)0) : cells[_random.Next(0, cells.Count)];
            return new Spot(x, y);
        }

        public Spot RandomCell(int room, Spot around, short radius)
        {
            var side = (short)(2 * radius + 1);
            return _rooms[room].Map.RandomWalkableCell(_random, (short)(around.X - radius), (short)(around.Y - radius), side, side) is { } cell
                ? new Spot(cell.X, cell.Y)
                : around;
        }

        // How far from the script's start cell a player can land in the first room.
        public const short StartSpread = 4;

        // Each entry lands on its own walkable cell within StartSpread of the script's start cell.
        public Spot StartCell()
        {
            var start = new Spot(_script.Definition.StartX, _script.Definition.StartY);
            return FirstRoom is { } room ? RandomCell(room, start, StartSpread) : start;
        }

        private static List<(short X, short Y)> WalkableCells(GameObject.Map.Map map, short margin)
        {
            var cells = new List<(short X, short Y)>();
            for (var y = margin; y < map.Height - margin; y++)
            {
                for (var x = margin; x < map.Width - margin; x++)
                {
                    if (map.IsWalkable(x, y))
                    {
                        cells.Add((x, y));
                    }
                }
            }

            return cells;
        }

        public void PlaceNpc(int room, short vNum, Spot at)
        {
            if (_npcMonsters.GetNpcMonster(vNum) is not { } npcMonster)
            {
                _logger.LogError(_logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_MONSTER_MISSING], Name, vNum);
                return;
            }

            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, async () =>
            {
                var npc = mapInstance.PlaceNpc(npcMonster, at.X, at.Y);
                await mapInstance.SendPacketAsync(npc.GenerateIn());
                await _host.NpcPlacedAsync(this, mapInstance, npc);
            }));
        }

        public void PlaceItem(int room, short vNum, Spot at)
        {
            var mapInstance = _rooms[room];
            _pending.Add(() => OnRoom(mapInstance, () => _itemThrowService.PlaceAsync(mapInstance, at, vNum)));
        }
    }
}
