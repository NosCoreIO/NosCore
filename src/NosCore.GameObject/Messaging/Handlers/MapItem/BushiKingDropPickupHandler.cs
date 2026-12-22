//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Networking;
using NosCore.GameObject.Services.BushiKingDefenceService;
using BushiKing = NosCore.GameObject.Services.BushiKingDefenceService.BushiKingDefenceService;

namespace NosCore.GameObject.Messaging.Handlers.MapItem
{
    // What a soldier of the Bushi King Defence raid drops never reaches a bag: picking it up calls in a soldier.
    [UsedImplicitly]
    public sealed class BushiKingDropPickupHandler(IBushiKingDefenceService bushiKingDefenceService)
    {
        [UsedImplicitly]
        public async Task Handle(MapItemPickedUpEvent evt)
        {
            var mapInstance = evt.ClientSession.Character.MapInstance;
            if (evt.VNum is < BushiKing.FirstDrop or > BushiKing.LastDrop
                || mapInstance is not { MapInstanceType: MapInstanceType.BushiKingDefenceInstance }
                || !mapInstance.TryRemoveMapItem(evt.VisualId))
            {
                return;
            }

            await mapInstance.SendPacketAsync(evt.GenerateGet());
            await bushiKingDefenceService.CollectAsync(evt.ClientSession, evt.VNum);
        }
    }
}
