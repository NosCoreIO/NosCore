//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.CommandPackets;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Networking;

namespace NosCore.PacketHandlers.Command
{
    public class SetJobLevelXpPacketHandler(ILevelService levelService)
        : PacketHandler<SetJobLevelXpPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(SetJobLevelXpPacket packet, ClientSession session)
        {
            session.Character.JobLevelXp = packet.JobLevelXp < 0 ? 0 : packet.JobLevelXp;
            return session.SendPacketAsync(levelService.GenerateLev(session.Character));
        }
    }
}
