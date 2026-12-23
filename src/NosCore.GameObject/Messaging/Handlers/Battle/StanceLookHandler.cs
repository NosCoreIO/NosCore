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
    [UsedImplicitly]
    public sealed class StanceLookHandler
    {
        [UsedImplicitly]
        public Task Handle(StanceChangedEvent evt) =>
            evt.Target is PlayerComponentBundle { UseSp: true, MapInstance: { } map } player
                ? map.SendPacketAsync(player.GenerateCMode())
                : Task.CompletedTask;
    }
}
