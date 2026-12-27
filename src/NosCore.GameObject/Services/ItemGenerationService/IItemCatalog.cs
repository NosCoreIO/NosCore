//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.ItemGenerationService
{
    public interface IItemCatalog
    {
        // One shared definition per vnum; every instance of the item points at it.
        Item.Item? GetItem(short vnum);

        // For an effect only one item carries, such as gold or the savings book.
        ItemDto? GetItemWithEffect(ItemEffectType effect);

        IReadOnlyList<ItemDto> GetItemsWithEffect(ItemEffectType effect);

        // 0 when no item is that material, so a cost in it can never be paid.
        short GetMaterialVNum(MaterialType material);

        // The first card of a class is 1; 0 for a card several classes share.
        int GetSpecialistNumber(ItemDto card);

        // The plain weapon or armour partners of that attack type start with.
        ItemDto? GetPartnerStarterGear(EquipmentType slot, AttackType attackType);

        // The partner's piece a player's weapon or armour turns into: melee stays melee and champion gear stays champion gear.
        Item.Item? GetPartnerGear(ItemDto gear);
    }
}
