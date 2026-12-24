//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Networking;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Spawning;

[UsedImplicitly]
public sealed class SummonNpcsHandler(IMonsterLevelService monsterLevels) : IScriptVerbHandler<SummonNpcsVerb>
{
    public void Handle(ScriptedInstanceRun run, SummonNpcsVerb verb)
    {
        var mapInstance = run.Room(verb.Room);
        foreach (var spawn in verb.Npcs)
        {
            if (run.MonsterOrLog(spawn.VNum) is not { } npcMonster)
            {
                continue;
            }

            if (run.StrengthOf(spawn.VNum) is { } strength)
            {
                npcMonster = monsterLevels.AtLevel(npcMonster, strength.Level, strength.MaxHp);
            }

            var walks = mapInstance.MapInstanceType == MapInstanceType.TimeSpaceInstance;
            if (walks)
            {
                npcMonster = monsterLevels.AsTimeSpaceNpc(npcMonster);
            }

            run.NpcsSummoned++;
            run.OnRoomLater(mapInstance, () =>
            {
                var npc = mapInstance.SummonNpc(npcMonster, spawn.At.X, spawn.At.Y, walks);
                npc.IsHostile |= spawn.IsAlly;
                npc.DeathStep = spawn.OnDeath;
                npc.IsProtected = spawn.IsProtected;
                if (spawn.IsEscort)
                {
                    npc.IsEscort = true;
                    run.AddEscort(mapInstance, (int)npc.VisualId);
                }
                else
                {
                    run.AddLivingNpc(mapInstance, npc.VisualId);
                }

                return spawn.Says is { } line
                    ? mapInstance.SendPacketsAsync([npc.GenerateIn(), npc.GenerateSayi(SayColorType.Default, line)])
                    : mapInstance.SendPacketAsync(npc.GenerateIn());
            });
        }
    }
}
