//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.Database;
using NosCore.Database.Entities;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.QuestCheck;

// One way to get an item, and the items it takes.
public sealed record ItemSource(int Item, IReadOnlyCollection<int> Takes);

// What a player can meet, get and enter. A number an instance script holds counts as met there, and as obtainable
// unless it names a room or a creature.
public sealed partial record QuestWorld(
    HashSet<int> Creatures,
    HashSet<int> Items,
    HashSet<int> ProducedItems,
    HashSet<int> Fish,
    HashSet<int> TimeSpaces,
    HashSet<int> Raids)
{
    private static readonly HashSet<BCardEffect> Summons =
    [
        BCardEffect.SummonsSummonUponDeath, BCardEffect.SummonsSummonUponDeathChance, BCardEffect.SummonsSummons,
        BCardEffect.SummonsSummonningChance, BCardEffect.SummonMonsterOnDefence, BCardEffect.SummonTwoMonstersOnDefence,
        BCardEffect.CountSummon, BCardEffect.CountSummonChance, BCardEffect.SummonSkillCallAdd, BCardEffect.SummonSkillCallSecondAdd,
    ];

    public static async Task<QuestWorld> LoadAsync(NosCoreContext database, string instancesFolder)
    {
        var scripts = Directory.GetFiles(instancesFolder, "*.csx").Select(file => (Name: Path.GetFileName(file), Text: File.ReadAllText(file))).ToList();
        var inScripts = scripts.SelectMany(script => Number().Matches(script.Text)).Select(Parse).ToHashSet();
        var itemsInScripts = scripts.SelectMany(script => ItemNumbers(script.Text)).ToHashSet();

        var placed = (await database.Set<MapMonster>().Where(m => !m.IsDisabled).Select(m => (int)m.VNum).ToListAsync())
            .Concat(await database.Set<MapNpc>().Where(n => !n.IsDisabled).Select(n => (int)n.VNum).ToListAsync()).ToHashSet();
        var waves = await database.Set<NpcMonster>().Where(m => m.SummonsForQuestId != null)
            .Select(m => new { m.NpcMonsterVNum, m.SpawnMobOrColor }).ToListAsync();
        var summonLines = await database.Set<BCard>()
            .Select(card => new BCardDto { Type = card.Type, SubType = card.SubType, SecondData = card.SecondData }).ToListAsync();

        var recipes = await database.Set<Recipe>()
            .Select(r => new { r.ItemVNum, r.MapNpcId, r.ScrollVNum, Materials = r.RecipeItem.Select(m => (int)m.ItemVNum).ToList() }).ToListAsync();
        var funnels = await database.Set<Item>().Where(i => i.Effect == ItemEffectType.SuctionFunnel)
            .Select(i => new { i.VNum, i.EffectValue }).ToListAsync();
        var boxes = await database.Set<RollGeneratedItem>().Select(r => new { r.OriginalItemVNum, r.ItemGeneratedVNum }).ToListAsync();
        var questItems = await database.Set<QuestObjective>()
            .Where(o => o.Quest.QuestType == QuestType.Collect || o.Quest.QuestType == QuestType.CollectInRaid || o.Quest.QuestType == QuestType.CollectInTs)
            .Select(o => o.SecondData ?? 0).ToListAsync();

        var catches = await database.Set<FishingCatch>()
            .Where(row => database.Set<FishingSpot>().Any(spot => spot.FishingGroundId == row.FishingGroundId))
            .Select(row => new { row.ItemVNum, row.IsExtra }).ToListAsync();

        var prizes = await database.Set<QuestQuestReward>()
            .Where(q => q.QuestReward.RewardType == QuestRewardType.EtcMainItem || q.QuestReward.RewardType == QuestRewardType.WearItem
                || q.QuestReward.RewardType == QuestRewardType.ClassItem || q.QuestReward.RewardType == QuestRewardType.ConsecutiveItem)
            .Select(q => new { q.QuestId, q.QuestReward.Data, q.QuestReward.SecondData, q.QuestReward.ThirdData, q.QuestReward.FourthData }).ToListAsync();
        var prizesByQuest = prizes.ToLookup(q => q.QuestId,
            q => new[] { q.Data, q.SecondData ?? 0, q.ThirdData ?? 0, q.FourthData ?? 0 });

        var world = new QuestWorld(
            Creatures:
            [
                .. placed, .. inScripts,
                .. waves.Where(giver => placed.Contains(giver.NpcMonsterVNum) || inScripts.Contains(giver.NpcMonsterVNum)).Select(giver => giver.SpawnMobOrColor),
                .. summonLines.Where(card => Summons.Contains(card.Effect())).Select(card => card.SecondData),
                .. await database.Set<InstantCombatMonster>().Select(m => (int)m.NpcMonsterVNum).ToListAsync(),
                .. await database.Set<ItemSummon>().Select(s => (int)s.NpcMonsterVNum).ToListAsync(),
                .. await database.Set<SkillSummon>().Select(s => (int)s.NpcMonsterVNum).ToListAsync(),
            ],
            Items:
            [
                .. itemsInScripts, .. questItems, .. catches.Select(row => (int)row.ItemVNum),
                .. await database.Set<Drop>().Select(d => (int)d.VNum).ToListAsync(),
                .. await database.Set<ShopItem>().Select(s => (int)s.ItemVNum).ToListAsync(),
                .. await database.Set<ScriptRunReward>().Select(r => (int)(r.ItemVNum ?? 0)).ToListAsync(),
                .. await database.Set<MinigameReward>().Select(r => (int)r.ItemVNum).ToListAsync(),
                .. await database.Set<NpcExchange>().Select(e => (int)e.ItemVNum).ToListAsync(),
                .. await database.Set<NpcExchange>().Select(e => (int)(e.BonusItemVNum ?? 0)).ToListAsync(),
                .. await database.Set<InstantCombatDrop>().Select(d => (int)d.ItemVNum).ToListAsync(),
            ],
            ProducedItems: recipes.Select(r => (int)r.ItemVNum).ToHashSet(),
            Fish: catches.Where(row => !row.IsExtra).Select(row => (int)row.ItemVNum).ToHashSet(),
            TimeSpaces: InstanceIds("timespace-"),
            Raids: InstanceIds("raid-"));

        var rules = new QuestRules(world);
        return world.With(
        [
            .. recipes.Select(r => new ItemSource(r.ItemVNum, r.MapNpcId == null && r.ScrollVNum is { } scroll ? [scroll, .. r.Materials] : r.Materials)),
            .. funnels.Select(funnel => new ItemSource(funnel.EffectValue, [funnel.VNum])),
            .. boxes.Select(box => new ItemSource(box.ItemGeneratedVNum, [box.OriginalItemVNum])),
            .. from quest in await LoadQuestsAsync(database)
               let blockers = rules.BlockersOf(quest)
               where !blockers.Any(b => b.Kind is Missing.TimeSpace or Missing.Raid or Missing.Rule)
               let asked = QuestRules.ItemsHandedIn(quest).ToList()
               from item in prizesByQuest[quest.Id].SelectMany(prize => prize).Distinct()
               select new ItemSource(item, asked),
        ]);

        HashSet<int> InstanceIds(string prefix) => scripts.Where(script => script.Name.StartsWith(prefix))
            .Select(script => InstanceId().Match(script.Text)).Where(match => match.Success)
            .Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)).ToHashSet();
    }

    // Adds what can be made, unpacked or won, as long as all it takes can be had as well.
    public QuestWorld With(IReadOnlyCollection<ItemSource> sources)
    {
        var items = Items.ToHashSet();
        int before;
        do
        {
            before = items.Count;
            items.UnionWith(sources.Where(source => source.Takes.All(items.Contains)).Select(source => source.Item).ToList());
        }
        while (items.Count > before);

        return this with { Items = items };
    }

    public static IEnumerable<int> ItemNumbers(string script)
    {
        var placed = RoomOrCreature().Matches(script).Select(match => match.Groups[1].Value).ToHashSet();
        var others = Constant().Replace(RoomOrCreature().Replace(script, ""),
            constant => placed.Contains(constant.Groups[1].Value) ? "" : constant.Value);
        return Number().Matches(others).Select(Parse);
    }

    public static async Task<IReadOnlyList<CheckedQuest>> LoadQuestsAsync(NosCoreContext database)
    {
        var titles = (await database.Set<I18NQuest>().Where(t => t.RegionType == RegionType.EN).ToListAsync())
            .GroupBy(t => t.Key).ToDictionary(t => t.Key, t => t.First().Text);
        var quests = await database.Set<Quest>().Include(q => q.QuestObjective).AsNoTracking().ToListAsync();

        var unlocks = quests.Where(q => q.RequiredQuestId != null).ToLookup(q => q.RequiredQuestId, q => q.QuestId);

        return quests.OrderBy(q => q.QuestId).Select(q => new CheckedQuest(q.QuestId, titles.GetValueOrDefault(q.Title, q.Title), q.QuestType,
            q.LevelMin,
            [.. new[] { q.NextQuestId, q.SwordsmanNextQuestId, q.ArcherNextQuestId, q.MageNextQuestId, q.MartialArtistNextQuestId }.OfType<short>()
                .Union(unlocks[q.QuestId])],
            q.QuestObjective.OrderBy(o => o.Position).Select(o => new QuestObjectiveDto
            {
                FirstData = o.FirstData, SecondData = o.SecondData, ThirdData = o.ThirdData, FourthData = o.FourthData
            }).ToList())).ToList();
    }

    public static async Task<IReadOnlyDictionary<(Missing Kind, int VNum), string>> LoadNamesAsync(NosCoreContext database)
    {
        var names = new Dictionary<(Missing, int), string>();
        foreach (var creature in await database.Set<NpcMonster>().Join(database.Set<I18NNpcMonster>().Where(t => t.RegionType == RegionType.EN),
                     m => m.Name, t => t.Key, (m, t) => new { m.NpcMonsterVNum, t.Text }).ToListAsync())
        {
            names[(Missing.Monster, creature.NpcMonsterVNum)] = names[(Missing.Npc, creature.NpcMonsterVNum)] = creature.Text;
        }

        foreach (var item in await database.Set<Item>().Join(database.Set<I18NItem>().Where(t => t.RegionType == RegionType.EN),
                     i => i.Name, t => t.Key, (i, t) => new { i.VNum, t.Text }).ToListAsync())
        {
            names[(Missing.Item, item.VNum)] = names[(Missing.Recipe, item.VNum)] = item.Text;
        }

        return names;
    }

    private static int Parse(Match number) => int.TryParse(number.Value, CultureInfo.InvariantCulture, out var value) ? value : 0;

    [GeneratedRegex(@"\b\d+\b")]
    private static partial Regex Number();

    [GeneratedRegex(@"\b\w*(?:Room|Monster|Npc|Pack)\(\s*(\w+)")]
    private static partial Regex RoomOrCreature();

    [GeneratedRegex(@"const \w+ (\w+) = \d+;")]
    private static partial Regex Constant();

    [GeneratedRegex(@":\s*base\((\d+)")]
    private static partial Regex InstanceId();
}
