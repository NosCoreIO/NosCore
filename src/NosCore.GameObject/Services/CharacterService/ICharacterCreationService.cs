//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService
{
    public sealed record CharacterCreationRequest(string? Name, byte Slot, CharacterClassType Class, GenderType Gender,
        HairStyleType HairStyle, HairColorType HairColor);

    public interface ICharacterCreationService
    {
        Task CreateAsync(ClientSession session, CharacterCreationRequest request);

        // The job screen creates the classes beyond Adventurer; a Martial Artist needs a level 80 character
        // on the account unless every class is open on creation, and only one may exist.
        Task CreateFromJobAsync(ClientSession session, CharacterCreationRequest request);
    }
}
