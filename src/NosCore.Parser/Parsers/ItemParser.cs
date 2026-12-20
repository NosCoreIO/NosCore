//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Miniland;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.Parser.Parsers.Generic;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    public class ItemParser(IDao<ItemDto, short> itemDao, IDao<BCardDto, int> bCardDao, ILoggerFactory loggerFactory, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => ParseAsync(input.Folder);

        private readonly ILogger<ItemParser> _logger = loggerFactory.CreateLogger<ItemParser>();
        private readonly ConditionalWeakTable<Dictionary<string, string[][]>, ItemRow> _rows = new();
        //  VNUM	{VNum}	{Price}
        //	NAME {Name}

        //  INDEX	0	0	0	0	0	0
        //	TYPE	0	0
        //	FLAG	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0
        //	DATA	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0
        //	BUFF	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0
        //	LINEDESC	0
        //{Desc}
        //    END
        //#========================================================
        private readonly string _itemCardDto = $"{Path.DirectorySeparatorChar}Item.dat";

        public FluentParserBuilder<ItemDto> BuildParser(string folder)
        {
            return FluentParserBuilder<ItemDto>.Create(folder + _itemCardDto, "END", 1)
                .Field(x => x.VNum, "VNUM", 0, 2, "Item vnum")
                .Field(x => x.Price, "VNUM", 0, 3, "NPC shop sell price")
                .Field(x => x.ReputPrice, chunk => chunk["FLAG"][0][21] == "1" ? Convert.ToInt64(chunk["VNUM"][0][3]) : 0,
                    source: "FLAG[20] + VNUM[1]", description: "Reputation price when FLAG[20] is set")
                .Field(x => x.NameI18NKey, "NAME", 0, 2, "Localization key (zts##e)")
                .Field(x => x.Type, chunk => ImportType(chunk),
                    source: "DATA[0] + INDEX[0,1]",
                    description: "Pocket type: DATA[0]==1000 && INDEX[1]==4 -> Mount, else legacy INDEX[0] map")
                .Field(x => x.ItemType, chunk => ImportItemType(chunk),
                    source: "INDEX[0,1]", description: "ItemType composite enum, built from the INDEX pocket even for Raid and Mount items")
                .Field(x => x.ItemSubType, "INDEX", 0, 4, "Subtype within item category")
                .Field(x => x.EquipmentSlot, chunk => ImportEquipmentType(chunk),
                    source: "INDEX[3]", description: "Equipment slot")
                .Field(x => x.Morph, chunk => ImportEffect(chunk) is ItemEffectType.ApplySkinPartner or ItemEffectType.SpecialistSkin ? Convert.ToInt16(chunk["DATA"][0][4]) :
                    ImportEquipmentType(chunk) != EquipmentType.Amulet ? Convert.ToInt16(chunk["INDEX"][0][7]) : default,
                    source: "DATA[4] (partner or specialist skin) or INDEX[7]", description: "Morph id: a skin's look, else the item's own")
                .Field(x => x.WornEffect, chunk => ImportWornEffect(chunk),
                    source: "INDEX[7] of an amulet, else AmuletEffects", description: "Effect replayed on the wearer while the amulet is worn")
                .Field(x => x.Class, "TYPE", 0, 3, "Class restriction bitmask; 0 = every class")
                .Field(x => x.Flag8, "FLAG", 0, 24, "Variant of another item (INDEX[6] holds the original's icon); the client appends a fixed word to its name")
                .Field(x => x.Flag7, "FLAG", 0, 23, "Headgear that also hides the mask; only changes what the client draws")
                .Field(x => x.IsHeroic, "FLAG", 0, 22, "Heroic item")
                .Field(x => x.OnlyForBoundItems, chunk => BoundItemsOnly.VNums.Contains(Convert.ToInt16(chunk["VNUM"][0][2])),
                    source: "BoundItemsOnly", description: "Only works on equipment bound to its user's character")
                .Field(x => x.Flag6, "FLAG", 0, 20, "Set on 17 upgrade materials (soul gems, dragon parts, completion stones, guardian angels); the client never reads it")
                .Field(x => x.Sex, chunk => chunk["FLAG"][0][18] == "1" ? (byte)1 : chunk["FLAG"][0][17] == "1" ? (byte)2 : (byte)0,
                    source: "FLAG[16] + FLAG[17]", description: "Genders allowed, one bit per GenderType: 1=male only, 2=female only, 0=any")
                .Field(x => x.IsColored, "FLAG", 0, 16, "Uses design slot for color")
                .Field(x => x.RequireBinding, "FLAG", 0, 15, "Binds to its wearer, after the client's question")
                .Field(x => x.Flag4, "FLAG", 0, 14, "Used on another item: double-clicking it picks a target item instead of sending u_i")
                .Field(x => x.Flag3, "FLAG", 0, 13, "On a miniland object the tooltip shows \"In use\" or \"Not used\"; set on 1418 items, most of them mall goods")
                .Field(x => x.Flag2, "FLAG", 0, 12, "FLAG bit 11 (set on mounts + raid items + partner equipment)")
                .Field(x => x.Flag1, "FLAG", 0, 11, "Set on Mysterious Box (1098) only")
                .Field(x => x.Flag9, "FLAG", 0, 10, "FLAG bit 9 (appears on beads, medals, raid seals)")
                .Field(x => x.IsWarehouse, "FLAG", 0, 9, "Miniland object that works as a warehouse")
                .Field(x => x.IsMinilandActionable, "FLAG", 0, 8, "Miniland-actionable object")
                .Field(x => x.IsTradable, "FLAG", 0, 7, s => s == "0", "Inverted: 1 = no trading. Gates the trade window, private shops and the family warehouse; the client itself refuses such an item in the trade and private shop windows")
                .Field(x => x.IsDroppable, "FLAG", 0, 6, s => s == "0", "Inverted: 1 = cannot be put down on the ground")
                .Field(x => x.IsSoldable, "FLAG", 0, 5, s => s == "0", "Inverted: 1 = no sale. Gates selling to an NPC, private shops and the NosBazaar; the client never reads it")
                .Field(x => x.LevelMinimum, chunk => ImportLevelMinimum(chunk),
                    source: "DATA[varies]", description: "Minimum level to equip/use, per-ItemType")
                .Field(x => x.BCards, chunk => ImportBCards(chunk),
                    source: "BUFF[0..24]", description: "Up to 5 BCard groups (5 fields each)")
                .Field(x => x.Effect, chunk => ImportEffect(chunk),
                    source: "DATA[varies] per ItemType", description: "ItemEffectType enum")
                .Field(x => x.EffectValue, chunk => ImportEffectValue(chunk),
                    source: "DATA[varies] per ItemType", description: "Effect numeric argument")
                .Field(x => x.IsHardcoreRaidSeal, chunk => ImportIsHardcoreRaidSeal(chunk),
                    source: "DATA[5] on raid seals", description: "1 on the seals that open a raid's hardcore version")
                .Field(x => x.HiddenTimeSpaceMapId, chunk => ImportHiddenTimeSpaceMapId(chunk),
                    source: "DATA[5] on hidden time-space stones", description: "Map whose energy field the stone rises on")
                .Field(x => x.FireResistance, chunk => ImportResistance(chunk, ElementType.Fire),
                    source: "DATA[7] or DATA[15]", description: "Fire resistance; SP uses DATA[15], others DATA[7]")
                .Field(x => x.DarkResistance, chunk => ImportResistance(chunk, ElementType.Dark),
                    source: "DATA[11] or DATA[18]", description: "Dark resistance; SP uses DATA[18]")
                .Field(x => x.LightResistance, chunk => ImportResistance(chunk, ElementType.Light),
                    source: "DATA[9] or DATA[17]", description: "Light resistance; SP uses DATA[17]")
                .Field(x => x.WaterResistance, chunk => ImportResistance(chunk, ElementType.Water),
                    source: "DATA[8] or DATA[16]", description: "Water resistance; SP uses DATA[16]")
                .Field(x => x.Hp, chunk => ImportHp(chunk), source: "DATA[varies]", description: "Hp bonus on equip")
                .Field(x => x.Mp, chunk => ImportMp(chunk), source: "DATA[varies]", description: "Mp bonus on equip")
                .Field(x => x.RestoresAllHp, chunk => FullRestorePotions.All.TryGetValue(Convert.ToInt16(chunk["VNUM"][0][2]), out var bar) && bar.Hp,
                    source: "FullRestorePotions", description: "Potion that fills the HP bar")
                .Field(x => x.RestoresAllMp, chunk => FullRestorePotions.All.TryGetValue(Convert.ToInt16(chunk["VNUM"][0][2]), out var bar) && bar.Mp,
                    source: "FullRestorePotions", description: "Potion that fills the MP bar")
                .Field(x => x.RestoresPercent, chunk => SpecialPotions.All.TryGetValue(Convert.ToInt16(chunk["VNUM"][0][2]), out var potion) ? potion.RestoresPercent : (byte)0,
                    source: "SpecialPotions", description: "HP and MP restored on use, in percent of the maximum")
                .Field(x => x.RemovesDebuffsUpToLevel, chunk => SpecialPotions.All.TryGetValue(Convert.ToInt16(chunk["VNUM"][0][2]), out var potion) ? potion.RemovesDebuffsUpToLevel : (byte)0,
                    source: "SpecialPotions", description: "Negative effects up to this card level end on use")
                .Field(x => x.HealsNpcsWithin, chunk => NpcHealingItems.Reach.GetValueOrDefault(Convert.ToInt16(chunk["VNUM"][0][2])),
                    source: "NpcHealingItems", description: "Cells around the user within which every NPC gets EffectValue HP back")
                .Field(x => x.MinilandObjectPoint, chunk => ImportMinilandObjectPoint(chunk),
                    source: "DATA[2] (miniland only)", description: "Miniland point value")
                .Field(x => x.Width, chunk => ImportWidth(chunk),
                    source: "DATA[3] (miniland only)", description: "Miniland object footprint width")
                .Field(x => x.Height, chunk => ImportHeight(chunk),
                    source: "DATA[4] (miniland only)", description: "Miniland object footprint height")
                .Field(x => x.DefenceDodge, chunk => ImportDefenceDodge(chunk),
                    source: "DATA[varies]", description: "Dodge chance")
                .Field(x => x.CloseDefence, chunk => ImportCloseDefence(chunk),
                    source: "DATA[varies]", description: "Melee defence")
                .Field(x => x.DistanceDefence, chunk => ImportDistanceDefence(chunk),
                    source: "DATA[varies]", description: "Ranged defence")
                .Field(x => x.MagicDefence, chunk => ImportMagicDefence(chunk),
                    source: "DATA[varies]", description: "Magic defence")
                .Field(x => x.BasicUpgrade, chunk => ImportBasicUpgrade(chunk),
                    source: "DATA[varies]", description: "Base upgrade level")
                .Field(x => x.WaitDelay, chunk => ImportWaitDelay(chunk),
                    source: "DATA[varies]", description: "Cooldown / use delay")
                .Field(x => x.ElementRate, chunk => ImportElementRate(chunk),
                    source: "DATA[varies]", description: "Element rate %")
                .Field(x => x.Speed, chunk => ImportSpeed(chunk),
                    source: "DATA[varies]", description: "Movement speed bonus / vehicle speed")
                .Field(x => x.SpType, chunk => ImportSpType(chunk),
                    source: "DATA[varies] (SP only)", description: "SP transformation type")
                .Field(x => x.SpecialistUpgradeMaterial, chunk => ImportSpecialistUpgradeMaterial(chunk),
                    source: "INDEX[7] (player SP only)", description: "Materials the SP upgrade window takes, by the card's morph")
                .Field(x => x.PartnerSkillSet, chunk => ImportPartnerSkillSet(chunk),
                    source: "DATA[14] (partner SP only)", description: "Partner SP skill set: the UpgradeType shared by its three partner skills, one more than the raw value")
                .Field(x => x.AttackType, chunk => ImportAttackType(chunk),
                    source: "TYPE[2], or DATA[19] on partner specialist cards", description: "Attack type of the wearer the equipment is made for; partners only wear their own")
                .Field(x => x.LevelJobMinimum, chunk => ImportLevelJobMinimum(chunk),
                    source: "DATA[varies]", description: "Minimum job level to use/equip")
                .Field(x => x.ReputationMinimum, chunk => ImportReputationMinimum(chunk),
                    source: "DATA[varies]", description: "Minimum reputation tier")
                .Field(x => x.ItemValidTime, chunk => ImportItemValidTime(chunk),
                    source: "DATA[13] (amulet, costume, weapon or wing skin, mini pet) or DATA[3] (amulet)", description: "Expiration duration in seconds; DATA[13] is the usage time in hours")
                .Field(x => x.Element, chunk => ImportElement(chunk),
                    source: "DATA[2] (fairy) or DATA[3] (partner specialist card); other cards take their strongest resistance", description: "Primary elemental alignment")
                .Field(x => x.MaxCellonLvl, chunk => ImportMaxCellonLvl(chunk),
                    source: "DATA[varies]", description: "Max cellon level")
                .Field(x => x.MaxCellon, chunk => ImportMaxCellon(chunk),
                    source: "DATA[varies]", description: "Max cellons slotted")
                .Field(x => x.ShellType, chunk => ImportShellType(chunk),
                    source: "DATA[5] (shell only)", description: "Shell kind, which decides the options it rolls")
                .Field(x => x.DistanceDefenceDodge, chunk => ImportDistanceDefenceDodge(chunk),
                    source: "DATA[varies]", description: "Ranged dodge chance")
                .Field(x => x.MaximumAmmo, chunk => ImportMaximumAmmo(chunk),
                    source: "DATA[varies]", description: "Max ammo")
                .Field(x => x.AmmunitionVNum, chunk => ImportAmmunition(chunk),
                    source: "WeaponAmmunition", description: "Box a weapon reloads its ammo from")
                .Field(x => x.CriticalRate, chunk => ImportCriticalRate(chunk),
                    source: "DATA[varies]", description: "Critical hit chance")
                .Field(x => x.CriticalLuckRate, chunk => ImportCriticalLuckRate(chunk),
                    source: "DATA[varies]", description: "Critical luck multiplier")
                .Field(x => x.HitRate, chunk => ImportHitRate(chunk),
                    source: "DATA[varies]", description: "Hit rate")
                .Field(x => x.DamageMaximum, chunk => ImportDamageMaximum(chunk),
                    source: "DATA[varies]", description: "Max weapon damage")
                .Field(x => x.DamageMinimum, chunk => ImportDamageMinimum(chunk),
                    source: "DATA[varies]", description: "Min weapon damage")
                .Describe("FLAG", "25 boolean bits. The last one identifies raid-inventory items (seals, boxes, chests, drops).")
                .Doc("FLAG", 17, "FemaleOnly", "Set together with FLAG[18]=0 to mark a female-only item; rolled up into Sex.")
                .Doc("FLAG", 18, "MaleOnly", "Set together with FLAG[17]=0 to mark a male-only item; rolled up into Sex.")
                .Doc("FLAG", 2, "Unused", "0 on every item; the client reads it as a number, not a flag.")
                .Doc("FLAG", 3, "Unused", "0 on every item.")
                .Doc("FLAG", 4, "NotAvailable", "The shop tooltip adds \"Not available\"; set on 3 items only (333, 334, 1225).")
                .Doc("FLAG", 19, "Unused", "0 on every item.")
                .Doc("FLAG", 21, "ReputationPrice", "The shop tooltip labels the price \"Reputation\"; read into ReputPrice.")
                .Doc("FLAG", 25, "Unused", "0 on every item.")
                .Doc("FLAG", 26, "RaidItem", "Set on raid seals, raid boxes, chests and drops. The client keeps them in the main inventory.")
                .Doc("TYPE", 2, "AttackType", "The attack type the equipment is made for (0 melee, 1 ranged, 2 magic); read into AttackType.")
                .Doc("INDEX", 2, "Pocket", "The pocket the item goes to (8, 9, 10 are Equipment, Main, Etc); read into Type.")
                .Doc("INDEX", 3, "Category", "The kind of item within its pocket; read with the pocket into ItemType.");
        }

        public async Task ParseAsync(string folder)
        {
            var parser = BuildParser(folder).Build(loggerFactory, logLanguage);
            var items = (await parser.GetDtosAsync()).GroupBy(p => p.VNum).Select(g => g.First()).ToList();
            foreach (var item in items)
            {
                if (item.ItemType != ItemType.Specialist || item.Element != ElementType.Neutral)
                {
                    HardcodeItem(item);
                    continue;
                }

                var elementdic = new Dictionary<ElementType, int> {
                    { ElementType.Neutral, 0 },
                    { ElementType.Fire, item.FireResistance },
                    { ElementType.Water, item.WaterResistance },
                    { ElementType.Light, item.LightResistance },
                    { ElementType.Dark, item.DarkResistance }
                }.OrderByDescending(s => s.Value).ToList();

                item.Element = elementdic.First().Key;
                if (elementdic.First().Value != 0 && elementdic.First().Value == elementdic.ElementAt(1).Value)
                {
                    item.SecondaryElement = elementdic.ElementAt(1).Key;
                }

                // Applied after the resistance guess so its fixed elements (e.g. Holy Mage = Light) are not overwritten.
                HardcodeItem(item);
            }
            foreach (var item in items)
            {
                if (Mounts.All.TryGetValue(item.VNum, out var mount))
                {
                    item.Speed = mount.Speed;
                    item.WaitDelay = 3000;
                    item.Morph = mount.Morph;
                    if (mount.RidingCard != 0)
                    {
                        item.BCards = [.. item.BCards ?? [], new BCardDto
                        {
                            ItemVNum = item.VNum,
                            Type = BCardType.CardType.Buff,
                            SubType = 11,
                            FirstData = 100,
                            SecondData = mount.RidingCard,
                        }];
                    }
                }
            }

            foreach (var item in items)
            {
                if (!Medals.All.TryGetValue(item.VNum, out var medal))
                {
                    continue;
                }

                item.EffectValue = medal.Days;
                item.BCards = [.. item.BCards ?? [], .. Medals.Bonuses(medal).Select(b => new BCardDto
                {
                    ItemVNum = item.VNum,
                    Type = b.Effect.Type(),
                    SubType = b.Effect.SubType(),
                    FirstData = b.Value,
                })];
            }

            var familyBonuses = FamilyBonusItems.Read(folder + _itemCardDto);
            foreach (var item in items)
            {
                if (!familyBonuses.TryGetValue(item.VNum, out var bonus))
                {
                    continue;
                }

                if (FamilyBonusCards.EffectValueOf(bonus.Bonus, bonus.Level) is { } effectValue)
                {
                    item.EffectValue = effectValue;
                }

                item.BCards = [.. item.BCards ?? [], .. FamilyBonusCards.Of(bonus.Bonus, bonus.Level).Select(b => new BCardDto
                {
                    ItemVNum = item.VNum,
                    Type = b.Effect.Type(),
                    SubType = b.Effect.SubType(),
                    FirstData = b.FirstData,
                    SecondData = b.SecondData,
                })];
            }

            await itemDao.TryInsertOrUpdateAsync(items).OrThrowAsync();
            var itemVNums = items.Select(s => (short?)s.VNum).ToHashSet();
            await bCardDao.TryDeleteAsync(await bCardDao.Where(s => itemVNums.Contains(s.ItemVNum)).Select(s => s.BCardId).ToListAsync()).OrThrowAsync();
            await bCardDao.TryInsertOrUpdateAsync(items.Where(s => s.BCards != null).SelectMany(s => s.BCards)).OrThrowAsync();

            _logger.LogInformation(logLanguage[LogLanguageKey.ITEMS_PARSED], items.Count);
        }


        // A negative first value selects the second half of the subtype pair, as in SkillParser
        // and CardParser.
        private List<BCardDto> ImportBCards(Dictionary<string, string[][]> chunk)
        {
            var list = new List<BCardDto>();
            for (var i = 0; i < 5; i++)
            {
                var type = (byte)int.Parse(chunk["BUFF"][0][2 + 5 * i]);
                if ((type == 0) || (type == 255))
                {
                    continue;
                }

                var first = int.Parse(chunk["BUFF"][0][3 + 5 * i]);
                var value = EffectValue.Decode(first);
                var comb = new BCardDto
                {
                    ItemVNum = Convert.ToInt16(chunk["VNUM"][0][2]),
                    Type = (BCardType.CardType)type,
                    SubType = (byte)(((int.Parse(chunk["BUFF"][0][5 + 5 * i]) + 1) * 10) + 1
                        + (first < 0 ? 1 : 0)),
                    IsLevelScaled = value.IsLevelScaled,
                    IsLevelDivided = value.IsLevelDivided,
                    FirstData = (short)value.Value,
                    SecondData = (short)(int.Parse(chunk["BUFF"][0][4 + 5 * i]) / 4),
                    ThirdData = (short)(int.Parse(chunk["BUFF"][0][6 + 5 * i]) / 4)
                };
                list.Add(comb);
            }

            return list;
        }

        private ItemRow Row(Dictionary<string, string[][]> chunk) => _rows.GetValue(chunk, c => new ItemRow(c));

        private byte ImportLevelMinimum(Dictionary<string, string[][]> chunk) =>
            Convert.ToByte(Row(chunk).Column(l => l.LevelMinimum));

        private bool ImportIsHardcoreRaidSeal(Dictionary<string, string[][]> chunk)
        {
            var row = Row(chunk);
            return row.ItemType == ItemType.Special && row.Effect == ItemEffectType.RaidSeal && row.Data[5] == "1";
        }

        private short ImportHiddenTimeSpaceMapId(Dictionary<string, string[][]> chunk)
        {
            var row = Row(chunk);
            return row.ItemType == ItemType.Special && row.Effect == ItemEffectType.HiddenTimeSpaceStone
                ? Convert.ToInt16(row.Data[5])
                : (short)0;
        }

        private int ImportEffectValue(Dictionary<string, string[][]> chunk)
        {
            var row = Row(chunk);
            // A specialist skin names the card it fits by that card's DATA[14], which on every card is its morph less one.
            if (row.ItemType == ItemType.Special && row.Effect == ItemEffectType.SpecialistSkin)
            {
                return Convert.ToInt32(row.Data[5]) + 1;
            }

            return Convert.ToInt32((row.ItemType, row.Effect) switch
            {
                (ItemType.Fashion, _) when row.EquipmentType == EquipmentType.Amulet => chunk["INDEX"][0][7],
                (ItemType.Special, ItemEffectType.ApplySkinPartner) => row.Data[5],
                (ItemType.Magical, ItemEffectType.PassiveSkillBook) => row.Data[5],
                // Minutes the bubble stays up; the item's description gives 30 and its data row has no duration.
                (ItemType.Magical, ItemEffectType.SpeechBubble) => "30",
                // How many wig colours a dye bomb picks from; its data row has no count.
                (ItemType.Magical, ItemEffectType.WigDye) => "15",
                _ => row.Column(l => l.EffectValue),
            });
        }

        private int ImportMinilandObjectPoint(Dictionary<string, string[][]> chunk) =>
            Convert.ToInt32(Row(chunk).Column(l => l.MinilandObjectPoint));

        private byte ImportWidth(Dictionary<string, string[][]> chunk) => Convert.ToByte(Row(chunk).Column(l => l.Width));

        private byte ImportHeight(Dictionary<string, string[][]> chunk) => Convert.ToByte(Row(chunk).Column(l => l.Height));

        private short ImportHp(Dictionary<string, string[][]> chunk)
        {
            var row = Row(chunk);
            return Convert.ToInt16(row.ItemType == ItemType.Event ? EventFoodRestore(row, 1) : row.Column(l => l.Hp));
        }

        private short ImportMp(Dictionary<string, string[][]> chunk)
        {
            var row = Row(chunk);
            return Convert.ToInt16(row.ItemType == ItemType.Event ? EventFoodRestore(row, 2) : row.Column(l => l.Mp));
        }

        // Event foods read 220 then a kind: 1 restores HP, 2 MP, 3 both. Each restores the 1500 its description names.
        private static string EventFoodRestore(ItemRow row, int kind) =>
            row.Data[2] == "220" && (Convert.ToInt32(row.Data[4]) & kind) != 0 ? "1500" : "0";

        private short ImportDefenceDodge(Dictionary<string, string[][]> chunk) => Convert.ToInt16(Row(chunk).Column(l => l.DefenceDodge));

        private short ImportDistanceDefenceDodge(Dictionary<string, string[][]> chunk) => Convert.ToInt16(Row(chunk).Column(l => l.DistanceDefenceDodge));

        private short ImportCloseDefence(Dictionary<string, string[][]> chunk) => Convert.ToInt16(Row(chunk).Column(l => l.CloseDefence));

        private short ImportDistanceDefence(Dictionary<string, string[][]> chunk) => Convert.ToInt16(Row(chunk).Column(l => l.DistanceDefence));

        private short ImportMagicDefence(Dictionary<string, string[][]> chunk) => Convert.ToInt16(Row(chunk).Column(l => l.MagicDefence));

        private short ImportCriticalRate(Dictionary<string, string[][]> chunk) => Convert.ToInt16(Row(chunk).Column(l => l.CriticalRate));

        private short ImportDamageMinimum(Dictionary<string, string[][]> chunk) => Convert.ToInt16(Row(chunk).Column(l => l.DamageMinimum));

        private short ImportDamageMaximum(Dictionary<string, string[][]> chunk) => Convert.ToInt16(Row(chunk).Column(l => l.DamageMaximum));

        private short ImportHitRate(Dictionary<string, string[][]> chunk) => Convert.ToInt16(Row(chunk).Column(l => l.HitRate));

        private byte ImportCriticalLuckRate(Dictionary<string, string[][]> chunk) => Convert.ToByte(Row(chunk).Column(l => l.CriticalLuckRate));

        private byte ImportBasicUpgrade(Dictionary<string, string[][]> chunk) => Convert.ToByte(Row(chunk).Column(l => l.BasicUpgrade));

        private short ImportElementRate(Dictionary<string, string[][]> chunk) => Convert.ToInt16(Row(chunk).Column(l => l.ElementRate));

        private byte ImportSpeed(Dictionary<string, string[][]> chunk) => Convert.ToByte(Row(chunk).Column(l => l.Speed));

        private byte ImportSpType(Dictionary<string, string[][]> chunk) => Convert.ToByte(Row(chunk).Column(l => l.SpType));

        private byte ImportLevelJobMinimum(Dictionary<string, string[][]> chunk) => Convert.ToByte(Row(chunk).Column(l => l.LevelJobMinimum));

        private byte ImportReputationMinimum(Dictionary<string, string[][]> chunk) => Convert.ToByte(Row(chunk).Column(l => l.ReputationMinimum));

        private byte ImportMaxCellonLvl(Dictionary<string, string[][]> chunk) => Convert.ToByte(Row(chunk).Column(l => l.MaxCellonLvl));

        private byte ImportMaxCellon(Dictionary<string, string[][]> chunk) => Convert.ToByte(Row(chunk).Column(l => l.MaxCellon));

        private ElementType ImportElement(Dictionary<string, string[][]> chunk) =>
            (ElementType)Enum.Parse(typeof(ElementType), Row(chunk).Column(l => l.Element));

        private byte ImportMaximumAmmo(Dictionary<string, string[][]> chunk) => Row(chunk).ItemType == ItemType.Weapon ? (byte)100 : (byte)0;

        private short ImportAmmunition(Dictionary<string, string[][]> chunk) =>
            Row(chunk).ItemType == ItemType.Weapon
            && WeaponAmmunition.ByWeapon.TryGetValue(
                (Convert.ToByte(chunk["INDEX"][0][4]), Convert.ToByte(chunk["TYPE"][0][3])), out var box)
                ? box
                : (short)0;

        private long ImportItemValidTime(Dictionary<string, string[][]> chunk)
        {
            var row = Row(chunk);
            var usageHours = Convert.ToInt64(row.Data[13]);
            return (row.ItemType, row.EquipmentType) switch
            {
                (ItemType.Jewelery, EquipmentType.Amulet) when usageHours > 0 => usageHours * 3600,
                (ItemType.Jewelery, EquipmentType.Amulet) => Convert.ToInt64(row.Data[3]) / 10,
                (ItemType.Jewelery, EquipmentType.MiniPet) => usageHours * 3600,
                (ItemType.Fashion, EquipmentType.CostumeHat or EquipmentType.CostumeSuit or EquipmentType.WeaponSkin or EquipmentType.WingSkin) => usageHours * 3600,
                _ => 0
            };
        }

        private ShellType? ImportShellType(Dictionary<string, string[][]> chunk)
        {
            var row = Row(chunk);
            return row.ItemType == ItemType.Shell ? (ShellType)Convert.ToByte(row.Data[5]) : null;
        }

        private short ImportWaitDelay(Dictionary<string, string[][]> chunk) => Row(chunk).ItemType == ItemType.Special ? (short)5000 : (short)0;

        // The client picks a card's upgrade material from its vnum; every card outside these ranges takes souls.
        private SpecialistUpgradeMaterial ImportSpecialistUpgradeMaterial(Dictionary<string, string[][]> chunk)
        {
            if (Row(chunk).ItemType != ItemType.Specialist || chunk["INDEX"][0][4] == "4")
            {
                return SpecialistUpgradeMaterial.None;
            }

            return Convert.ToInt16(chunk["VNUM"][0][2]) switch
            {
                (>= 4487 and <= 4489) or (>= 4491 and <= 4493) or (>= 4497 and <= 4502) => SpecialistUpgradeMaterial.DragonParts,
                (>= 4580 and <= 4583) or (>= 8521 and <= 8524) or (>= 8712 and <= 8715) => SpecialistUpgradeMaterial.HeroSouls,
                >= 8889 and <= 8892 => SpecialistUpgradeMaterial.HeroSoulsAndShards,
                _ => SpecialistUpgradeMaterial.Souls,
            };
        }

        private byte ImportPartnerSkillSet(Dictionary<string, string[][]> chunk)
        {
            var row = Row(chunk);
            return row.ItemType == ItemType.Specialist && chunk["INDEX"][0][4] == "4"
                ? (byte)(Convert.ToByte(row.Data[14]) + 1)
                : (byte)0;
        }

        private AttackType ImportAttackType(Dictionary<string, string[][]> chunk)
        {
            var row = Row(chunk);
            var column = row.ItemType switch
            {
                ItemType.Specialist when chunk["INDEX"][0][4] == "4" => row.Data[19],
                ItemType.Weapon or ItemType.Armor or ItemType.Specialist => chunk["TYPE"][0][2],
                _ => "0"
            };
            return Enum.TryParse<AttackType>(column, out var type) && Enum.IsDefined(type) ? type : AttackType.Melee;
        }

        private ItemEffectType ImportEffect(Dictionary<string, string[][]> chunk) => Row(chunk).Effect;

        private short ImportWornEffect(Dictionary<string, string[][]> chunk) =>
            ImportEquipmentType(chunk) != EquipmentType.Amulet ? (short)0
                : AmuletEffects.ByVNum.TryGetValue(Convert.ToInt16(chunk["VNUM"][0][2]), out var effect) ? effect
                : Math.Max((short)0, Convert.ToInt16(chunk["INDEX"][0][7]));

        private EquipmentType ImportEquipmentType(Dictionary<string, string[][]> chunk) => Row(chunk).EquipmentType;

        private ItemType ImportItemType(Dictionary<string, string[][]> chunk) => Row(chunk).ItemType;

        private NoscorePocketType ImportType(Dictionary<string, string[][]> chunks)
        {
            if (chunks["DATA"][0][2] == "1000" && chunks["INDEX"][0][3] == "4")
            {
                return NoscorePocketType.Mount;
            }

            return ImportIndexPocket(chunks);
        }

        private static NoscorePocketType ImportIndexPocket(Dictionary<string, string[][]> chunks)
        {
            return Convert.ToByte(chunks["INDEX"][0][2]) switch
            {
                4 => NoscorePocketType.Equipment,
                8 => NoscorePocketType.Equipment,
                9 => NoscorePocketType.Main,
                10 => NoscorePocketType.Etc,
                _ => (NoscorePocketType)Enum.Parse(typeof(NoscorePocketType), chunks["INDEX"][0][2])
            };
        }

        private short ImportResistance(Dictionary<string, string[][]> chunk, ElementType element)
        {
            var row = Row(chunk);
            var sp = row.EquipmentType == EquipmentType.Sp;
            return Convert.ToInt16(element switch
            {
                ElementType.Fire => row.Data[sp ? 15 : 7],
                ElementType.Light => row.Data[sp ? 17 : 9],
                ElementType.Water => row.Data[sp ? 16 : 8],
                ElementType.Dark => row.Data[sp ? 18 : 11],
                _ => "0"
            });
        }

        // The type, slot and effect every column reads, worked out once per row.
        private sealed class ItemRow
        {
            public ItemRow(Dictionary<string, string[][]> chunk)
            {
                Data = chunk["DATA"][0];
                ItemType = chunk["INDEX"][0][3] != "-1"
                    ? (ItemType)Enum.Parse(typeof(ItemType), $"{(short)ImportIndexPocket(chunk)}{chunk["INDEX"][0][3]}")
                    : ItemType.Weapon;
                EquipmentType = (EquipmentType)Enum.Parse(typeof(EquipmentType), chunk["INDEX"][0][5] != "-1" ? chunk["INDEX"][0][5] : "0");
                Layout = DataLayout.Of(ItemType, EquipmentType);
                Effect = (ItemEffectType)Convert.ToUInt16(Column(l => l.Effect));
            }

            public string[] Data { get; }
            public ItemType ItemType { get; }
            public EquipmentType EquipmentType { get; }
            public ItemEffectType Effect { get; }
            private DataLayout Layout { get; }

            public string Column(Func<DataLayout, int?> column) => column(Layout) is { } index ? Data[index] : "0";
        }

        // Where each item type keeps its values on the DATA line, by column of the split line.
        private sealed record DataLayout
        {
            public int? LevelMinimum { get; init; }
            public int? Effect { get; init; }
            public int? EffectValue { get; init; }
            public int? Hp { get; init; }
            public int? Mp { get; init; }
            public int? DamageMinimum { get; init; }
            public int? DamageMaximum { get; init; }
            public int? HitRate { get; init; }
            public int? CriticalLuckRate { get; init; }
            public int? CriticalRate { get; init; }
            public int? CloseDefence { get; init; }
            public int? DistanceDefence { get; init; }
            public int? MagicDefence { get; init; }
            public int? DefenceDodge { get; init; }
            public int? DistanceDefenceDodge { get; init; }
            public int? BasicUpgrade { get; init; }
            public int? Element { get; init; }
            public int? ElementRate { get; init; }
            public int? Speed { get; init; }
            public int? SpType { get; init; }
            public int? LevelJobMinimum { get; init; }
            public int? ReputationMinimum { get; init; }
            public int? MaxCellonLvl { get; init; }
            public int? MaxCellon { get; init; }
            public int? MinilandObjectPoint { get; init; }
            public int? Width { get; init; }
            public int? Height { get; init; }

            private static readonly DataLayout None = new();
            private static readonly DataLayout Usable = new() { Effect = 2, EffectValue = 4 };
            private static readonly DataLayout Consumable = new() { Hp = 2, Mp = 4 };
            private static readonly DataLayout MinilandObject = new() { MinilandObjectPoint = 2, EffectValue = 8, Width = 9, Height = 10 };
            private static readonly DataLayout Jewel = new() { LevelMinimum = 2 };
            private static readonly DataLayout Fairy = new() { Element = 2, ElementRate = 3 };
            private static readonly DataLayout CellonJewel = Jewel with { MaxCellonLvl = 3, MaxCellon = 4 };
            // DATA[3] is the amulet's durability: uses left on the upgrade amulets, tenths of a second on the timed ones.
            private static readonly DataLayout Amulet = Jewel with { EffectValue = 3 };

            private static readonly Dictionary<ItemType, DataLayout> ByType = new()
            {
                [ItemType.Weapon] = new() { LevelMinimum = 2, DamageMinimum = 3, DamageMaximum = 4, HitRate = 5, CriticalLuckRate = 6, BasicUpgrade = 10 },
                [ItemType.Armor] = new() { LevelMinimum = 2, CloseDefence = 3, DistanceDefence = 4, MagicDefence = 5, DefenceDodge = 6, DistanceDefenceDodge = 6, CriticalRate = 7, BasicUpgrade = 10 },
                [ItemType.Fashion] = new() { LevelMinimum = 2, CloseDefence = 3, DistanceDefence = 4, MagicDefence = 5, DefenceDodge = 6 },
                [ItemType.Jewelery] = Jewel,
                [ItemType.Specialist] = new() { Element = 3, ElementRate = 4, Speed = 5, SpType = 13, LevelJobMinimum = 20, ReputationMinimum = 21 },
                [ItemType.Box] = new() { LevelMinimum = 4, Effect = 2, EffectValue = 3 },
                [ItemType.Event] = new() { EffectValue = 7 },
                [ItemType.Food] = Consumable,
                [ItemType.Potion] = Consumable,
                [ItemType.Snack] = Consumable,
                [ItemType.Special] = Usable,
                [ItemType.Magical] = Usable,
                [ItemType.Production] = Usable,
                [ItemType.Upgrade] = Usable,
                [ItemType.Map] = Usable,
                [ItemType.Main] = Usable,
                [ItemType.Teacher] = Usable,
                [ItemType.House] = MinilandObject,
                [ItemType.Garden] = MinilandObject,
                [ItemType.Minigame] = MinilandObject,
                [ItemType.Terrace] = MinilandObject,
                [ItemType.MinilandTheme] = MinilandObject,
            };

            public static DataLayout Of(ItemType type, EquipmentType slot) => (type, slot) switch
            {
                (ItemType.Jewelery, EquipmentType.Fairy) => Fairy,
                (ItemType.Jewelery, EquipmentType.Necklace or EquipmentType.Ring or EquipmentType.Bracelet) => CellonJewel,
                (ItemType.Jewelery, EquipmentType.Amulet) => Amulet,
                _ => ByType.GetValueOrDefault(type, None),
            };
        }

        private void HardcodeItem(ItemDto item)
        {
            if (item.EquipmentSlot == EquipmentType.Fairy)
            {
                item.MaxElementRate = item.VNum <= 256
                    ? (short)50
                    : (short)(item.ElementRate switch
                    {
                        0 => (item.VNum >= 800) && (item.VNum <= 804) ? (short)50 : (short)70,
                        30 => (item.VNum >= 884) && (item.VNum <= 887) ? (short)50 : (short)30,
                        35 => 35,
                        40 => 70,
                        50 => 80,
                        _ => 0,
                    });
            }

            item.EffectValue = item.VNum switch
            {
                var _ when (item.Effect == ItemEffectType.DroppedSpRecharger || item.Effect == ItemEffectType.PremiumSpRecharger) && item.EffectValue == 1 => 30000,
                var _ when (item.Effect == ItemEffectType.DroppedSpRecharger || item.Effect == ItemEffectType.PremiumSpRecharger) && item.EffectValue == 2 => 70000,
                var _ when (item.Effect == ItemEffectType.DroppedSpRecharger || item.Effect == ItemEffectType.PremiumSpRecharger) && item.EffectValue == 3 => 180000,
                var _ when item.Effect == ItemEffectType.SpecialistMedal => 30_000,
                var x when x >= 392 && x <= 396 => x - 392,
                var x when x == 5838 || x == 9118 => 10,
                5130 or 9072 => 10,
                5856 or 9113 => 1,
                var x when x == 5839 || x == 9119 => 30,
                var x when x == 9031 || x == 1332 => 5108,
                var x when x == 9032 || x == 1333 => 5109,
                1334 => 5111,
                9035 => 5106,
                var x when x == 9036 || x == 1337 => 5110,
                var x when x == 9038 || x == 1339 => 5114,
                9033 => 5111,
                var x when x == 9034 || x == 1335 => 5107,
                var x when x == 5119 || x == 9071 => 885,
                var x when x == 5916 || x == 5927 => 7200,
                var x when x == 5928 || x == 5929 => 600,
                1581 => 860,
                1582 => 861,
                var x when x == 1585 || x == 9044 => 859,
                var x when x == 9059 || x == 1983 => 875,
                var x when x == 9060 || x == 1984 => 876,
                var x when x == 9061 || x == 1985 => 877,
                var x when x == 9062 || x == 1986 => 878,
                var x when x == 9063 || x == 1987 => 879,
                var x when x == 1988 || x == 9064 => 880,
                4503 => 4544,
                5904 => 100,
                4504 => 4294,
                var x when x == 4194 || x == 1248 || x == 9022 => 3,
                var x when x == 287 || x == 1246 || x == 9020 || x == 5062 || x == 9068 => 1,
                var x when x == 4240 || x == 1247 || x == 9021 => 2,
                var x when x == 4106 || x == 1249 || x == 9023 => 4,
                1245 => 10_000,
                var x when x == 1365 || x == 9039 => 10_000,
                var x when x == 1272 || x == 1858 || x == 9047 || x == 1278 || x == 1923 || x == 9056 || x == 1275 || x == 1886 || x == 9026 => 10,
                var x when x == 1273 || x == 9024 || x == 5795 || x == 1279 || x == 9029 || x == 1276 || x == 9027 || x == 5060 || x == 9066 => 30,
                var x when x == 1274 || x == 9025 || x == 5796 || x == 1280 || x == 9030 || x == 1277 || x == 9028 => 60,
                var x when x == 5061 || x == 9067 => 7,
                1336 => 5106,
                var x when x >= 1894 && x <= 1903 => item.VNum + 2152,
                1218 => 26,
                1363 => 27,
                1364 => 28,
                var x when x == 5107 || x == 907 => (int)UpgradePacketType.UpgradeSpChiken,
                var x when x == 5207 || x == 900 => (int)UpgradePacketType.UpgradeSpPyjama,
                var x when x == 5519 || x == 4099 || x == 4100 => (int)UpgradePacketType.UpgradeSpPirate,
                // The production coupon's description gives its 500 points. The durability coupon's
                // 300 matches the client's refusal below 300 missing points, not a stated amount.
                // The Kenko Bead the Suction Funnel's description promises.
                1173 => 1174,
                1269 => 300,
                1271 => 500,
                1904 => 5,
                5369 => 61,
                // The HP share each guardian angel's description gives.
                2089 or 10016 or 2329 or 10050 => 50,
                2664 or 2665 => 100,
                _ => item.EffectValue
            };

            item.Element = item.VNum switch
            {
                901 => ElementType.Fire,
                903 => ElementType.Water,
                906 => ElementType.Light,
                909 => ElementType.Light,
                _ => item.Element,
            };

            item.Effect = item.VNum switch
            {
                var x when item.ItemType == ItemType.Special && ((x > 5891 && x < 5900) || (x > 9100 && x < 9109)) => ItemEffectType.MedalOfHonour,
                var x when x > 2059 && x < 2070 => ItemEffectType.ApplyHairDie,
                var x when x >= 392 && x <= 396 => ItemEffectType.MinigameChest,
                282 or 498 or 8541 => ItemEffectType.RedAmulet,
                283 or 499 or 8542 => ItemEffectType.BlueAmulet,
                284 => ItemEffectType.ReinforcementAmulet,
                257 => ItemEffectType.WeaponBettingProtectionAmulet,
                258 => ItemEffectType.ArmorBettingProtectionAmulet,
                260 => ItemEffectType.WeaponReinforcementAmulet,
                261 => ItemEffectType.ArmorReinforcementAmulet,
                259 => ItemEffectType.RarityIncreaseAmulet,
                4261 or 4263 => ItemEffectType.HeroicRarityIncreaseAmulet,
                4264 or 8544 => ItemEffectType.Heroic,
                4262 or 8543 => ItemEffectType.RandomHeroic,
                4574 => ItemEffectType.HeroicProtectionAmulet,
                var x when x == 287 || x == 4240 || x == 4194 || x == 4106 => ItemEffectType.Undefined,
                var x when item.ItemType == ItemType.Box && item.ItemSubType == 3 => ItemEffectType.BoxEffect,
                var x when x == 1246 || x == 9020 || x == 1247 || x == 9021 || x == 1248 || x == 9022 || x == 1249 || x == 9023 => ItemEffectType.BuffPotions,
                var x when x == 5130 || x == 9072 => ItemEffectType.PetSpaceUpgrade,
                var x when x == 1275 || x == 1886 || x == 9026 || x == 1276 || x == 9027 || x == 1277 || x == 9028 => ItemEffectType.PetBackpackUpgrade,
                var x when x == 5060 || x == 9066 => ItemEffectType.GoldNosMerchantUpgrade,
                var x when x == 5061 || x == 9067 || x == 5062 || x == 9068 => ItemEffectType.SilverNosMerchantUpgrade,
                5105 => ItemEffectType.ChangeGender,
                5934 => ItemEffectType.ArenaOfMastersTicket,
                1086 or 1087 => ItemEffectType.SoundFlower,
                var x when x == 1366 || x == 1427 || x == 5115 || x == 9040 => ItemEffectType.PointInitialisation,
                1981 => ItemEffectType.MarriageProposal,
                1982 => ItemEffectType.MarriageSeparation,
                var x when x >= 1894 && x <= 1903 => ItemEffectType.SealedTarotCard,
                1904 => ItemEffectType.TarotCardGame,
                var x when x >= 4046 && x <= 4055 => ItemEffectType.TarotCard,
                var x when x == 5119 || x == 9071 => ItemEffectType.SpeedBooster,
                var x when x == 2160 || x == 2312 || x == 10048 => ItemEffectType.FriendshipWings,
                180 => ItemEffectType.AttackAmulet,
                181 => ItemEffectType.DefenseAmulet,
                var x when x == 5838 || x == 5839 || x == 9118 || x == 9119 => ItemEffectType.CuarryBankVipMedal,
                5836 => ItemEffectType.CuarryBankSavingsBook,
                1429 => ItemEffectType.ShellIdentification,
                1430 => ItemEffectType.ShellOptionRemoval,
                1428 => ItemEffectType.Perfume,
                var x when x == 1365 || x == 9039 => ItemEffectType.SoulRevival,
                1219 or 9130 => ItemEffectType.ReleaseScroll,
                var x when x == 5107 || x == 5207 || x == 5519 => ItemEffectType.EventSpUpgradeScroll,
                var x when x == 907 || x == 900 || x == 4099 || x == 4100 => ItemEffectType.EventSpecialist,
                var x when x == 5874 || x == 9112 => ItemEffectType.CostumeFusion,
                1269 => ItemEffectType.MinigameDurabilityCoupon,
                1271 => ItemEffectType.ProductionCoupon,
                var x when x == 5916 || x == 5927 || x == 5928 || x == 5929 => ItemEffectType.HeatResistance,
                2087 or 2128 => ItemEffectType.Bandage,
                1446 => ItemEffectType.AngelBaseFlag,
                1447 => ItemEffectType.DemonBaseFlag,
                5931 or 9109 => ItemEffectType.PartnerSkillTicket,
                5932 or 9110 => ItemEffectType.PartnerSkillTicketAll,
                5856 or 9113 => ItemEffectType.PartnerSlotExpansion,
                5815 or 9466 => ItemEffectType.TattooSafeguardScroll,
                9578 or 9583 => ItemEffectType.LoaSwitchCrystal,
                9579 or 9584 => ItemEffectType.TattooSwitchScroll,
                9580 or 9585 => ItemEffectType.RandomTattooSwitchScroll,
                2089 or 10016 or 2664 => ItemEffectType.PetGuardianAngel,
                2329 or 10050 or 2665 => ItemEffectType.PartnerGuardianAngel,
                _ when item.ItemType == ItemType.Event && item.EffectValue > 1 => ItemEffectType.PlayEffect,
                _ => item.Effect,
            };

            item.Material = item.VNum switch
            {
                1013 => MaterialType.GillionStone,
                1014 => MaterialType.CellaPowder,
                1015 => MaterialType.SoulGem,
                1016 => MaterialType.CompleteSoulGem,
                2774 => MaterialType.DimensionalForce,
                2748 => MaterialType.DimensiolithShard,
                1218 => MaterialType.EquipmentProtectionScroll,
                5369 => MaterialType.GoldenEquipmentProtectionScroll,
                2282 => MaterialType.AngelsFeather,
                1030 => MaterialType.FullMoonCrystal,
                2283 => MaterialType.GreenSoul,
                2284 => MaterialType.RedSoul,
                2285 => MaterialType.BlueSoul,
                2511 => MaterialType.DragonSkin,
                2512 => MaterialType.DragonBlood,
                2513 => MaterialType.DragonHeart,
                2630 => MaterialType.DragonGem,
                2622 => MaterialType.OrcSoulstone,
                2620 => MaterialType.AncientHerosSoul,
                2621 => MaterialType.GleamingAncientHerosSoul,
                1363 => MaterialType.LowerSpProtectionScroll,
                1364 => MaterialType.HigherSpProtectionScroll,
                1027 => MaterialType.RiverSand,
                2514 => MaterialType.SmallRubyOfCompletion,
                2515 => MaterialType.SmallSapphireOfCompletion,
                2516 => MaterialType.SmallObsidianOfCompletion,
                2517 => MaterialType.SmallTopazOfCompletion,
                2518 => MaterialType.RubyOfCompletion,
                2519 => MaterialType.SapphireOfCompletion,
                2520 => MaterialType.ObsidianOfCompletion,
                2521 => MaterialType.TopazOfCompletion,
                1012 => MaterialType.SeedOfPower,
                1211 => MaterialType.Saver,
                2411 => MaterialType.LoaRunicPowder,
                2416 => MaterialType.MoritiusObsidian,
                2408 => MaterialType.OccultBonePowder,
                2410 => MaterialType.Jade,
                2474 => MaterialType.FernonMagicCrystal,
                2412 => MaterialType.SpiritKingFragment,
                5799 => MaterialType.TattooRemover,
                _ => MaterialType.None,
            };

            // The production objects keep their minigame in the INDEX slot column, three tiers per game;
            // the typewriter and the memory table leave it 0 like the basic quarry.
            item.MinigameType = item.ItemType != ItemType.Minigame || item.MinilandObjectPoint == 0 ? null : item.VNum switch
            {
                3130 => MinigameType.Typewriter,
                3131 => MinigameType.MemoryTable,
                _ => (MinigameType)((byte)item.EquipmentSlot / 3),
            };

            // Each stone's description names the cards it perfects. None names Jajamaru or Chicken,
            // so their stones are unconfirmed.
            item.PerfectionMaterial = item.ItemType != ItemType.Specialist ? MaterialType.None : item.Morph switch
            {
                2 or 6 or 9 or 12 => MaterialType.SmallRubyOfCompletion,
                3 or 4 or 14 => MaterialType.SmallSapphireOfCompletion,
                5 or 11 or 15 => MaterialType.SmallObsidianOfCompletion,
                7 or 8 or 10 or 13 => MaterialType.SmallTopazOfCompletion,
                17 or 18 or 19 => MaterialType.RubyOfCompletion,
                20 or 21 or 22 => MaterialType.SapphireOfCompletion,
                23 or 24 or 25 => MaterialType.ObsidianOfCompletion,
                26 or 27 or 28 => MaterialType.TopazOfCompletion,
                _ => MaterialType.None,
            };

            item.UseSound = item.EffectValue switch
            {
                _ when item.Effect != ItemEffectType.PlayEffect => 0,
                859 => 1343,
                860 or 861 => 1344,
                875 => 1558,
                876 => 1559,
                877 or 878 => 1560,
                879 or 880 => 1561,
                _ => 0,
            };

            item.EquipmentSlot = item.VNum switch
            {
                var x when x >= 4101 && x <= 4105 => EquipmentType.MainWeapon,
                _ => item.EquipmentSlot
            };

            // These items leave their BUFF row empty, so the card they grant is declared here.
            short grantedCard = item.Effect switch
            {
                ItemEffectType.SpeedBooster => 336,
                ItemEffectType.AncelloansBlessing => 121,
                ItemEffectType.GuardianAngelsBlessing => 122,
                // Every client language names this item and card 484 alike.
                ItemEffectType.EreniasBlessing => 484,
                ItemEffectType.HeatResistance => 340,
                ItemEffectType.FairyBooster => 131,
                // Each wing design's effect, as its item description lists it, is the card named after those wings.
                ItemEffectType.ChangeSpecialistWings => item.EffectValue switch
                {
                    6 => 387,
                    7 => 395,
                    8 => 396,
                    9 => 397,
                    10 => 398,
                    11 => 410,
                    12 => 411,
                    13 => 444,
                    _ => 0
                },
                _ => 0
            };
            if (grantedCard != 0 && item.BCards?.Any(b => b.Type == BCardType.CardType.Buff) != true)
            {
                item.BCards = [.. item.BCards ?? [], new BCardDto
                {
                    ItemVNum = item.VNum,
                    Type = BCardType.CardType.Buff,
                    SubType = 11,
                    FirstData = 100,
                    SecondData = grantedCard,
                }];
            }
        }
    }
}
