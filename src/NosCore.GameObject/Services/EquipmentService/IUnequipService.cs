//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.EquipmentService
{
    public interface IUnequipService
    {
        // Moves a worn item back to the equipment pocket.
        Task TakeOffAsync(ClientSession clientSession, EquipmentType slot);
    }
}
