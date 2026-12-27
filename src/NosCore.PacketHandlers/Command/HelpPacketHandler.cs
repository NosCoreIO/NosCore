//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.I18N;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Command
{
    public class HelpPacketHandler(IGameLanguageLocalizer gameLanguageLocalizer) : PacketHandler<HelpPacket>, IWorldPacketHandler
    {
        public override async Task ExecuteAsync(HelpPacket helpPacket, ClientSession session)
        {
            await session.SendPacketAsync(session.Character.GenerateSay(
                gameLanguageLocalizer[LanguageKey.HELP_COMMAND_HEADER, session.Account.Language], SayColorType.Red));
            foreach (var command in CommandCatalog.AvailableTo(session.Account.Authority))
            {
                await session.SendPacketAsync(session.Character.GenerateSay(command.Help, SayColorType.Green));
            }
        }
    }
}
