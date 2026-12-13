//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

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
            item.BoundCharacterId != null && item.Item.ItemType is not (ItemType.Weapon or ItemType.Armor);

        // A timed item whose usage time has started counting down stays with the one who started it.
        public static bool IsActivated(this IItemInstance item) => item.ItemDeleteTime != null;

        public static bool CanChangeHands(this IItemInstance item) =>
            item.Item.IsTradable && !item.IsBound() && !item.IsActivated();
    }
}
