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
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Services.SkillService;

namespace NosCore.GameObject.Ecs.Extensions;

public static class PlayerBundleExtensions
{
    public const short WornEffectInterval = 5000;

    // The worn amulet's effect replays on its wearer for as long as it stays on.
    public static void RefreshWornEffect(this PlayerComponentBundle player)
    {
        var amulet = player.Inventory.LoadBySlotAndType((short)EquipmentType.Amulet, NoscorePocketType.Wear)?.ItemInstance.Item;
        player.Effect = (short)((amulet?.WornEffect ?? 0) + (amulet?.WornEffectFollowsClass == true ? player.ClassEffectOffset() : 0));
    }

    // Martial Artists have no effect of their own and are seen with any of the three, each keeping theirs.
    private static int ClassEffectOffset(this PlayerComponentBundle player) => player.Class switch
    {
        CharacterClassType.Archer => 1,
        CharacterClassType.Mage => 2,
        CharacterClassType.MartialArtist => (int)(player.CharacterId % 3),
        _ => 0,
    };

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
