//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.SkillPointService;
using NosCore.Data.Enumerations;
using NosCore.GameObject.Services.InventoryService;
using NosCore.Packets.Enumerations;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.SkillService;

namespace NosCore.GameObject.Ecs.Extensions;

public static class PlayerBundleExtensions
{
    public const short WornEffectInterval = 5000;

    // The worn amulet's effect replays on its wearer for as long as it stays on.
    public static void RefreshWornEffect(this PlayerComponentBundle player) =>
        player.Effect = player.Inventory.LoadBySlotAndType((short)EquipmentType.Amulet, NoscorePocketType.Wear)
            ?.ItemInstance.Item.WornEffect ?? 0;

    // An emptied stack is gone from the inventory, and the client then needs the slot cleared.
    public static Task UseUpOneAsync(this PlayerComponentBundle player, IInventoryService inventoryService, InventoryItemInstance item)
    {
        var left = inventoryService.RemoveItemAmountFromInventory(player, 1, item.ItemInstanceId);
        return player.SendPacketAsync(left.GeneratePocketChange(item.Type.ToPocketType(), item.Slot));
    }

    // Passives, specialist card skills and the skills given at creation are free.
    public static int RemainingSkillPoints(this PlayerComponentBundle characterEntity, ISkillPointService skillPointService)
        => skillPointService.GetSkillPoints(characterEntity.Class, characterEntity.JobLevel)
           - characterEntity.WithheldSkillPoints
           - characterEntity.Skills.Values
               .Where(s => s.Skill != null && !s.IsStarterSkill && !s.Skill.IsPassive() && !s.Skill.IsSpecialist())
               .Sum(s => s.Skill.CpCost);
}
