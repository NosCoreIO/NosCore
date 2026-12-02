//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.CommandPackets;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.Networking;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    // Puts one item at the game master's feet that anyone may pick up.
    public class DropCommandPacketHandler(IItemCatalog itemCatalog, IItemGenerationService itemGenerationService,
            IMapItemGenerationService mapItemGenerationService)
        : PacketHandler<DropCommandPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(DropCommandPacket packet, ClientSession session)
        {
            if (itemCatalog.GetItem(packet.VNum) == null)
            {
                await session.SendPacketAsync(new MsgiPacket
                {
                    Type = MessageType.Default,
                    Message = Game18NConstString.ItemDoesNotExist
                });
                return;
            }

            var character = session.Character;
            var dropped = mapItemGenerationService.Create(character.MapInstance, itemGenerationService.Create(packet.VNum, 1),
                character.PositionX, character.PositionY);
            await character.MapInstance.SendPacketAsync(dropped.GenerateDrop());
        }
    }
}
