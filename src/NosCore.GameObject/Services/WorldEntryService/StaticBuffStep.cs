//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class StaticBuffStep(IBuffService buffService) : IWorldEntryStep
{
    public int Order => 2200;

    public Task SendAsync(ClientSession session) => buffService.ShowStaticAsync(session.Character);
}
