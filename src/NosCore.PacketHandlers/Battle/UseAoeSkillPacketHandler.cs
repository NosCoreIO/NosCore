//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.UI;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Battle
{
    public class UseAoeSkillPacketHandler(ISkillUseService skillUseService) : PacketHandler<UseAoeSkillPacket>, IWorldPacketHandler,
        IClientWaits<UseAoeSkillPacket>
    {
        public override Task ExecuteAsync(UseAoeSkillPacket packet, ClientSession clientSession) =>
            skillUseService.UseAtAsync(clientSession, packet);

        public bool LetsGo(IPacket answer) => answer is CtPacket or SuPacket or BsPacket or CancelPacket or DelayPacket;

        public IPacket Release(UseAoeSkillPacket request) => new CancelPacket { Type = CancelPacketType.CancelCast, TargetId = request.CastId };
    }
}
