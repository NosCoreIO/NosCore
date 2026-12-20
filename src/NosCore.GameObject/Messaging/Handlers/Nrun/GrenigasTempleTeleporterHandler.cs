//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using System.Collections.Generic;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.InventoryService;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    // Priestess Serizad's trip to Grenigas Temple; each trip uses one Rune Piece.
    [UsedImplicitly]
    public sealed class GrenigasTempleTeleporterHandler(IInventoryService inventoryService, IMapChangeService mapChangeService, List<TeleporterDto> teleporters)
        : NpcTeleportHandler(inventoryService, mapChangeService, teleporters)
    {
        public override NrunRunnerType Runner => NrunRunnerType.GoToGrenigasTemple;

        protected override async Task TravelAsync(ClientSession session, TeleporterDto destination)
        {
            await base.TravelAsync(session, destination);
            await session.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.UsedRunePieceToArriveAtTempleEntrance));
        }
    }
}
