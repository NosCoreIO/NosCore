//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Ecs.Extensions;

public static class SunWolfExtensions
{
    // Null while the player's wolf is dead, away or not theirs to call.
    public static NpcComponentBundle? LivingSunWolf(this PlayerComponentBundle player) =>
        player.SunWolfId != 0 && player.MapInstance?.GetNpcById(player.SunWolfId) is { IsAlive: true } wolf ? wolf : null;

    public static bool IsSunWolf(this IAliveEntity entity) =>
        entity is NpcComponentBundle npc && npc.World.HasComponent<SunWolfOrderComponent>(npc.Entity);

    public static void Order(this NpcComponentBundle wolf, short? skillVNum) =>
        wolf.World.SetComponent(wolf.Entity, new SunWolfOrderComponent(skillVNum));

    // The skill a script or a wolf's owner told the entity to cast on its next move.
    public static short? OrderedSkillVNum(this INonPlayableEntity entity) => entity switch
    {
        MonsterComponentBundle monster => monster.OrderedSkill,
        NpcComponentBundle npc => npc.World.TryGetComponent<SunWolfOrderComponent>(npc.Entity)?.OrderedSkill,
        _ => null,
    };

    public static void ForgetOrder(this INonPlayableEntity entity)
    {
        switch (entity)
        {
            case MonsterComponentBundle monster:
                monster.OrderedSkill = null;
                break;
            case NpcComponentBundle npc when npc.IsSunWolf():
                npc.Order(null);
                break;
        }
    }
}
