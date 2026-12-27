//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.FamilyService
{
    // How a family starts and ends; what happens in between is IFamilyManagementService's.
    public interface IFamilyFoundationService
    {
        Task OfferCreationAsync(ClientSession session);

        Task CreateAsync(ClientSession session, string? name);

        Task OfferDisbandAsync(ClientSession session);

        Task DisbandAsync(ClientSession session);
    }
}
