//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.CommandPackets;
using NosCore.GameObject.Services.PlayerRefreshService;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Networking;

namespace NosCore.PacketHandlers.Command
{
    public class SetHeroXpPacketHandler(IPlayerRefreshService playerRefresh)
        : PacketHandler<SetHeroXpPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(SetHeroXpPacket packet, ClientSession session)
        {
            session.Character.HeroLevelXp = packet.HeroXp < 0 ? 0 : packet.HeroXp;
            return playerRefresh.ShowAsync(session.Character, PlayerChange.Experience);
        }
    }
}
