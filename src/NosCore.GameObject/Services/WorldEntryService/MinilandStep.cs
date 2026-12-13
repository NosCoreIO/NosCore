//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MinilandService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class MinilandStep(IMinilandRegistry minilandRegistry) : IWorldEntryStep
{
    public int Order => 800;

    public async Task SendAsync(ClientSession session)
    {
        if (minilandRegistry.GetByCharacterId(session.Character.CharacterId) is { } miniland)
        {
            await session.SendPacketAsync(miniland.GenerateMlinfo());
        }
    }
}
