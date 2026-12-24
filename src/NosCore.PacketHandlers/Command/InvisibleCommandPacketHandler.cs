//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.CommandPackets;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;


namespace NosCore.PacketHandlers.Command
{
    public class InvisibleCommandPacketHandler(ITeamPresenceService teamPresence)
        : PacketHandler<InvisibleCommandPacket>, IWorldPacketHandler
    {
        public override Task ExecuteAsync(InvisibleCommandPacket changeClassPacket, ClientSession session) =>
            teamPresence.SetHidingAsync(session.Character, session.Character.Invisible ? CamouflageType.Shown : CamouflageType.Hidden);
    }
}
