//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using JetBrains.Annotations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Portals;

[UsedImplicitly]
public sealed class TeleportRandomPlayersHandler : IScriptVerbHandler<TeleportRandomPlayersVerb>
{
    public void Handle(ScriptedInstanceRun run, TeleportRandomPlayersVerb verb)
    {
        var room = run.Room(verb.Room);
        run.OnRoomLater(room, async () =>
        {
            var standing = run.PlayersOf(room).Where(p => p.IsAlive).ToList();
            for (var picked = 0; picked < verb.Count && standing.Count > 0; picked++)
            {
                var player = standing[run.Random.Next(0, standing.Count)];
                standing.Remove(player);
                await player.TeleportAsync(verb.To.X, verb.To.Y);
                if (verb.Says is { } line)
                {
                    await room.SendPacketAsync(player.GenerateSayi(SayColorType.Default, line));
                }
            }
        });
    }
}
