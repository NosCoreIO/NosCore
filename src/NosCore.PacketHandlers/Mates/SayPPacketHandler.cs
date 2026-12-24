//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ChatService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Packets.ClientPackets.Mates;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Mates
{
    public class SayPPacketHandler(IMateControlService mateControlService, IPenaltyService penaltyService)
        : PacketHandler<SayPPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(SayPPacket packet, ClientSession session)
        {
            if (string.IsNullOrWhiteSpace(packet.Message) || await penaltyService.RefuseMutedSpeakerAsync(session))
            {
                return;
            }

            await mateControlService.TalkAsync(session.Character, packet.PetId, ChatLine.Clip(packet.Message));
        }
    }
}
