//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.UpgradeService;

public interface IUpgradeAnnouncementService
{
    // Tells every player that the item has just been upgraded to its current level.
    Task AnnounceAsync(ClientSession session, IItemInstance item, byte upgrade);
}
