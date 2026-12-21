//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Event;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Clock;

[UsedImplicitly]
public sealed class StopRoomClockHandler : IScriptVerbHandler<StopRoomClockVerb>
{
    public void Handle(ScriptedInstanceRun run, StopRoomClockVerb verb)
    {
        run.RoomClocks.Remove(verb.Room);
        var room = run.Room(verb.Room);
        run.Queue(() => room.SendPacketAsync(new EventPacket
        {
            Type = EventPacketType.RedTimer,
            State = EventTimerState.Stopped
        }));
    }
}
