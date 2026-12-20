//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterService.Parts;

// One piece of a character that is stored apart from its row. Parts load by ascending Order:
// those below zero before max HP/MP are worked out, the others after. They save in the same
// order, inside one transaction.
public interface ICharacterPart
{
    int Order { get; }

    Task LoadAsync(PlayerComponentBundle player);

    // Throws CharacterSaveException when a write fails, which rolls the whole save back.
    Task SaveAsync(PlayerComponentBundle player);
}
