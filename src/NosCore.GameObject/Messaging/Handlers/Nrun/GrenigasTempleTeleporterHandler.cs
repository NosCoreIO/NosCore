//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;

namespace NosCore.GameObject.Messaging.Handlers.Nrun
{
    // Priestess Serizad's trip to Grenigas Temple; each trip uses one Rune Piece.
    [UsedImplicitly]
    public sealed class GrenigasTempleTeleporterHandler(IMapChangeService mapChangeService, List<TeleporterDto> teleporters)
        : NpcTeleportHandler(mapChangeService, teleporters)
    {
        public const short RunePieceVNum = 5919;

        public override NrunRunnerType Runner => NrunRunnerType.GoToGrenigasTemple;

        protected override long Cost(NpcComponentBundle npc, short index) => 0;

        protected override Task<bool> MayTravelAsync(ClientSession session, NpcComponentBundle npc) =>
            Task.FromResult(session.Character.InventoryService.CountItem(RunePieceVNum) > 0);

        protected override async Task TravelAsync(ClientSession session, TeleporterDto destination)
        {
            await session.SendPacketsAsync(session.Character.InventoryService.RemoveItemAmountByVNum(RunePieceVNum, 1));
            await base.TravelAsync(session, destination);
            await session.SendPacketAsync(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = Game18NConstString.UsedRunePieceToArriveAtTempleEntrance,
            });
        }
    }
}
