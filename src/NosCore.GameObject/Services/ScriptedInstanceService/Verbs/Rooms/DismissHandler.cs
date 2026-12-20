//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.Networking;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Shared.Enumerations;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Rooms;

// Dismissed monsters leave without counting as kills; dismissing the whole room also empties its count.
[UsedImplicitly]
public sealed class DismissHandler : IScriptVerbHandler<DismissVerb>
{
    public void Handle(ScriptedInstanceRun run, DismissVerb verb)
    {
        var room = run.Room(verb.Room);
        if (verb.VNum == null)
        {
            run.AliveByRoom[verb.Room] = 0;
        }

        run.OnRoomLater(room, async () =>
        {
            foreach (var monster in room.EnumerateMonsters().Where(m => (verb.VNum == null || m.VNum == verb.VNum) && m.IsAlive).ToList())
            {
                monster.IsAlive = false;
                run.Aggro.Clear(monster);
                await room.SendPacketAsync(new OutPacket { VisualType = VisualType.Monster, VisualId = monster.VisualId });
            }
        });
    }
}
