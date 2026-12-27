//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.DataAttributes;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Miniland;
using NosCore.Database.Entities.Base;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NosCore.Database.Entities
{
    [StaticMetaData(LoadedMessage = LogLanguageKey.ITEMS_LOADED)]
    public class Item : IStaticEntity
    {
        public Item()
        {
            Drop = new HashSet<Drop>();
            Recipe = new HashSet<Recipe>();
            ScrollRecipe = new HashSet<Recipe>();
            RollGeneratedItem = new HashSet<RollGeneratedItem>();
            RollGeneratedItem2 = new HashSet<RollGeneratedItem>();
            RecipeItem = new HashSet<RecipeItem>();
            NpcExchange = new HashSet<NpcExchange>();
            NpcExchangeMaterial = new HashSet<NpcExchangeMaterial>();
            UpgradeCostMaterial = new HashSet<UpgradeCostMaterial>();
            ShopItem = new HashSet<ShopItem>();
            BCards = new HashSet<BCard>();
            ItemInstances = new HashSet<ItemInstance>();
        }

        public byte BasicUpgrade { get; set; }
        public bool Flag1 { get; set; }
        public bool Flag2 { get; set; }
        public bool Flag3 { get; set; }
        public bool Flag4 { get; set; }
        public bool RequireBinding { get; set; }
        public bool Flag6 { get; set; }
        public bool Flag7 { get; set; }
        public bool Flag8 { get; set; }

        public byte CellonLvl { get; set; }

        public byte Class { get; set; }

        public short CloseDefence { get; set; }

        public byte Color { get; set; }

        public short Concentrate { get; set; }

        public byte CriticalLuckRate { get; set; }

        public short CriticalRate { get; set; }

        public short DamageMaximum { get; set; }

        public short DamageMinimum { get; set; }

        public byte DarkElement { get; set; }

        public short DarkResistance { get; set; }

        public short DefenceDodge { get; set; }

        public short DistanceDefence { get; set; }

        public short DistanceDefenceDodge { get; set; }

        public virtual ICollection<Drop> Drop { get; set; }

        public ItemEffectType Effect { get; set; }

        public int EffectValue { get; set; }

        public MaterialType Material { get; set; }

        // The stone a specialist card is perfected with.
        public MaterialType PerfectionMaterial { get; set; }

        public ElementType Element { get; set; }

        public short ElementRate { get; set; }

        public EquipmentType EquipmentSlot { get; set; }

        public byte FireElement { get; set; }

        public short FireResistance { get; set; }

        public byte Height { get; set; }

        public short HitRate { get; set; }

        public short Hp { get; set; }

        // Fills the bar instead of adding Hp; a potion that does so is refused on PvP and Act 4 maps.
        public bool RestoresAllHp { get; set; }

        public bool RestoresAllMp { get; set; }

        // HP and MP restored on use, in percent of the maximum.
        public byte RestoresPercent { get; set; }

        // Negative effects up to this card level end on use; 0 for none.
        public byte RemovesDebuffsUpToLevel { get; set; }

        // Cells around the user within which the item restores EffectValue HP to every NPC; 0 for none.
        public byte HealsNpcsWithin { get; set; }

        public short HpRegeneration { get; set; }

        public bool IsMinilandActionable { get; set; }

        public bool IsColored { get; set; }

        public bool IsConsumable { get; set; }

        public bool IsDroppable { get; set; }

        public bool IsHeroic { get; set; }

        // Only works on equipment bound to its user's character.
        public bool OnlyForBoundItems { get; set; }

        // A bet with it gives champion gear new shell options instead of keeping the ones it has.
        public bool RollsShellOptions { get; set; }

        public bool OnlyInTalentArena { get; set; }

        public bool Flag9 { get; set; }

        public bool IsWarehouse { get; set; }

        // Kept in the raid inventory rather than in the pocket Type names.
        public bool IsRaidItem { get; set; }

        // A raid seal that opens the hardcore version of the raid its EffectValue names.
        public bool IsHardcoreRaidSeal { get; set; }

        // On a hidden time-space stone, the map whose energy field the stone rises on.
        public short HiddenTimeSpaceMapId { get; set; }

        // On an item that stands for any shell in a recipe, the rarities it accepts.
        public byte AnyShellMinimumRarity { get; set; }

        public byte AnyShellMaximumRarity { get; set; }

        public bool IsSoldable { get; set; }

        public bool IsTradable { get; set; }

        public virtual ICollection<BCard> BCards { get; set; }

        public virtual ICollection<ItemInstance> ItemInstances { get; set; }

        public byte ItemSubType { get; set; }

        public ItemType ItemType { get; set; }

        public long ItemValidTime { get; set; }

        public byte LevelJobMinimum { get; set; }

        public byte LevelMinimum { get; set; }

        // 0 when the item has no ceiling.
        public byte LevelMaximum { get; set; }

        public byte LightElement { get; set; }

        public short LightResistance { get; set; }

        public short MagicDefence { get; set; }

        public virtual ICollection<RollGeneratedItem> RollGeneratedItem { get; set; }

        public virtual ICollection<RollGeneratedItem> RollGeneratedItem2 { get; set; }

        public byte MaxCellon { get; set; }

        public byte MaxCellonLvl { get; set; }

        public short MaxElementRate { get; set; }

        public byte MaximumAmmo { get; set; }

        public short AmmunitionVNum { get; set; }

        public int MinilandObjectPoint { get; set; }

        public short MoreHp { get; set; }

        public short MoreMp { get; set; }

        public short Morph { get; set; }

        public short SecondMorph { get; set; }

        // Replayed on the wearer every few seconds while the amulet is worn.
        public short WornEffect { get; set; }

        // The effect is the Swordsman's, and the next two are the Archer's and the Magician's.
        public bool WornEffectFollowsClass { get; set; }

        public short Mp { get; set; }

        public byte PartnerSkillSet { get; set; }

        public AttackType AttackType { get; set; }

        public short MpRegeneration { get; set; }

        [Required]
        [MaxLength(255)]
        [I18NString(typeof(I18NItem))]
        public required string Name { get; set; }

        public long Price { get; set; }

        public short PvpDefence { get; set; }

        public ShellType? ShellType { get; set; }

        public MinigameType? MinigameType { get; set; }

        public byte PvpStrength { get; set; }

        public virtual ICollection<Recipe> Recipe { get; set; }

        public virtual ICollection<RecipeItem> RecipeItem { get; set; }

        public virtual ICollection<Recipe> ScrollRecipe { get; set; }

        public virtual ICollection<NpcExchange> NpcExchange { get; set; }

        public virtual ICollection<NpcExchangeMaterial> NpcExchangeMaterial { get; set; }

        public virtual ICollection<UpgradeCostMaterial> UpgradeCostMaterial { get; set; }

        public short ReduceOposantResistance { get; set; }

        public byte ReputationMinimum { get; set; }

        public long ReputPrice { get; set; }

        public ElementType SecondaryElement { get; set; }

        public byte Sex { get; set; }

        public virtual ICollection<ShopItem> ShopItem { get; set; }

        public byte Speed { get; set; }

        // A mount scroll that disappears once its rider is mounted.
        public bool ConsumedOnMount { get; set; }

        // A mount whose rider earns no experience from kills while in a party.
        public bool NoPartyExperienceWhileRidden { get; set; }

        // Negative on a mount its booster slows down.
        public short SpeedBoost { get; set; }

        // In seconds.
        public byte SpeedBoostDuration { get; set; }

        // HP and MP restored per character level.
        public byte SpeedBoostRestoresPerLevel { get; set; }

        // HP alone restored per character level.
        public byte SpeedBoostRestoresHpPerLevel { get; set; }

        public byte SpeedBoostRemovesDebuffsUpToLevel { get; set; }

        public bool SpeedBoostTeleportsRandomly { get; set; }

        public byte SpeedBoostDashCells { get; set; }

        public short SpeedBoostTeleportEffect { get; set; }

        // In percent, for as long as the boost lasts.
        public byte SpeedBoostDodgeChance { get; set; }

        // Card given when the booster is used; 0 for none.
        public short SpeedBoostStartCardId { get; set; }

        // Card given when the boost runs out; 0 for none.
        public short SpeedBoostEndCardId { get; set; }

        // An empty pet bead that only takes a pet at the top star rating, where a plain one refuses it.
        public bool HoldsOnlyTopStarPets { get; set; }

        // Gloves or shoes whose resistances only combine with those of a second one of the same item.
        public bool CombinesOnlyWithItself { get; set; }

        // Sound played around the user when a PlayEffect item goes off; 0 for none.
        public short UseSound { get; set; }

        public byte SpType { get; set; }

        // The time-space a specialist card lent for one run transforms in; null for a card that transforms anywhere.
        public short? TransformsOnlyInTimeSpace { get; set; }

        public SpecialistUpgradeMaterial SpecialistUpgradeMaterial { get; set; }

        // The name shown above a partner transformed with this card; 0 for none.
        public Game18NConstString PartnerSpecialistName { get; set; }

        public NoscorePocketType Type { get; set; }

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public short VNum { get; set; }

        public short WaitDelay { get; set; }

        public byte WaterElement { get; set; }

        public short WaterResistance { get; set; }

        public byte Width { get; set; }
    }
}
