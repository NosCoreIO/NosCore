//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.CharacterService
{
    public interface IClassChangeService
    {
        Task ChangeClassAsync(ClientSession session, CharacterClassType classType);
    }
}
