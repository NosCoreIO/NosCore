//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.WarehouseService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class CarriedStorageStep(IPersonalWarehouseService warehouseService) : IWorldEntryStep
{
    public int Order => 400;

    public Task SendAsync(ClientSession session) => warehouseService.SendCarriedStoragesAsync(session);
}
