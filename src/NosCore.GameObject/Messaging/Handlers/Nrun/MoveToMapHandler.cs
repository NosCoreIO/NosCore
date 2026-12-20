//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using JetBrains.Annotations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    // The champion area travel menus; the option names the destination map.
    [UsedImplicitly]
    public sealed class MoveToMapHandler(IInventoryService inventoryService, IMapChangeService mapChangeService, List<TeleporterDto> teleporters)
        : NpcTeleportHandler(inventoryService, mapChangeService, teleporters)
    {
        public override NrunRunnerType Runner => NrunRunnerType.MoveToMap;
    }
}
