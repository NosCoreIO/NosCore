//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Character;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MateService.MateItems;

// One kind of item that a player uses on one of their pets or partners.
public interface IMateItem
{
    // The mates it works on, or null when either will do.
    MateType? WorksOn { get; }

    bool Is(Item item);

    // True when the item is used up.
    Task<bool> UseAsync(PlayerComponentBundle owner, Mate mate, Item item);

    // For an item used on something else than what it works on.
    Task RefuseTargetAsync(PlayerComponentBundle owner) => Task.CompletedTask;
}
