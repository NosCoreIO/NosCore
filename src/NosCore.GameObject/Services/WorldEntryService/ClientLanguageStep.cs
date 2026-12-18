//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class ClientLanguageStep(IOptions<WorldConfiguration> worldConfiguration) : IWorldEntryStep
{
    public int Order => 900;

    public Task SendAsync(ClientSession session) => session.SendPacketAsync(new TwkPacket(session.Account.Name, session.Character.Name)
    {
        VisualId = session.Character.VisualId,
        ServerId = worldConfiguration.Value.ServerId,
        AccountName = session.Account.Name,
        ClientLanguage = session.Account.Language,
        ServerLanguage = worldConfiguration.Value.Language
    });
}
