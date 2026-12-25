//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Instances.Abstractions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Event;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Clock;

// Start counts the clocks started in the room, so a clock started again is told apart from the one it replaced.
[UsedImplicitly]
public sealed class StartRoomClockHandler : IScriptVerbHandler<StartRoomClockVerb>
{
    public void Handle(ScriptedInstanceRun run, StartRoomClockVerb verb)
    {
        var start = run.RoomClockStarts[verb.Room] = run.RoomClockStarts.GetValueOrDefault(verb.Room) + 1;
        run.RoomClocks[verb.Room] = new RoomClock(start, run.Elapsed + verb.Length, verb.Length);
        run.TakeTheMarkOff(verb.Room);
        var room = run.Room(verb.Room);
        var clock = run.GenerateRoomClock(run.RoomClocks[verb.Room]);
        run.Queue(() => room.SendPacketAsync(clock));
    }
}
