//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ServerPackets.Player;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class NoticeBoardStep(IOptions<WorldConfiguration> worldConfiguration) : IWorldEntryStep
{
    public int Order => 500;

    public Task SendAsync(ClientSession session) => session.SendPacketsAsync(worldConfiguration.Value.NoticeBoard
        .Select((line, index) => new BnPacket { BnNumber = (byte)index, Message = line }));
}
