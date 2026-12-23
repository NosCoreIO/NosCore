//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.RaidService;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Raid
{
    public class RlPacketHandler(IRaidBoardService raidBoard) : PacketHandler<RlPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(RlPacket packet, ClientSession session)
        {
            return (packet.Type ?? RlPacketType.Normal) switch
            {
                RlPacketType.Normal => raidBoard.ShowAsync(session),
                RlPacketType.WantToRegister => raidBoard.ListAsync(session),
                RlPacketType.WantToUnregister => raidBoard.UnlistAsync(session),
                RlPacketType.MemberAndAlreadyInList when packet.CharacterName != null =>
                    raidBoard.JoinListedAsync(session, packet.CharacterName),
                _ => Task.CompletedTask
            };
        }
    }
}
