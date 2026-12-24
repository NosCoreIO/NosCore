//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.CommandPackets;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NodaTime;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;


namespace NosCore.PacketHandlers.Command
{
    public class InvisibleCommandPacketHandler(IClock clock, IPartnerSkillCatalog partnerSkillCatalog)
        : PacketHandler<InvisibleCommandPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(InvisibleCommandPacket changeClassPacket, ClientSession session) =>
            session.Character.SetHidingAsync(session.Character.Invisible ? CamouflageType.Shown : CamouflageType.Hidden, clock.GetCurrentInstant(), partnerSkillCatalog);
    }
}
