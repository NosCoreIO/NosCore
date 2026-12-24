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
using NosCore.Data.StaticEntities;
using NosCore.Database;
using NosCore.Database.Entities;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;

namespace NosCore.QuestCheck;

// What a player can meet, get and enter. A number any instance script holds counts as met and obtainable there, so
// a quest is only listed when nothing at all mentions what it asks for.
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

        var placed = (await database.Set<MapMonster>().Where(m => !m.IsDisabled).Select(m => (int)m.VNum).ToListAsync())
            .Concat(await database.Set<MapNpc>().Where(n => !n.IsDisabled).Select(n => (int)n.VNum).ToListAsync()).ToHashSet();
        var waves = await database.Set<NpcMonster>().Where(m => m.SummonsForQuestId != null)
            .Select(m => new { m.NpcMonsterVNum, m.SpawnMobOrColor }).ToListAsync();
        var summonLines = await database.Set<BCard>()
            .Select(card => new BCardDto { Type = card.Type, SubType = card.SubType, SecondData = card.SecondData }).ToListAsync();

        var recipes = (await database.Set<Recipe>().Select(r => (int)r.ItemVNum).ToListAsync()).ToHashSet();
        var questItems = await database.Set<QuestObjective>()
            .Where(o => o.Quest.QuestType == QuestType.Collect || o.Quest.QuestType == QuestType.CollectInRaid || o.Quest.QuestType == QuestType.CollectInTs)
            .Select(o => o.SecondData ?? 0).ToListAsync();

        var catches = await database.Set<FishingCatch>()
            .Where(row => database.Set<FishingSpot>().Any(spot => spot.FishingGroundId == row.FishingGroundId))
            .Select(row => new { row.ItemVNum, row.IsExtra }).ToListAsync();

        var rewards = await database.Set<QuestReward>()
            .Where(r => r.RewardType == QuestRewardType.EtcMainItem || r.RewardType == QuestRewardType.WearItem
                || r.RewardType == QuestRewardType.ClassItem || r.RewardType == QuestRewardType.ConsecutiveItem)
            .Select(r => new { r.Data, r.SecondData, r.ThirdData, r.FourthData }).ToListAsync();

        return new QuestWorld(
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
                .. inScripts, .. recipes, .. questItems, .. catches.Select(row => (int)row.ItemVNum),
                .. await database.Set<Drop>().Select(d => (int)d.VNum).ToListAsync(),
                .. await database.Set<ShopItem>().Select(s => (int)s.ItemVNum).ToListAsync(),
                .. await database.Set<RollGeneratedItem>().Select(r => (int)r.ItemGeneratedVNum).ToListAsync(),
                .. rewards.SelectMany(r => new[] { r.Data, r.SecondData ?? 0, r.ThirdData ?? 0, r.FourthData ?? 0 }),
                .. await database.Set<ScriptRunReward>().Select(r => (int)(r.ItemVNum ?? 0)).ToListAsync(),
                .. await database.Set<MinigameReward>().Select(r => (int)r.ItemVNum).ToListAsync(),
                .. await database.Set<NpcExchange>().Select(e => (int)e.ItemVNum).ToListAsync(),
                .. await database.Set<NpcExchange>().Select(e => (int)(e.BonusItemVNum ?? 0)).ToListAsync(),
                .. await database.Set<InstantCombatDrop>().Select(d => (int)d.ItemVNum).ToListAsync(),
            ],
            ProducedItems: recipes,
            Fish: catches.Where(row => !row.IsExtra).Select(row => (int)row.ItemVNum).ToHashSet(),
            TimeSpaces: InstanceIds("timespace-"),
            Raids: InstanceIds("raid-"));

        HashSet<int> InstanceIds(string prefix) => scripts.Where(script => script.Name.StartsWith(prefix))
            .Select(script => InstanceId().Match(script.Text)).Where(match => match.Success)
            .Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)).ToHashSet();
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

    [GeneratedRegex(@":\s*base\((\d+)")]
    private static partial Regex InstanceId();
}
