//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.ClientPackets.Families;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Family
{
    public class FrankCtsPacketHandler(IFamilyRankingService familyRankingService)
        : PacketHandler<FrankCtsPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(FrankCtsPacket packet, ClientSession session) =>
            await session.SendPacketAsync((await familyRankingService.GetRankingAsync(packet.Type)).GenerateFrank(packet.Type));
    }
}
