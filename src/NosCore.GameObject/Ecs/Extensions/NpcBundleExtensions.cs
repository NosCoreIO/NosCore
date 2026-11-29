//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject.Ecs.Extensions;

public static class NpcBundleExtensions
{
    // Returns the HP actually given back, never past the maximum; a dead NPC gets none.
    public static int RestoreHp(this NpcComponentBundle npc, int hp)
    {
        var healed = npc.IsAlive ? Math.Max(Math.Min(npc.MaxHp - npc.Hp, hp), 0) : 0;
        npc.Hp += healed;
        return healed;
    }
}
