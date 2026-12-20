//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Shared.Enumerations;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Dialogs;

// Every living monster of that kind in the room speaks the line.
[UsedImplicitly]
public sealed class SayHandler : IScriptVerbHandler<SayVerb>
{
    public void Handle(ScriptedInstanceRun run, SayVerb verb)
    {
        var room = run.Room(verb.Room);
        run.OnRoomLater(room, () => room.SendPacketsAsync(room.EnumerateMonsters()
            .Where(m => m.VNum == verb.VNum && m.IsAlive)
            .Select(m => (IPacket)m.GenerateSayi(SayColorType.Default, verb.Line))
            .ToList()));
    }
}
