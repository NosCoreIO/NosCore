//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.SkillService;

namespace NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Skills;

[UsedImplicitly]
public sealed class JumpHandler(IBattleService battleService, ISkillCatalog skills) : IScriptVerbHandler<JumpVerb>
{
    public void Handle(ScriptedInstanceRun run, JumpVerb verb)
    {
        var room = run.Room(verb.Room);
        run.OnRoomLater(room, async () =>
        {
            foreach (var monster in room.EnumerateMonsters().Where(m => m.VNum == verb.VNum && m.IsAlive && m.Leap == null).ToList())
            {
                await monster.TeleportAsync(verb.To.X, verb.To.Y);
                if (skills.GetSkill(verb.Skill) is { } skill)
                {
                    await battleService.StrikeAroundItselfAsync(monster, new HitArguments { Skill = skill });
                }
            }
        });
    }
}
