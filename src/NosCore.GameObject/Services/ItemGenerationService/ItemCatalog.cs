//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Mapping;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.ItemGenerationService.Item;

namespace NosCore.GameObject.Services.ItemGenerationService
{
    public sealed class ItemCatalog : IItemCatalog, ISingletonService
    {
        private readonly FrozenDictionary<short, Item.Item> _items;
        private readonly IReadOnlyDictionary<ItemEffectType, IReadOnlyList<ItemDto>> _byEffect;
        private readonly IReadOnlyDictionary<MaterialType, short> _materials;

        public ItemCatalog(List<ItemDto> items)
        {
            _items = items.GroupBy(i => i.VNum).ToFrozenDictionary(g => g.Key, g => ToItem(g.First()));
            _byEffect = _items.Values
                .Where(i => i.Effect != ItemEffectType.NoEffect)
                .GroupBy(i => i.Effect)
                .ToFrozenDictionary(g => g.Key, g => (IReadOnlyList<ItemDto>)g.OrderBy(i => i.VNum).ToArray());
            _materials = _items.Values
                .Where(i => i.Material != MaterialType.None)
                .GroupBy(i => i.Material)
                .ToDictionary(g => g.Key, g => g.Min(i => i.VNum));
        }

        private static Item.Item ToItem(ItemDto dto) => GameObjectMapper.ToItem(dto);

        public Item.Item? GetItem(short vnum) => _items.GetValueOrDefault(vnum);

        public ItemDto? GetItemWithEffect(ItemEffectType effect) => GetItemsWithEffect(effect).FirstOrDefault();

        public IReadOnlyList<ItemDto> GetItemsWithEffect(ItemEffectType effect) =>
            _byEffect.TryGetValue(effect, out var items) ? items : [];

        public short GetMaterialVNum(MaterialType material) => _materials.GetValueOrDefault(material);

        // The looks of a class's cards are numbered in the order the cards came out; an event copy shares its card's look.
        public int GetSpecialistNumber(ItemDto card) => BitOperations.IsPow2(card.Class)
            ? _items.Values
                .Where(i => i.EquipmentSlot == EquipmentType.Sp && i.Class == card.Class && i.Morph <= card.Morph)
                .Select(i => i.Morph)
                .Distinct()
                .Count()
            : 0;

        public ItemDto? GetPartnerStarterGear(EquipmentType slot, AttackType attackType) =>
            GetPartnerGear(slot, attackType, false);

        public Item.Item? GetPartnerGear(ItemDto gear) =>
            GetPartnerGear(gear.EquipmentSlot == EquipmentType.Armor ? EquipmentType.Armor : EquipmentType.MainWeapon, gear.AttackType, gear.IsHeroic);

        private Item.Item? GetPartnerGear(EquipmentType slot, AttackType attackType, bool isHeroic) =>
            _items.Values
                .Where(i => i.IsPartnerGear() && i.EquipmentSlot == slot && i.AttackType == attackType && i.IsHeroic == isHeroic)
                .MinBy(i => i.VNum);
    }
}
