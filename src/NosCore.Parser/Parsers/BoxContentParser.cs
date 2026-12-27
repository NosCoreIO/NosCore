//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Items;
using NosCore.Shared.I18N;

namespace NosCore.Parser.Parsers
{
    public class BoxContentParser(IDao<ItemDto, short> itemDao,
        IDao<RollGeneratedItemDto, short> rollGeneratedItemDao, ILogger<BoxContentParser> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertBoxContentsAsync();

        private const short LowestRare = -2;
        private const short HighestRare = 8;

        public async Task InsertBoxContentsAsync()
        {
            var items = (await itemDao.LoadAllAsync()).ToDictionary(i => i.VNum);
            var rolls = new List<RollGeneratedItemDto>();
            var boxes = new List<ItemDto>();
            foreach (var item in items.Values.OrderBy(i => i.VNum))
            {
                var box = BoxContents.All.GetValueOrDefault(item.VNum) ?? RaidBoxOf(item) ?? RarityRaidBoxOf(item);
                if (box == null || box.Sets.Any(set => set.Any(c => !items.ContainsKey(c.VNum))))
                {
                    continue;
                }

                item.Effect = box.Effect == ItemEffectType.BoxEffect && IsRaidReward(item) ? ItemEffectType.SimpleRaidBox : box.Effect;
                item.EffectValue = box.EffectValue ?? item.EffectValue;
                item.LevelMinimum = box.LevelMinimum ?? item.LevelMinimum;
                boxes.Add(item);
                rolls.AddRange(box.Sets.SelectMany((set, group) => set.Select(c => new RollGeneratedItemDto
                {
                    OriginalItemVNum = item.VNum,
                    OriginalItemDesign = box.Design,
                    MinimumOriginalItemRare = LowestRare,
                    MaximumOriginalItemRare = HighestRare,
                    ItemGeneratedVNum = c.VNum,
                    ItemGeneratedAmount = c.Amount,
                    IsRareRandom = box.IsRaidBox && items[c.VNum].ItemType is ItemType.Weapon or ItemType.Armor,
                    ItemGeneratedRare = box.IsRaidBox && items[c.VNum].ItemType is ItemType.Weapon or ItemType.Armor ? box.Rare : null,
                    Probability = 1,
                    RollGroup = (short)group,
                })));
            }

            for (var i = 0; i < rolls.Count; i++)
            {
                rolls[i].RollGeneratedItemId = (short)(i + 1);
            }

            await rollGeneratedItemDao.TryDeleteAsync((await rollGeneratedItemDao.LoadAllAsync()).Select(r => r.RollGeneratedItemId).ToList()).OrThrowAsync();
            await itemDao.TryInsertOrUpdateAsync(boxes).OrThrowAsync();
            await rollGeneratedItemDao.TryInsertOrUpdateAsync(rolls).OrThrowAsync();
            logger.LogInformation(logLanguage[LogLanguageKey.BOX_CONTENTS_PARSED], boxes.Count, rolls.Count);
        }

        // Item.dat gives the simple boxes of the Act 4 raids the number that partner skins have.
        private static bool IsRaidReward(ItemDto item) => item.Effect is ItemEffectType.SimpleRaidBox or ItemEffectType.ApplySkinPartner
            or ItemEffectType.LegendaryRaidBox or ItemEffectType.PhenomenalRaidBox
            or ItemEffectType.LegendaryHardcoreAct4RaidBox or ItemEffectType.PhenomenalHardcoreAct4RaidBox
            or ItemEffectType.LegendaryAct4RaidBox;

        // Raid number 0 is also what boxes outside any raid carry, so it never names a raid here.
        private static BoxContent? RaidBoxOf(ItemDto item) =>
            item.EffectValue > 0 && (item.Effect == ItemEffectType.SimpleRaidBox || item is { Effect: ItemEffectType.BoxEffect, ItemType: ItemType.Box })
                ? BoxContents.Raids.GetValueOrDefault(item.EffectValue)
                : null;

        private static BoxContent? RarityRaidBoxOf(ItemDto item)
        {
            var (raidBox, rare) = item.Effect switch
            {
                ItemEffectType.LegendaryRaidBox => (RaidBoxByNumber(item.EffectValue), BoxContents.LegendaryRare),
                ItemEffectType.PhenomenalRaidBox => (RaidBoxByNumber(item.EffectValue), BoxContents.PhenomenalRare),
                ItemEffectType.LegendaryHardcoreAct4RaidBox => (BoxOf(BoxContents.HardcoreAct4RaidBoxes, item.EffectValue), BoxContents.LegendaryRare),
                ItemEffectType.PhenomenalHardcoreAct4RaidBox => (BoxOf(BoxContents.HardcoreAct4RaidBoxes, item.EffectValue), BoxContents.PhenomenalRare),
                ItemEffectType.LegendaryAct4RaidBox => (BoxOf(BoxContents.Act4RaidBoxes, item.EffectValue), BoxContents.LegendaryRare),
                _ => (null, (sbyte)0),
            };
            return raidBox is null ? null : raidBox with { Effect = ItemEffectType.BoxEffect, Design = 0, IsRaidBox = true, Rare = rare };
        }

        private static BoxContent? RaidBoxByNumber(int raid) => raid == 0
            ? BoxContents.All.GetValueOrDefault(BoxContents.MotherCubyRaidBox)
            : BoxContents.Raids.GetValueOrDefault(raid);

        private static BoxContent? BoxOf(IReadOnlyDictionary<int, short> boxes, int raid) =>
            boxes.TryGetValue(raid, out var vnum) ? BoxContents.All.GetValueOrDefault(vnum) : null;
    }
}
