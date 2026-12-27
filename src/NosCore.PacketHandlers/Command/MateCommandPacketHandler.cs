//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.CommandPackets;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MateService;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    /// <summary>
    /// Gives the game master a pet or partner of a monster. It joins the team beside the game master when no mate of
    /// its kind is already in it, like one taken out of the Miniland.
    /// </summary>
    public class MateCommandPacketHandler(IMateService mateService) : PacketHandler<MateCommandPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(MateCommandPacket packet, ClientSession session)
        {
            if (!await mateService.GiveAsync(session.Character, packet.VNum, packet.MateType, packet.Level ?? 1))
            {
                await session.CannotFindAsync(packet.VNum);
            }
        }
    }
}
