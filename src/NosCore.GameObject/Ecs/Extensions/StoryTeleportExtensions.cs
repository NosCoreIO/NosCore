//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.MinilandService;

namespace NosCore.GameObject.Ecs.Extensions;

public static class StoryTeleportExtensions
{
    // A story teleport is taken once, by a player up and free in the open world or a Miniland: an instance and
    // Glacernon have their own ways out.
    public static bool CanTakeStoryTeleport(this PlayerComponentBundle player, ScriptDto step, IMinilandRegistry minilands) =>
        player.IsAlive && !player.InExchangeOrShop && player.TeleportedScriptRunId != step.Id
        && player.MapInstance is { IsAct4: false } map
        && (map.Kind.IsOpenWorld || minilands.GetByMapInstanceId(map.MapInstanceId) != null);
}
