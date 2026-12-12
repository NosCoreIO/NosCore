//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.GroupService;
using NosCore.Packets.ClientPackets.Commands;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Group
{
    public class GroupInvitePacketHandler(ISessionRegistry sessionRegistry, IGroupInviteService groupInviteService)
        : PacketHandler<GroupInvitePacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(GroupInvitePacket packet, ClientSession session)
        {
            if (!sessionRegistry.TryGetCharacter(s => s.Name == packet.CharacterName, out var target))
            {
                await session.SendPacketAsync(new InfoiPacket
                {
                    Message = Game18NConstString.UnknownCharacter
                });
                return;
            }

            // The invitation itself is refused while trading, though the command is not.
            if (!session.Character.InExchangeOrShop)
            {
                await groupInviteService.InviteAsync(session.Character, target);
            }
        }
    }
}
