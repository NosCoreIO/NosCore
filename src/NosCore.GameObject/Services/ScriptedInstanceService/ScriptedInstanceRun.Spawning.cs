//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NodaTime;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Instances.Abstractions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Shared.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Rooms;
using NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Spawning;
using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    // Monsters, NPCs, waves and items placed in the rooms, and the cells they are placed on.
    public partial class ScriptedInstanceRun
    {
        private static readonly Duration ProtectedNpcFailDelay = Duration.FromMilliseconds(1500);
        private const int EscortReach = 5;
        private const int EscortJoinedEffect = 5004;
        private const byte EscortJoinedAction = 3;

        public void SummonWave(int room, byte wave) => Do(new SummonWaveVerb(room, wave));

        public void DropWave(int room, byte wave) => Do(new DropWaveVerb(room, wave));

        public void Throw(int room, Spot around, int spread, params ItemPile[] piles) => Do(new ThrowVerb(room, around, spread, piles));

        public int MonstersAlive(int room) => Ask<MonstersAliveQuery, int>(new MonstersAliveQuery(room));

        public bool WasCleared(int room) => Ask<WasClearedQuery, bool>(new WasClearedQuery(room));

        public int PlayersIn(int room) => Ask<PlayersInQuery, int>(new PlayersInQuery(room));

        public void ThrowWhereFell(int room, short vNum, int spread, params ItemPile[] piles) =>
            Do(new ThrowWhereFellVerb(room, vNum, spread, piles));

        internal Dictionary<(int Room, short VNum), Spot> LastFalls => _lastFalls;

        public void CountNpcFalls(int room) => Do(new CountNpcFallsVerb(room));

        public int KillsIn(int room) => Ask<KillsInQuery, int>(new KillsInQuery(room));

        public bool OneSideStanding(int room) => Ask<OneSideStandingQuery, bool>(new OneSideStandingQuery(room));

        public void SetPvp(int room, bool isPvp) => Do(new SetPvpVerb(room, isPvp));

        internal Dictionary<int, int> AliveByRoom => _aliveByRoom;

        internal HashSet<int> Cleared => _cleared;

        internal Dictionary<int, int> KilledByRoom => _killedByRoom;

        internal IItemThrowService ItemThrow => _itemThrowService;

        internal IAggroService Aggro => _aggroService;

        internal IEnumerable<PlayerComponentBundle> PlayersOf(MapInstance room) =>
            _sessionRegistry.GetClientSessionsByMapInstance(room.MapInstanceId)
                .Characters()
                .Where(player => !IsVisitedBy(player));

        internal MonsterStrength? StrengthOf(short vNum) =>
            _script.Definition.MonsterLevels.TryGetValue(vNum, out var strength) ? strength : null;

        internal NpcMonsterDto? MonsterOrLog(short vNum)
        {
            var npcMonster = _npcMonsters.GetNpcMonster(vNum);
            if (npcMonster == null)
            {
                _logger.LogError(_logLanguage[LogLanguageKey.SCRIPTED_INSTANCE_MONSTER_MISSING], Name, vNum);
            }

            return npcMonster;
        }

        // Nobody joins a started run, and those who leave do not make it easier.
        private void CountStarters()
        {
            _starters = Math.Max(1, Players().Count(p => p.HasPlayerEntity));
            foreach (var room in _rooms.Values)
            {
                OnRoomLater(room, () =>
                {
                    foreach (var monster in room.EnumerateMonsters().Where(m => m.IsAlive && !m.IsSummoned()))
                    {
                        ToughenForStarters(monster);
                    }

                    return Task.CompletedTask;
                });
            }
        }

        internal void ToughenForStarters(MonsterComponentBundle monster)
        {
            if (_starters is not { } starters)
            {
                return;
            }

            var lost = monster.MaxHp - monster.Hp;
            monster.MaxHp = _host.MonsterHp(monster.MaxHp, starters);
            monster.Hp = monster.MaxHp - lost;
        }

        internal void BossAppeared(MapInstance room, MonsterComponentBundle monster, short vNum)
        {
            _bosses.TryAdd((room, (int)monster.VisualId), 0);
            BossVNum ??= vNum;
        }

        internal void AddEscort(MapInstance room, int npcId) => _escorts.Add((room, npcId));

        internal void MakeEscort(MapInstance room, NpcComponentBundle npc)
        {
            npc.IsEscort = true;
            AddEscort(room, (int)npc.VisualId);
        }

        internal void AddLivingNpc(MapInstance room, long npcId) => _livingNpcs.TryAdd((room.MapInstanceId, npcId), 0);

        internal long? NewestArrival(int room) => _newestArrival.TryGetValue(room, out var characterId) ? characterId : null;

        internal void Summoned(int room)
        {
            MonstersSummoned++;
            _clearBringsMonsters |= IsClearing(room);
        }

        internal void Counted(int room)
        {
            Summoned(room);
            _aliveByRoom[room] = _aliveByRoom.GetValueOrDefault(room) + 1;
        }

        public void Summon(int room, params MonsterSpawn[] monsters) => Do(new SummonVerb(room, monsters));

        

        public void SummonNpcs(int room, params NpcSpawn[] npcs) => Do(new SummonNpcsVerb(room, npcs));

        private async Task RecruitEscortsAsync()
        {
            foreach (var (room, npcId) in _escorts)
            {
                await OnRoom(room, () => RecruitEscortAsync(room, npcId));
            }
        }

        private async Task RecruitEscortAsync(MapInstance room, int npcId)
        {
            if (room.GetNpcById(npcId) is not { IsAlive: true, LeaderId: 0 } escort)
            {
                return;
            }

            if (PlayersOf(room)
                    .Where(p => p.IsAlive && Math.Max(Math.Abs(p.PositionX - escort.PositionX),
                        Math.Abs(p.PositionY - escort.PositionY)) <= EscortReach)
                    .Select(p => (PlayerComponentBundle?)p)
                    .FirstOrDefault() is not { } leader)
            {
                return;
            }

            escort.LeaderId = leader.CharacterId;
            await room.SendPacketAsync(escort.GenerateEff(EscortJoinedEffect));
            await leader.SendPacketAsync(new CtlPacket
            {
                Type = VisualType.Npc, PetId = escort.VisualId, Action = EscortJoinedAction, Unknown = 0
            });
            await room.SendPacketAsync(escort.GenerateCond());
        }

        // Whoever comes near next leads them.
        private void FreeEscortsOf(long leaderId)
        {
            foreach (var (room, npcId) in _escorts)
            {
                _pending.Add(() => OnRoom(room, () =>
                {
                    if (room.GetNpcById(npcId) is { } escort && escort.LeaderId == leaderId)
                    {
                        escort.LeaderId = 0;
                    }

                    return Task.CompletedTask;
                }));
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

                    var (hp, mp, npcMonster, isHostile, isMoving) = (npc.Hp, npc.Mp, npc.NpcMonster, npc.IsHostile, npc.IsMoving);
                    var (isProtected, deathStep) = (npc.IsProtected, npc.DeathStep);
                    _livingNpcs.TryRemove((left.MapInstanceId, npcId), out _);
                    left.RemoveNpc(npc);
                    await left.SendPacketAsync(new OutPacket { VisualType = VisualType.Npc, VisualId = npcId });
                    _pending.Add(() => OnRoom(arrival, () =>
                    {
                        var moved = arrival.SummonNpc(npcMonster, leader.PositionX, leader.PositionY, isMoving);
                        moved.Hp = hp;
                        moved.Mp = mp;
                        moved.IsHostile = isHostile;
                        moved.IsProtected = isProtected;
                        moved.DeathStep = deathStep;
                        moved.IsEscort = true;
                        moved.LeaderId = leader.CharacterId;
                        _escorts[index] = (arrival, (int)moved.VisualId);
                        AddLivingNpc(arrival, moved.VisualId);
                        return arrival.SendPacketAsync(moved.GenerateIn());
                    }));
                }));
            }
        }

        // A protected NPC has fallen. The run fails about two seconds later: checked on the
        // one-second tick, a 1.5 s wait fails it between 1.5 and 2.5 s after the fall. Whether the failed-mission
        // line comes first is the script's choice.
        public Task ProtectedNpcFellAsync(Guid mapInstanceId)
        {
            return RunAsync(() =>
            {
                if (RoomOf(mapInstanceId) != null && !IsOver && !_protectedNpcFell)
                {
                    _protectedNpcFell = true;
                    Later(ProtectedNpcFailDelay, () =>
                    {
                        if (_script.Definition.AnnouncesProtectedNpcFall)
                        {
                            _pending.Add(() => BroadcastAsync(I18NPackets.Msgi(MessageType.Notification, Game18NConstString.QuickMissionFailed)));
                        }

                        End(EndStateType.Fail);
                        return Task.CompletedTask;
                    });
                }

                return Task.CompletedTask;
            });
        }

        public Task NpcFellAsync(Guid mapInstanceId, long npcId, short vNum)
        {
            return RunAsync(async () =>
            {
                if (!_livingNpcs.TryRemove((mapInstanceId, npcId), out _))
                {
                    return;
                }

                NpcsLost++;
                if (RoomOf(mapInstanceId) is { } room && NpcFallsCounted.Contains(room) && !IsOver)
                {
                    _killedByRoom[room] = _killedByRoom.GetValueOrDefault(room) + 1;
                    await CallScriptAsync(run => _script.OnMonsterKilled(run, room, vNum));
                }
            });
        }

        public void Hunt(int room, short vNum) => Do(new HuntVerb(room, vNum));

        public void Dismiss(int room, short vNum) => Do(new DismissVerb(room, vNum));

        public void Dismiss(int room) => Do(new DismissVerb(room));

        public void EscortNpcs(int room, short vNum) => Do(new EscortNpcsVerb(room, vNum));

        public void SetRates(int room, int experience, int drops) => Do(new SetRatesVerb(room, experience, drops));

        public Spot? WhereIs(int room, short vNum) => Ask<WhereIsQuery, Spot?>(new WhereIsQuery(room, vNum));

        public Spot? RandomPlayerCell(int room) => Ask<RandomPlayerCellQuery, Spot?>(new RandomPlayerCellQuery(room));

        public Spot RandomCell(int room) => Ask<RandomCellQuery, Spot>(new RandomCellQuery(room));

        public Spot RandomCell(int room, Spot around, short radius) => Ask<RandomCellQuery, Spot>(new RandomCellQuery(room, around, radius));

        // How far from the script's start cell a player can land in the first room.
        public const short StartSpread = 4;

        // Each entry lands on its own walkable cell within StartSpread of the script's start cell.
        public Spot StartCell()
        {
            var start = new Spot(_script.Definition.StartX, _script.Definition.StartY);
            return FirstRoom is { } room ? RandomCell(room, start, StartSpread) : start;
        }

        public void PlaceNpc(int room, short vNum, Spot at) => Do(new PlaceNpcVerb(room, vNum, at));

        public void PlaceItem(int room, short vNum, Spot at) => Do(new PlaceItemVerb(room, vNum, at));
    }
}
