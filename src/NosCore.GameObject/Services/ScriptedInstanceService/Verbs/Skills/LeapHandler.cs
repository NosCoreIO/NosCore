//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using JetBrains.Annotations;
using NodaTime;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.MonsterBehaviours;
using NosCore.GameObject.Services.SkillService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Skills;

[UsedImplicitly]
public sealed class LeapHandler(IMonsterTargetResolver targets, ISkillCatalog skills) : IScriptVerbHandler<LeapVerb>
{
    public void Handle(ScriptedInstanceRun run, LeapVerb verb)
    {
        var room = run.Room(verb.Room);
        run.OnRoomLater(room, async () =>
        {
            if (skills.GetSkill(verb.Skill) is not { } skill)
            {
                return;
            }

            foreach (var monster in room.EnumerateMonsters().Where(m => m.VNum == verb.VNum && m.IsAlive && m.Leap == null).ToList())
            {
                if ((targets.CurrentTarget(monster) ?? Bystander(run, room)) is not { } target)
                {
                    continue;
                }

                monster.Leap = new Leap(verb.Skill, target.VisualType, target.VisualId);
                monster.NoAttack = true;
                monster.CastingUntil = Instant.MaxValue;
                List<IPacket> packets =
                [
                    new GuriPacket { Type = GuriPacketType.CancelTarget, Argument = (uint)monster.VisualType, EntityId = monster.VisualId },
                ];
                if (monster.SkillSound(verb.Skill, atBlow: false) is { } sound)
                {
                    packets.Add(sound);
                }

                packets.Add(new CtPacket
                {
                    VisualType = monster.VisualType,
                    VisualId = monster.VisualId,
                    TargetVisualType = target.VisualType,
                    TargetId = target.VisualId,
                    CastAnimationId = skill.CastAnimation,
                    CastEffect = skill.CastEffect,
                    SkillId = skill.SkillVNum
                });
                await room.SendPacketsAsync(packets);
            }
        });
    }

    private static IAliveEntity? Bystander(ScriptedInstanceRun run, MapInstance room)
    {
        var standing = run.PlayersOf(room).Where(p => p.IsAlive).ToList();
        return standing.Count == 0 ? null : standing[run.Random.Next(0, standing.Count)];
    }
}
