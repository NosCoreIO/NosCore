//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.ClientPackets.Battle;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Battle
{
    public class UseAoeSkillPacketHandler(ISkillUseService skillUseService) : PacketHandler<UseAoeSkillPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(UseAoeSkillPacket packet, ClientSession clientSession) =>
            skillUseService.UseAtAsync(clientSession, packet);
    }
}
