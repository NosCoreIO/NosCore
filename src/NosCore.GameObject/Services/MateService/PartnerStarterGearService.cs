//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.MateStatService;
using NosCore.Algorithm.MonsterStatService;
using NosCore.Algorithm.PartnerStatService;
using NosCore.Data.Enumerations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.MateService;

public sealed class PartnerStarterGearService(IItemCatalog itemCatalog, IItemGenerationService itemGeneration,
    IInventoryService inventory, IPartnerStatService partnerStatService) : IPartnerStarterGearService, ISingletonService
{
    public void Dress(PlayerComponentBundle owner, Mate partner)
    {
        if (partner.EquipmentPocket is not { } pocket)
        {
            return;
        }

        var kind = partner.NpcMonster;
        Wear(EquipmentType.MainWeapon, weapon => AddWeaponWorth(weapon, kind));
        Wear(EquipmentType.Armor, armour => AddArmourWorth(armour, kind));

        void Wear(EquipmentType slot, System.Action<WearableInstance> addWorth)
        {
            if (itemCatalog.GetPartnerStarterGear(slot, (AttackType)kind.AttackClass) is { } item
                && itemGeneration.Create(item.VNum) is WearableInstance piece)
            {
                addWorth(piece);
                inventory.AddItemToPocket(owner, InventoryItemInstance.Create(piece, owner.CharacterId), pocket, (short)slot);
            }
        }
    }

    // The item rows carry no stats: the pieces are worth what the monster entry has above a bare partner of its
    // level, and keep that worth as the partner grows.
    private void AddWeaponWorth(WearableInstance weapon, NpcMonsterDto kind)
    {
        var attackClass = (MonsterAttackClass)kind.AttackClass;
        var bareDamage = partnerStatService.GetDamage(kind.Race, kind.Level, attackClass, default);
        weapon.DamageMinimum = (short)(kind.DamageMinimum - bareDamage);
        weapon.DamageMaximum = (short)(kind.DamageMaximum - bareDamage);
        weapon.HitRate = (short)(kind.Concentrate - partnerStatService.GetHitRate(kind.Race, kind.Level, attackClass, default));
        weapon.CriticalLuckRate = kind.CriticalChance;
        weapon.CriticalRate = kind.CriticalRate;
    }

    private void AddArmourWorth(WearableInstance armour, NpcMonsterDto kind)
    {
        var dodge = (short)(kind.DefenceDodge - partnerStatService.GetDodge(kind.Race, kind.Level, default));
        armour.CloseDefence = (short)(kind.CloseDefence - partnerStatService.GetCloseDefence(kind.Race, kind.Level, default));
        armour.DistanceDefence = (short)(kind.DistanceDefence - partnerStatService.GetDistanceDefence(kind.Race, kind.Level, default));
        armour.MagicDefence = (short)(kind.MagicDefence - partnerStatService.GetMagicDefence(kind.Race, kind.Level, default));
        armour.DefenceDodge = dodge;
        armour.DistanceDefenceDodge = dodge;
    }
}
