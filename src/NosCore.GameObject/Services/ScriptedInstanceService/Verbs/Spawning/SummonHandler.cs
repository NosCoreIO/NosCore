//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;
using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Networking;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Shared.Enumerations;
using System.Collections.Generic;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Spawning;

[UsedImplicitly]
public sealed class SummonHandler : IScriptVerbHandler<SummonVerb>
{
    public void Handle(ScriptedInstanceRun run, SummonVerb verb)
    {
        var mapInstance = run.Room(verb.Room);
        foreach (var spawn in verb.Monsters)
        {
            if (run.MonsterOrLog(spawn.VNum) is not { } npcMonster)
            {
                continue;
            }

            run.Counted(verb.Room);
            var isObjective = run.IsObjective(verb.Room, spawn.VNum);
            run.OnRoomLater(mapInstance, () =>
            {
                var monster = mapInstance.SummonMonster(npcMonster, spawn.At.X, spawn.At.Y, spawn.IsHostile);
                monster.DeathStep = spawn.OnDeath;
                monster.KillStep = spawn.OnKill;
                monster.IsTarget = spawn.IsTarget;
                monster.IsObjective = isObjective;
                monster.HeldSkills = spawn.OrderedSkills;
                monster.SkillSounds = spawn.Sounds;
                if (spawn.Dialog != 0)
                {
                    monster.Dialog = spawn.Dialog;
                }

                if (spawn.OnHit != null || spawn.OnHpBelow is { Count: > 0 })
                {
                    monster.HitStep = spawn.OnHit;
                    monster.HpThresholds = spawn.OnHpBelow ?? [];
                }

                if (spawn.Hatches is { } hatching)
                {
                    Hatch(run, mapInstance, monster, hatching, spawn.IsHostile);
                }

                var markAwaited = run.TakeAwaitedMark(verb.Room);
                if (spawn.IsBonus || markAwaited)
                {
                    ScriptedInstanceRun.Mark(monster);
                }

                List<IPacket> appearing = [monster.GenerateIn()];
                if (spawn.IsBoss)
                {
                    run.BossAppeared(mapInstance, monster, spawn.VNum);
                    appearing.Add(monster.GenerateRboss());
                }

                if (spawn.Says is { } line)
                {
                    appearing.Add(monster.GenerateSayi(SayColorType.Default, line));
                }

                return mapInstance.SendPacketsAsync(appearing);
            });
        }
    }

    private static void Hatch(ScriptedInstanceRun run, MapInstance mapInstance, MonsterComponentBundle monster,
        Hatching hatching, bool isHostile)
    {
        if (run.MonsterOrLog(hatching.Into) is not { } into)
        {
            return;
        }

        var isObjective = run.RoomOf(mapInstance.MapInstanceId) is { } room && run.IsObjective(room, hatching.Into);

        run.Later(Duration.FromTimeSpan(hatching.After), () => run.OnRoomLater(mapInstance, async () =>
        {
            if (!monster.IsAlive)
            {
                return;
            }

            monster.IsAlive = false;
            run.Aggro.Clear(monster);
            await mapInstance.SendPacketAsync(new OutPacket { VisualType = VisualType.Monster, VisualId = monster.VisualId });
            run.MonstersSummoned++;
            var hatched = mapInstance.SummonMonster(into, monster.PositionX, monster.PositionY, isHostile);
            hatched.DeathStep = monster.DeathStep;
            hatched.IsTarget = monster.IsTarget;
            hatched.IsObjective = isObjective;
            await mapInstance.SendPacketAsync(hatched.GenerateIn());
        }));
    }
}
