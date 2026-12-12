//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Infastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BazaarService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Packets.ClientPackets.Bazaar;
using NosCore.Packets.Enumerations;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Bazaar
{
    public class CBuyPacketHandler(INpcDialogService npcDialogService, IBazaarTradeService bazaarTrade)
        : PacketHandler<CBuyPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(CBuyPacket packet, ClientSession clientSession)
        {
            if (!npcDialogService.IsOpen(clientSession.Character, NpcDialogWindow.Bazaar))
            {
                return;
            }

            if (!await bazaarTrade.BuyAsync(clientSession, packet))
            {
                await clientSession.HandlePacketsAsync(new[] { new CBListPacket { Index = 0, ItemVNumFilter = new List<short>() } });
            }
        }
    }
}
