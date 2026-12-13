//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class ConditionStep : IWorldEntryStep
{
    public int Order => 1500;

    public Task SendAsync(ClientSession session) => session.SendPacketAsync(session.Character.GenerateCond());
}
