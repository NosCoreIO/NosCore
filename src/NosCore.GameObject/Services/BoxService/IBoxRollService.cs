//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using NosCore.Data.Dto;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.BoxService
{
    public interface IBoxRollService
    {
        // One of the sets the box holds, picked by weight; a class box prefers the sets its opener can use.
        // Null when the box holds nothing. Nothing is drawn while one of the sets would not fit in the bag, so that
        // a refusal cannot be used to draw again.
        Task<BoxRoll?> RollAsync(IItemInstance box, PlayerComponentBundle opener);
    }

    public sealed record BoxRoll(IReadOnlyList<RollGeneratedItemDto> Rows, IReadOnlyList<IItemInstance> Items)
    {
        public static readonly BoxRoll NoRoom = new([], []);
    }
}
