//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;
using NosCore.Data.Enumerations.Map;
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
public sealed class SummonHandler(IMonsterLevelService monsterLevels) : IScriptVerbHandler<SummonVerb>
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

            if ((spawn.Strength ?? run.StrengthOf(spawn.VNum)) is { } strength)
            {
                npcMonster = monsterLevels.AtLevel(npcMonster, strength.Level, strength.MaxHp);
            }

            run.Counted(verb.Room);
            var isObjective = run.IsObjective(verb.Room, spawn.VNum);
            run.OnRoomLater(mapInstance, () =>
            {
                var monster = mapInstance.SummonMonster(npcMonster, spawn.At.X, spawn.At.Y, spawn.IsHostile, spawn.Direction);
                run.ToughenForStarters(monster);
                monster.DeathStep = spawn.OnDeath;
                monster.KillStep = spawn.OnKill;
                monster.IsTarget = spawn.IsTarget;
                monster.IsObjective = isObjective;
                monster.HeldSkills = spawn.OrderedSkills;
                monster.SkillSounds = spawn.Sounds;
                monster.SummonSpread = spawn.SummonSpread;
                monster.FallsAtPercent = spawn.FallsAtPercent;
                monster.Jumps = spawn.Jumps;
                monster.IsNewcomer = mapInstance.MapInstanceType == MapInstanceType.TimeSpaceInstance;
                if (spawn.Dialog != 0 && !run.IsDialogClosed(verb.Room, spawn.Dialog))
                {
                    monster.Dialog = spawn.Dialog;
                }

                if (spawn.OnHit != null || spawn.OnHpBelow is { Count: > 0 })
                {
                    monster.HitStep = spawn.OnHit;
                    monster.HpThresholds = spawn.OnHpBelow ?? [];
                }

                List<IPacket> appearing = [monster.GenerateIn(spawn.Effect)];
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

        run.MarkOneMonster(verb.Room);
    }
}
