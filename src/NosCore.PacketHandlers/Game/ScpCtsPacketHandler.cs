//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.ClientPackets;

namespace NosCore.PacketHandlers.Game
{
    // The client asks for its pet and partner list on its own while playing.
    public sealed class ScpCtsPacketHandler(IPartnerSkillCatalog partnerSkillCatalog)
        : PacketHandler<ScpCtsPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(ScpCtsPacket packet, ClientSession session)
        {
            var character = session.Character;
            await session.SendPacketAsync(character.GenerateScPStc());
            await session.SendPacketsAsync(character.GenerateMateRoster(partnerSkillCatalog));
        }
    }
}
