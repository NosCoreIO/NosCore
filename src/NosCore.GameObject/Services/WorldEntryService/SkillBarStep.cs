//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.SkillService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class SkillBarStep : IWorldEntryStep
{
    public int Order => 1600;

    public async Task SendAsync(ClientSession session)
    {
        await session.SendPacketAsync(session.Character.GenerateSki(useSpecialist: false));
        await session.SendPacketsAsync(session.Character.GenerateQuicklist());
    }
}
