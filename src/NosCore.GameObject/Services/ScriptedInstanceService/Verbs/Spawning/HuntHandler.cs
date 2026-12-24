//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;
using NosCore.GameObject.Ecs;
using NosCore.Networking;
using System.Linq;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Spawning;

[UsedImplicitly]
public sealed class HuntHandler : IScriptVerbHandler<HuntVerb>
{
    public void Handle(ScriptedInstanceRun run, HuntVerb verb)
    {
        if (run.MonsterOrLog(verb.VNum) is not { } npcMonster)
        {
            return;
        }

        run.Summoned(verb.Room);
        var mapInstance = run.Room(verb.Room);
        var preyId = run.NewestArrival(verb.Room);
        run.OnRoomLater(mapInstance, () =>
        {
            var prey = run.PlayersOf(mapInstance).Where(p => p.CharacterId == preyId && p.IsAlive)
                .Cast<PlayerComponentBundle?>().FirstOrDefault();
            var (x, y) = prey is { } target
                ? (target.PositionX, target.PositionY)
                : mapInstance.Map.RandomWalkableCell(run.Random, 100) ?? ((short)0, (short)0);
            var monster = mapInstance.SpawnMonster(npcMonster, x, y, true, isHostile: true);
            if (prey is { } hunted)
            {
                run.Aggro.AddThreat(monster, hunted, 1);
            }

            return mapInstance.SendPacketAsync(monster.GenerateIn());
        });
    }
}
