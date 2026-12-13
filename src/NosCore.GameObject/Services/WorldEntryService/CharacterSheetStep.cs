//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class CharacterSheetStep : IWorldEntryStep
{
    public int Order => 200;

    public async Task SendAsync(ClientSession session)
    {
        await session.SendPacketAsync(session.Character.GenerateFd());
        await session.SendPacketAsync(session.Character.GenerateStat());
    }
}
