//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using NosCore.GameObject.Services.ChatService;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Packets.ClientPackets.Chat;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Family
{
    public class FamilyChatPacketHandler(IPubSubHub pubSubHub, IPenaltyService penaltyService) : FamilyRequestHandler<FamilyChatPacket>, IWorldPacketHandler
    {
        protected override async Task ExecuteInFamilyAsync(FamilyChatPacket familyChatPacket, ClientSession session)
        {
            var family = session.Character.Family;
            if (family == null || string.IsNullOrWhiteSpace(familyChatPacket.Message)
                || await penaltyService.RefuseMutedSpeakerAsync(session))
            {
                return;
            }

            await pubSubHub.SendMessageAsync(new FamilyChatData
            {
                FamilyId = family.FamilyId,
                SenderId = session.Character.VisualId,
                SenderName = session.Character.Name,
                SenderMapInstanceId = session.Character.MapInstanceId,
                Message = ChatLine.Clip(familyChatPacket.Message).Trim()
            });
        }
    }
}
