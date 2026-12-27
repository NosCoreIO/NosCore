//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.Data.Enumerations.Character;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.MateService
{
    public interface IMateService
    {
        Task<List<Mate>> LoadAsync(long characterId, Inventory ownerInventory, int familyHpPercent = 0);

        Task<bool> SaveAsync(long characterId, IEnumerable<Mate> mates);

        // A mate that is new to its owner; the owner's next save stores it.
        Mate Adopt(MateDto row, NpcMonsterDto npcMonster, IEnumerable<Mate> existing, Inventory ownerInventory, int familyHpPercent = 0);

        Task<bool> ReleaseAsync(PlayerComponentBundle owner, Mate mate);

        // A new mate of the monster, joining the team beside the owner when no mate of its kind is in it.
        Task<bool> GiveAsync(PlayerComponentBundle owner, short vnum, MateType mateType, byte level);
    }
}
