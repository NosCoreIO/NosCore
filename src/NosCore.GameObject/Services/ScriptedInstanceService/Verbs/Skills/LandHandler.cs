//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using JetBrains.Annotations;
using NodaTime;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.MonsterBehaviours;
using NosCore.GameObject.Services.SkillService;
using NosCore.Networking;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Skills;

[UsedImplicitly]
public sealed class LandHandler(IBattleService battleService, ISkillCatalog skills, IClock clock) : IScriptVerbHandler<LandVerb>
{
    public void Handle(ScriptedInstanceRun run, LandVerb verb)
    {
        var room = run.Room(verb.Room);
        run.OnRoomLater(room, async () =>
        {
            foreach (var monster in room.EnumerateMonsters().Where(m => m.VNum == verb.VNum && m.IsAlive).ToList())
            {
                if (monster.Leap is not { } leap)
                {
                    continue;
                }

                monster.Leap = null;
                monster.NoAttack = false;
                monster.CastingUntil = clock.GetCurrentInstant().Plus(AttackBehaviour.BasicCooldown(monster.NpcMonster));
                if (leap.Landing is { } cell)
                {
                    await monster.TeleportAsync(cell.X, cell.Y);
                }

                if (monster.SkillSound(leap.SkillVNum, atBlow: true) is { } sound)
                {
                    await room.SendPacketAsync(sound);
                }

                await battleService.StrikeAroundItselfAsync(monster, new HitArguments { Skill = skills.GetSkill(leap.SkillVNum) });
            }
        });
    }
}
