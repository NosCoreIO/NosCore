//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

// The fish log is filled right after the title list.
public sealed class TitleStep : IWorldEntryStep
{
    public int Order => 2000;

    public async Task SendAsync(ClientSession session)
    {
        await session.SendPacketAsync(session.Character.GenerateTitle());
        await session.SendPacketAsync(session.Character.GenerateFishLog());
    }
}
