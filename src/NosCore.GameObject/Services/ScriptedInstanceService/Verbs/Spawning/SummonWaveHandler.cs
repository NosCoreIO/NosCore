//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;
using NosCore.Networking;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Spawning;

[UsedImplicitly]
public sealed class SummonWaveHandler : IScriptVerbHandler<SummonWaveVerb>
{
    public void Handle(ScriptedInstanceRun run, SummonWaveVerb verb)
    {
        var mapInstance = run.Room(verb.Room);
        foreach (var line in run.Host.WaveMonsters(verb.Wave))
        {
            if (run.MonsterOrLog(line.VNum) is not { } npcMonster)
            {
                continue;
            }

            for (var i = 0; i < line.Amount; i++)
            {
                var (x, y) = mapInstance.Map.RandomWalkableCell(run.Random, 100) ?? (0, 0);
                run.Counted(verb.Room);
                var isObjective = run.IsObjective(verb.Room, line.VNum);
                run.OnRoomLater(mapInstance, () =>
                {
                    var monster = mapInstance.SpawnMonster(npcMonster, x, y, line.IsMoving, isHostile: true);
                    monster.IsObjective = isObjective;
                    return mapInstance.SendPacketAsync(monster.GenerateIn());
                });
            }
        }
    }
}
