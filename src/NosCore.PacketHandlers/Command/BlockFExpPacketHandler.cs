//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Core.I18N;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Services.PenaltyService;

namespace NosCore.PacketHandlers.Command
{
    public class BlockFExpPacketHandler(IPenaltyService penaltyService, IGameLanguageLocalizer gameLanguageLocalizer, IClock clock)
        : TimedPenaltyHandler<BlockFExpPacket>(penaltyService, gameLanguageLocalizer, clock, PenaltyType.BlockFExp);
}
