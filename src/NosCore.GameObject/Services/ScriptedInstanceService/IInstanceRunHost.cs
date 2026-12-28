//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Networking;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Event;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.ScriptedInstanceService
{
    public readonly record struct WaveMonster(short VNum, short Amount, bool IsMoving);

    // What differs between the kinds of scripted instance: where their data comes from, what
    // an ending gives the players, and where the players go afterwards.
    public interface IInstanceRunHost
    {
        string Name { get; }

        // The client's id of the time-space the run plays; null for any other kind of run.
        short? TimeSpaceId => null;

        IEnumerable<WaveMonster> WaveMonsters(byte wave) => [];

        Task DropWaveAsync(MapInstance room, byte wave) => Task.CompletedTask;

        // A player's own blow that took HP from a monster of the run; a partner's or a pet's is not reported.
        void PlayerHitMonster(long characterId, int damage) { }

        Task EndedAsync(ScriptedInstanceRun run, EndStateType state);

        // The run's rooms are gone, whether or not it ever ended; whatever the host keeps for it can go too.
        Task ClosedAsync(ScriptedInstanceRun run) => Task.CompletedTask;

        Task ReturnAsync(ClientSession session);

        // Takes a player still in the one room, with their pets and partners, to a cell of the other.
        Task MoveAsync(ClientSession session, MapInstance from, MapInstance room, short x, short y) => throw new NotSupportedException();

        // How long the players stay after any ending but a timeout before they are sent back.
        TimeSpan ReturnDelay => TimeSpan.FromSeconds(10);

        TimeSpan OutOfLivesReturnDelay => ReturnDelay;

        // Whether the monsters left in the rooms stop moving and attacking once the run has ended.
        bool FreezesMonstersAtTheEnd => false;

        // False when the host starts the script itself, for instance once a sign-up is over.
        bool StartsOnFirstEntry => true;

        // How far into its timeline the script begins, for a run that joins an event already under way.
        TimeSpan AlreadyElapsed => TimeSpan.Zero;

        // A player whose HP reached zero inside the run. They stay out of the fight until the run
        // ends, unless the host stands them up again.
        Task PlayerDownAsync(ScriptedInstanceRun run, PlayerComponentBundle player) => Task.CompletedTask;

        // False when a player who falls gets up as on any ordinary map, with nothing for the run to decide.
        bool RevivesItsPlayers => true;

        // The player answered the revival dialog the host asked when they fell.
        Task RevivalAnsweredAsync(ScriptedInstanceRun run, PlayerComponentBundle player, RevivalType answer) => Task.CompletedTask;

        Task TickAsync(ScriptedInstanceRun run) => Task.CompletedTask;

        // Every tick from the start, including after the run has ended while its players wait to be sent back.
        Task HudTickAsync(ScriptedInstanceRun run) => Task.CompletedTask;

        // A player has gone from the run while it is under way, by any way out or by disconnecting.
        Task PlayerLeftAsync(ScriptedInstanceRun run, long characterId) => Task.CompletedTask;

        // A player has come into a room of the run, after what the room shows on arrival.
        Task ArrivedAsync(ScriptedInstanceRun run, ClientSession session, int room) => Task.CompletedTask;

        // The room's monster locker has been set, a kill has counted towards it, or a lever an objective counts
        // has been placed or pulled.
        Task LockerChangedAsync(ScriptedInstanceRun run, int room) => Task.CompletedTask;

        // A kill or a lever has just counted towards one of the room's goals, after LockerChangedAsync.
        Task GoalCountedAsync(ScriptedInstanceRun run, int room) => Task.CompletedTask;

        // Whether pulling a lever tells the room so. A raid says only that the goal moved on.
        bool AnnouncesLeverPulls => true;

        // Whether a pulled lever can be pulled again, which closes the doors it opened.
        bool LeversTurnBack => false;

        // Whether a room is told of each of its doors as it opens, or once as a player next comes in when nobody was there.
        bool AnnouncesDoors => false;

        // The lives shown in the mission window. Null for a host with no window.
        int? MissionLives => null;

        // Whether the players leave the first room only once one of them confirms the start.
        bool AsksToStart => false;

        // The HP of a monster the script brings in, with that many players inside as the start was confirmed.
        int MonsterHp(int hp, int players) => hp;

        // Whether the client draws the run's rooms as a map that fills in as they are discovered.
        bool DrawsRoomMap => false;

        // Where the client's room marker goes on entering a room, when no room map is drawn.
        RoomMarker RoomMarker => RoomMarker.Unchanged;

        // Whether the players are shown a running score, which the kills and cleared rooms below add to.
        bool ShowsScore => false;

        // A chain counts the marked monsters killed in a row, this one included; 0 for an unmarked monster.
        int KillPoints(byte monsterLevel, byte killerLevel, int chain) => 0;

        int RoomClearedPoints => 0;

        // How long after its last monster falls a room counts as cleared, checked on the one-second tick.
        TimeSpan ClearDelay => TimeSpan.Zero;

        // Whether what a closed talk or a pulled lever brings waits for the next one-second tick.
        bool AnswersOnTheTick => false;

        // Whether the run counts the players' own hits on each monster, so the kill that wins it can rank them.
        bool RanksDamage => false;

        Task NpcPlacedAsync(ScriptedInstanceRun run, MapInstance room, NpcComponentBundle npc) => Task.CompletedTask;

        Task CountdownAsync(ScriptedInstanceRun run, MapInstance room, TimeSpan length) =>
            room.SendPacketAsync(new EventPacket
            {
                Type = EventPacketType.TSTimer,
                Parameter = (int)(length.TotalMilliseconds / 100),
                SecondParameter = (int)(length.TotalMilliseconds / 100),
            });

        // Bouts, for the hosts that keep fighters. These run inside a script step, so packets go
        // through run.Queue.
        bool CallFighters(ScriptedInstanceRun run, MapInstance room) => false;

        void OpenBout(ScriptedInstanceRun run, MapInstance room) { }

        int FightersStanding(ScriptedInstanceRun run, MapInstance room) => 0;

        void EndBout(ScriptedInstanceRun run, MapInstance room) { }
    }
}
