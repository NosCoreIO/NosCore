//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BazaarService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Packets.ClientPackets.Bazaar;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Bazaar
{
    public class CBListPacketHandler(INpcDialogService npcDialogService, IBazaarListService bazaarList)
        : PacketHandler<CBListPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(CBListPacket packet, ClientSession clientSession) =>
            npcDialogService.IsOpen(clientSession.Character, NpcDialogWindow.Bazaar)
                ? bazaarList.SearchAsync(clientSession, packet)
                : Task.CompletedTask;
    }
}
