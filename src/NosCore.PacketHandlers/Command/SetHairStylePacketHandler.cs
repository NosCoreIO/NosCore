//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.CommandPackets;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.PlayerRefreshService;
using NosCore.Packets.Enumerations;

namespace NosCore.PacketHandlers.Command
{
    public class SetHairStylePacketHandler(IPlayerRefreshService playerRefresh) : PacketHandler<SetHairStylePacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(SetHairStylePacket packet, ClientSession session)
        {
            var character = session.Character;
            character.HairStyle = (HairStyleType)packet.Style;

            await playerRefresh.ShowAsync(character, PlayerChange.Hair);
        }
    }
}
