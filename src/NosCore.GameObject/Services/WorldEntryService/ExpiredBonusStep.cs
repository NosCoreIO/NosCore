//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

// Before anything reads the bonuses: another of the same kind used at once would add its days to a spent one.
public sealed class ExpiredBonusStep(IExpiredBonusService expiredBonusService) : IWorldEntryStep
{
    public int Order => 250;

    public Task SendAsync(ClientSession session) => expiredBonusService.RemoveExpiredAsync(session.Character);
}
