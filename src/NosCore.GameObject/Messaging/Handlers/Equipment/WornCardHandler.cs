//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.EquipmentService;

namespace NosCore.GameObject.Messaging.Handlers.Equipment
{
    // A character comes into the world, and onto every map, wearing what grants its cards.
    [UsedImplicitly]
    public sealed class WornCardHandler(IWornCardService wornCardService)
    {
        [UsedImplicitly]
        public Task Handle(ItemWornEvent evt) => wornCardService.RefreshAsync(evt.Character);

        [UsedImplicitly]
        public Task Handle(MapInstanceEnteredEvent evt) => wornCardService.RefreshAsync(evt.ClientSession.Character);
    }
}
