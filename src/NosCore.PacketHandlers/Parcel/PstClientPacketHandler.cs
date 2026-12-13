//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MailService;
using NosCore.Packets.ClientPackets.Parcel;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Parcel
{
    public class PstClientPacketHandler(INoteService noteService) : PacketHandler<PstClientPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(PstClientPacket pstClientPacket, ClientSession clientSession) =>
            pstClientPacket.ActionType switch
            {
                PostActionType.Read => noteService.ReadAsync(clientSession, pstClientPacket.Type, pstClientPacket.Id),
                PostActionType.Delete => noteService.DeleteAsync(clientSession, pstClientPacket.Type, pstClientPacket.Id),
                PostActionType.Send => noteService.SendAsync(clientSession, pstClientPacket.ReceiverName, pstClientPacket.Title, pstClientPacket.Text),
                _ => Task.CompletedTask
            };
    }
}
