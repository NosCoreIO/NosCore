//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;
using NosCore.Networking;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Spawning;

[UsedImplicitly]
public sealed class PlaceNpcHandler : IScriptVerbHandler<PlaceNpcVerb>
{
    public void Handle(ScriptedInstanceRun run, PlaceNpcVerb verb)
    {
        if (run.MonsterOrLog(verb.VNum) is not { } npcMonster)
        {
            return;
        }

        var mapInstance = run.Room(verb.Room);
        run.OnRoomLater(mapInstance, async () =>
        {
            var npc = mapInstance.PlaceNpc(npcMonster, verb.At.X, verb.At.Y);
            await mapInstance.SendPacketAsync(npc.GenerateIn());
            await run.Host.NpcPlacedAsync(run, mapInstance, npc);
        });
    }
}
