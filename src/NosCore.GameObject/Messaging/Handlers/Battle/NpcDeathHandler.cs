//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.Networking;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    // Unlike a monster, the client keeps drawing an NPC whose closing hit says it died until it gets a `die`.
    [UsedImplicitly]
    public sealed class NpcDeathHandler
    {
        [UsedImplicitly]
        public Task Handle(EntityDiedEvent evt) =>
            evt.Victim is NpcComponentBundle npc && npc.MapInstance is { } map
                ? map.SendPacketAsync(npc.GenerateDie())
                : Task.CompletedTask;
    }
}
