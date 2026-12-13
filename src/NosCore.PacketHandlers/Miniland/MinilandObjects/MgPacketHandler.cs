//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.ClientPackets.Miniland;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Miniland.MinilandObjects
{
    public class MgPacketHandler(IMinigameService minigames) : PacketHandler<MinigamePacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(MinigamePacket minigamePacket, ClientSession clientSession) =>
            minigames.AnswerAsync(clientSession, minigamePacket);
    }
}
