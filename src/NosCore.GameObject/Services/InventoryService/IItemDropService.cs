//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.InventoryService
{
    public interface IItemDropService
    {
        // Puts part of a stack down on the map for anyone to take.
        Task PutAsync(ClientSession clientSession, PocketType pocketType, byte slot, short amount);

        // Puts part of a stack down next to the character, or nothing when every cell around is blocked.
        Task<MapItemComponentBundle?> PutItemAsync(ClientSession session, InventoryItemInstance source, short amount);
    }
}
