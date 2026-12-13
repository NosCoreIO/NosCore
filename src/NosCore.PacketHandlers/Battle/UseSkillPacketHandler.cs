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
    public class UseSkillPacketHandler(ISkillUseService skillUseService) : PacketHandler<UseSkillPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(UseSkillPacket packet, ClientSession clientSession) =>
            skillUseService.UseAsync(clientSession, packet);
    }
}
