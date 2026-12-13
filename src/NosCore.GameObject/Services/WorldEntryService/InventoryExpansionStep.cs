//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Options;
using NosCore.Core.Configuration;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class InventoryExpansionStep(IOptions<WorldConfiguration> worldConfiguration) : IWorldEntryStep
{
    public int Order => 700;

    public Task SendAsync(ClientSession session)
    {
        session.Character.LoadExpensions();
        return session.SendPacketAsync(session.Character.GenerateExts(worldConfiguration));
    }
}
