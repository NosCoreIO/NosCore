//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class ExpiredItemStep(IExpiredItemService expiredItemService) : IWorldEntryStep
{
    public int Order => 2300;

    public Task SendAsync(ClientSession session) => expiredItemService.RemoveExpiredAsync(session.Character);
}
