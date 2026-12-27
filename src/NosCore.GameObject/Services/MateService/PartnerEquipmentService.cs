//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.InventoryService;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.MateService
{
    public sealed class PartnerEquipmentService(IInventoryMoveService inventoryMoves, IPartnerSpecialistService partnerSpecialistService,
            IPartnerSkillCatalog partnerSkillCatalog, IClock clock, ICardCatalog cardCatalog)
        : IPartnerEquipmentService, ISingletonService
    {
        private const byte PartnerSpecialistSubType = 4;

        public async Task WearAsync(PlayerComponentBundle character, NoscorePocketType from, short slot, byte partnerSlot)
        {
            var mate = FindPartner(character, partnerSlot);
            var pocket = mate?.EquipmentPocket;
            var inventoryItem = character.Inventory.LoadBySlotAndType(slot, from);
            if (mate == null || pocket == null || inventoryItem?.ItemInstance?.Item == null)
            {
                return;
            }

            var item = inventoryItem.ItemInstance.Item;
            if (WearRefusal(character, mate, item, (inventoryItem.ItemInstance as WearableInstance)?.ValuesItem ?? item) is { } refusal)
            {
                await character.SendPacketsAsync(character.GenerateRefusal(refusal));
                return;
            }

            inventoryMoves.MoveInPocket(character, slot, from, pocket.Value,
                (short)item.EquipmentSlot, true);
            mate.TakeGearEffects(character.Inventory, cardCatalog);
            if (item.EquipmentSlot == EquipmentType.Sp)
            {
                await partnerSpecialistService.UntransformAsync(character, mate);
            }

            var swapped = character.Inventory.LoadBySlotAndType(slot, from);
            await character.SendPacketAsync(swapped.GeneratePocketChange((PocketType)from, slot));
            await character.SendPacketAsync(mate.GenerateScn(character.Inventory, partnerSkillCatalog));
        }

        public async Task RemoveAsync(PlayerComponentBundle character, EquipmentType slot, byte partnerSlot)
        {
            var mate = FindPartner(character, partnerSlot);
            var pocket = mate?.EquipmentPocket;
            if (mate == null || pocket == null
                || character.Inventory.LoadBySlotAndType(slot, pocket.Value) == null)
            {
                return;
            }

            if (slot == EquipmentType.Sp && character.IsInCombat(clock.GetCurrentInstant()))
            {
                await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow,
                    Game18NConstString.SpecialistParterCardCannotBeChangedWhileCombact));
                return;
            }

            var removed = inventoryMoves.MoveInPocket(character, (short)slot, pocket.Value, NoscorePocketType.Equipment);
            if (removed == null)
            {
                await character.SendPacketAsync(I18NPackets.Msgi(MessageType.Default, Game18NConstString.NotEnoughSpace));
                return;
            }

            mate.TakeGearEffects(character.Inventory, cardCatalog);
            if (slot == EquipmentType.Sp)
            {
                await partnerSpecialistService.UntransformAsync(character, mate);
            }

            await character.SendPacketAsync(removed.GeneratePocketChange(PocketType.Equipment, removed.Slot));
            await character.SendPacketAsync(mate.GenerateScn(character.Inventory, partnerSkillCatalog));
        }

        private Game18NConstString? WearRefusal(PlayerComponentBundle character, Mate mate, ItemDto item, ItemDto values)
        {
            if (!CanWear(item) || !FitsAttackType(item, mate))
            {
                return Game18NConstString.PartnerCanNotUseThatEquipment;
            }

            // A partner has no champion level of its own, so champion gear goes by its owner's.
            if (values.LevelMinimum > (item.IsHeroic ? character.HeroLevel : mate.Level))
            {
                return Game18NConstString.PartnerLevelInsufficient;
            }

            if (item.EquipmentSlot != EquipmentType.Sp)
            {
                return null;
            }

            if (!mate.IsTeamMember)
            {
                return Game18NConstString.SpecialistCardEquippedOnlyIfParterAccompanyingPlayer;
            }

            return character.IsInCombat(clock.GetCurrentInstant())
                ? Game18NConstString.SpecialistParterCardCannotBeChangedWhileCombact
                : null;
        }

        private static Mate? FindPartner(PlayerComponentBundle character, byte partnerSlot) =>
            partnerSlot == 0
                ? null
                : character.Mates.Values.FirstOrDefault(s => s.MateType == MateType.Partner && s.PetSlot == partnerSlot - 1);

        private static bool FitsAttackType(ItemDto item, Mate mate) =>
            item.EquipmentSlot is not (EquipmentType.Sp or EquipmentType.MainWeapon or EquipmentType.Armor)
            || item.AttackType == (AttackType)mate.NpcMonster.AttackClass;

        private static bool CanWear(ItemDto item) => item.EquipmentSlot switch
        {
            EquipmentType.Sp => item.ItemType == ItemType.Specialist && item.ItemSubType == PartnerSpecialistSubType,
            EquipmentType.MainWeapon or EquipmentType.Armor => item.IsPartnerGear(),
            EquipmentType.Gloves or EquipmentType.Boots => true,
            _ => false
        };
    }
}
