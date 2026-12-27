//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NodaTime;
using NosCore.Data.Enumerations.Items;

namespace NosCore.GameObject.Services.ItemGenerationService.Item
{
    public static class ItemInstanceExtensions
    {
        // The item others see: a fused costume shows the costume it took its look from.
        public static short LookVNum(this IItemInstance item) =>
            (item as WearableInstance)?.AppearanceVNum ?? item.ItemVNum;

        // A weapon's or an armour's owner only decides who can use its shell options; the piece itself still changes hands.
        public static bool IsBound(this IItemInstance item) =>
            item.BoundCharacterId != null && item.Item.ItemType is not (ItemType.Weapon or ItemType.Armor)
            && !item.HoldsUpgradedFairy();

        // An upgraded fairy only changes hands inside a bead, and stays its first owner's until it is perfumed.
        private static bool HoldsUpgradedFairy(this IItemInstance item) =>
            item is BoxInstance { Upgrade: > 0, Item.Effect: ItemEffectType.Holder } bead
            && (HolderEffectValue)bead.Item.EffectValue == HolderEffectValue.Fairy;

        public static bool IsBoundToAnother(this IItemInstance item, long characterId) =>
            item.BoundCharacterId is { } owner && owner != characterId;

        // A timed item whose usage time has started counting down stays with the one who started it.
        public static bool IsActivated(this IItemInstance item) => item.ItemDeleteTime != null;

        public static void StartUsageTime(this IItemInstance item, Instant now)
        {
            if (item.Item.ItemValidTime > 0)
            {
                item.ItemDeleteTime ??= now.Plus(Duration.FromSeconds(item.Item.ItemValidTime));
            }
        }

        public static bool CanChangeHands(this IItemInstance item) =>
            item.IsTradable() && !item.IsBound() && !item.IsActivated();

        public static bool IsTradable(this IItemInstance item) => item.Allows(i => i.IsTradable);

        public static bool IsSoldable(this IItemInstance item) => item.Allows(i => i.IsSoldable);

        public static bool IsDroppable(this IItemInstance item) => item.Allows(i => i.IsDroppable);

        // A partner's piece may do no more than the player's gear it was made from.
        private static bool Allows(this IItemInstance item, Func<Item, bool> rule) =>
            rule(item.Item) && (item is not WearableInstance { MadeFrom: { } original } || rule(original));
    }
}
