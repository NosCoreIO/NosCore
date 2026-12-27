//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.SkillPointService;
using NosCore.Core.Configuration;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using VerifyMSTest;
using static NosCore.Shared.Enumerations.CharacterClassType;

namespace NosCore.GameObject.Tests.Services.CharacterService
{
    // Creates a character of each class in each way world.yml offers, and changes an Adventurer's class, then writes what
    // each one holds into the documentation. A start that lacks what the others of its table have needs its reason here.
    [TestClass]
    public class StartingCharacterTests : VerifyBase
    {
        private const byte ClassChangeLevel = 15;
        private const byte ClassChangeJobLevel = 20;

        private const string Introduction = """
            # What a new character holds

            Generated from `configuration/world.yml` by `StartingCharacterTests`, which creates each character and loads it into
            the game. It fails when a start holds gear its class or level cannot wear, a weapon without its ammunition, a weaker
            training course than its class can learn below its level (none has a Breeding Technique), or not its full HP and MP.


            """;

        private enum Start
        {
            Created,
            CreatedWithEveryClassOpen,
            ClassChange
        }

        private static readonly (Start Start, string Title, CharacterClassType[] Classes)[] Tables =
        [
            (Start.Created, "Created on the character screen", [Adventurer, Swordsman, Archer, Mage, MartialArtist]),
            (Start.CreatedWithEveryClassOpen, "Created with `AllClassAvailableOnCreate`", [Swordsman, Archer, Mage, MartialArtist]),
            (Start.ClassChange, "An Adventurer who takes a class: what the change gives", [Swordsman, Archer, Mage])
        ];

        private static readonly (string Row, Start Start, CharacterClassType[] Classes, string Why)[] Reasons =
        [
            ("Side", Start.Created, [Adventurer], "An Adventurer joins a side with a class."),
            ("Reputation", Start.Created, [Adventurer], "An Adventurer earns it."),
            ("Reputation", Start.Created, [MartialArtist], "No recording shows a Martial Artist's."),
            ("Time-spaces cleared", Start.Created, [Adventurer], "An Adventurer plays them."),
            ("Time-spaces cleared", Start.Created, [MartialArtist], "No recording shows a Martial Artist's."),
            ("Quests besides the story", Start.Created, [Adventurer, Swordsman, Archer, Mage], "Only a Martial Artist has a class quest."),
            ("Quests besides the story", Start.CreatedWithEveryClassOpen, [Swordsman, Archer, Mage], "Only a Martial Artist has a class quest."),
            ("Ammunition", Start.Created, [Mage, MartialArtist], "Their weapons take none."),
            ("Ammunition", Start.CreatedWithEveryClassOpen, [Mage, MartialArtist], "Their weapons take none."),
            ("Ammunition", Start.ClassChange, [Mage], "Their weapons take none."),
            ("Specialist cards", Start.Created, [Adventurer], "An Adventurer cannot use one."),
            ("Specialist cards", Start.Created, [MartialArtist], "The Martial Artist's starter pack has none."),
            ("Fairies", Start.Created, [Adventurer], "The story gives the first one."),
            ("Gloves and boots", Start.Created, [Adventurer], "The story gives the first ones."),
            ("Amulets", Start.Created, [Adventurer, Swordsman, Archer, Mage], "Only the Martial Artist's starter pack has them."),
            ("Amulets", Start.CreatedWithEveryClassOpen, [Swordsman, Archer, Mage], "Only the Martial Artist's starter pack has them."),
            ("Potions and snacks", Start.Created, [Swordsman, Archer, Mage], "The recorded ones have none."),
            ("Potions and snacks", Start.CreatedWithEveryClassOpen, [Swordsman, Archer, Mage], "The recorded one has none."),
            ("Training courses", Start.Created, [Adventurer], "The tutorial teaches the first ones."),
        ];

        // The recorded characters lack these although their class and level allow them.
        private static readonly (Start Start, CharacterClassType Class, short Course)[] CoursesNotGiven =
        [
            (Start.Created, Mage, 21), (Start.Created, Mage, 25)
        ];

        // No recorded character has one of these.
        private const short BreedingTechnique = 3;

        private static readonly IConfigurationRoot Configuration =
            new ConfigurationBuilder().AddYamlFile(Path.Combine(AppContext.BaseDirectory, "configuration", "world.yml")).Build();

        [TestMethod]
        public async Task TheDocumentationShowsWhatEachStartHolds()
        {
            var page = new StringBuilder(Introduction);
            var problems = new List<string>();
            var unused = Reasons.SelectMany(r => r.Classes.Select(c => (r.Row, r.Start, Class: c))).ToHashSet();
            foreach (var (start, title, classes) in Tables)
            {
                var held = new Dictionary<CharacterClassType, Dictionary<string, string>>();
                foreach (var characterClass in classes)
                {
                    held[characterClass] = await StartAsync(start, characterClass, problem => problems.Add($"{characterClass}, {start}: {problem}"));
                }

                page.Append($"## {title}\n\n| | {string.Join(" | ", classes)} | Why not all |\n|---|{string.Concat(classes.Select(_ => "---|"))}---|\n");
                foreach (var row in held.Values.First().Keys.Where(row => held.Values.Any(h => h[row] != "")))
                {
                    var lacking = classes.Where(c => held[c][row] == "").ToList();
                    problems.AddRange(lacking.Where(c => !unused.Remove((row, start, c))).Select(c => $"{c}, {start}: nothing under \"{row}\", and no reason given"));
                    var why = Reasons.Where(r => r.Row == row && r.Start == start && r.Classes.Intersect(lacking).Any()).Select(r => r.Why).Distinct();
                    page.Append($"| {row} | {string.Join(" | ", classes.Select(c => held[c][row]))} | {string.Join(" ", why)} |\n");
                }

                page.Append('\n');
            }

            Assert.AreEqual("", string.Join("\n", problems));
            Assert.AreEqual("", string.Join(", ", unused), "these starts are not lacking anything there: take their reason out");
            await Verify(page.ToString(), "md").UseDirectory("../../../../documentation").UseFileName("starting-characters");
        }

        private static async Task<Dictionary<string, string>> StartAsync(Start start, CharacterClassType characterClass, Action<string> report)
        {
            var world = await WorldAsync();
            world.WorldConfiguration.Value.AllClassAvailableOnCreate = start == Start.CreatedWithEveryClassOpen;
            var session = world.SignInAgain(await world.CreateSessionAsync());
            await world.Create<CharacterCreationService>().CreateAsync(session,
                new CharacterCreationRequest("Starter", 2, start == Start.ClassChange ? Adventurer : characterClass, default, default, default));
            var created = (await world.CharacterDao.FirstOrDefaultAsync(c => c.Name == "Starter"))
                .NotNull($"{characterClass}, {start}: the creation was refused");
            var place = $"map {created.MapId} ({created.MapX}, {created.MapY})";
            var character = await world.Create<ICharacterLoadService>().LoadAsync(session, created);
            if (start == Start.ClassChange)
            {
                character.Level = ClassChangeLevel;
                character.JobLevel = ClassChangeJobLevel;
                character.Inventory.Clear();
                await world.Create<ClassChangeService>().ChangeClassAsync(session, characterClass);
                character = session.Character;
            }

            var rows = start == Start.ClassChange ? [] : await JourneyAsync(world, character, place, created.CharacterId, report);
            Describe(world, character, rows, report);
            ReportUnwearableGear(character, report);
            if (start != Start.ClassChange)
            {
                rows["Training courses"] = Courses(character, start, report);
            }

            return rows;
        }

        private static async Task<TestWorld> WorldAsync()
        {
            var world = await TestWorld.CreateAsync();
            var configuration = world.WorldConfiguration.Value;
            Configuration.GetSection(nameof(configuration.BasicEquipments)).Bind(configuration.BasicEquipments);
            Configuration.GetSection(nameof(configuration.BasicSkills)).Bind(configuration.BasicSkills);
            Configuration.GetSection(nameof(configuration.StartingStories)).Bind(configuration.StartingStories);
            configuration.BackpackSize = Configuration.GetValue<byte>(nameof(configuration.BackpackSize));

            world.ItemList.Clear();
            world.ItemList.AddRange(StartingGameData.Items());
            world.Inject(StartingGameData.Skills());
            world.Inject(new List<ScriptedInstanceDto>
            {
                new() { ScriptedInstanceId = 1, TimeSpaceId = 1, LevelMinimum = 1, Type = ScriptedInstanceType.TimeSpace }
            });
            world.UseReal<IRespawnService, RespawnService>().UseReal<ISkillService, GameObject.Services.SkillService.SkillService>()
                .UseReal<IVitalityService, VitalityService>();
            foreach (var place in configuration.StartingStories.Values.SelectMany(s => s.Values).Select(s => s.Place).OfType<StartingPlace>()
                         .DistinctBy(p => p.MapId))
            {
                await world.MapInstanceGeneratorService.AddMapInstanceAsync(world.MapInstanceGeneratorService.CreateMapInstance(
                    new GameObject.Map.Map { MapId = place.MapId, NameI18NKey = "start", Data = [100, 0, 100, 0, .. new byte[100 * 100]] },
                    Guid.NewGuid(), false, MapInstanceType.BaseMapInstance));
            }

            return world;
        }

        private static async Task<Dictionary<string, string>> JourneyAsync(TestWorld world, PlayerComponentBundle character, string place,
            long characterId, Action<string> report)
        {
            if (character.Hp != character.MaxHp || character.Mp != character.MaxMp)
            {
                report($"starts with {character.Hp}/{character.MaxHp} HP and {character.Mp}/{character.MaxMp} MP");
            }

            var quests = new List<short>();
            var questService = world.Freeze<Mock<IQuestService>>();
            questService.Setup(q => q.AddQuestAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<QuestActionType>(), It.IsAny<short>()))
                .Callback((PlayerComponentBundle _, QuestActionType _, short quest) => quests.Add(quest)).ReturnsAsync(true);
            world.Inject(Enumerable.Range(1, 30).Select(chapter => new ScriptDto
            {
                Id = Guid.NewGuid(), ScriptId = (byte)chapter, ScriptStepId = 1, StepType = "talk"
            }).ToList());
            await world.Create<StoryScriptService>().RunScriptAsync(character);
            var cleared = await world.CompletedTimeSpaceDao.Where(t => t.CharacterId == characterId).ToListAsync();

            return new Dictionary<string, string>
            {
                ["Level, job level"] = $"{character.Level}, {character.JobLevel}",
                ["Place"] = place,
                ["Side"] = character.Faction == FactionType.Neutral ? "" : $"{character.Faction}",
                ["Reputation"] = character.Reputation == 0 ? "" : $"{character.Reputation}",
                ["Story chapter"] = $"{character.Script?.ScriptId}",
                ["Quests besides the story"] = string.Join(", ", quests),
                ["Time-spaces cleared"] = cleared.Count == 0 ? "" : $"those below level {character.Level}",
                ["HP, MP before gear and course bonuses"] = $"{character.MaxHp}, {character.MaxMp}",
                ["Specialist points"] = $"{character.SpPoint} + {character.SpAdditionPoint}",
            };
        }

        private static void Describe(TestWorld world, PlayerComponentBundle character, Dictionary<string, string> rows, Action<string> report)
        {
            var points = character.RemainingSkillPoints(world.Create<ISkillPointService>());
            if (points < 0)
            {
                report($"has {points} skill points");
            }

            rows["Skill points"] = $"{points}";
            var items = character.Inventory.Values.OrderBy(i => i.Type).ThenBy(i => i.Slot).ToList();
            var champion = items.Where(i => i.ItemInstance.Item.IsHeroic).ToList();
            var ordinary = items.Except(champion).ToList();
            rows["Main weapon"] = Gear(ordinary, EquipmentType.MainWeapon);
            rows["Second weapon"] = Gear(ordinary, EquipmentType.SecondaryWeapon);
            rows["Armour"] = Gear(ordinary, EquipmentType.Armor);
            rows["Ammunition"] = List(ordinary.Where(i => i.ItemInstance.Item.ItemType == ItemType.Ammo));
            rows["Specialist cards"] = Gear(ordinary, EquipmentType.Sp);
            rows["Fairies"] = Gear(ordinary, EquipmentType.Fairy);
            rows["Gloves and boots"] = Gear(ordinary, EquipmentType.Gloves, EquipmentType.Boots);
            rows["Amulets"] = Gear(ordinary, EquipmentType.Amulet);
            rows["Champion gear"] = List(champion);
            rows["Potions and snacks"] = List(ordinary.Where(i => i.ItemInstance.Item.ItemType is ItemType.Potion or ItemType.Snack));
            rows["Class skills"] = string.Join(", ", character.Skills.Values.Where(s => !s.Skill.IsPassive())
                .OrderBy(s => s.Skill.CastId).Select(s => s.Skill.NameI18NKey));
        }

        private static string Gear(IEnumerable<InventoryItemInstance> items, params EquipmentType[] slots) =>
            List(items.Where(i => IsGear(i) && slots.Contains(i.ItemInstance.Item.EquipmentSlot)));

        private static bool IsGear(InventoryItemInstance item) =>
            item.ItemInstance.Item.ItemType is ItemType.Weapon or ItemType.Armor or ItemType.Fashion or ItemType.Jewelery or ItemType.Specialist;

        private static string List(IEnumerable<InventoryItemInstance> items) => string.Join("<br>", items.Select(Text));

        private static string Text(InventoryItemInstance held)
        {
            var item = held.ItemInstance;
            var words = new List<string> { $"{item.Item.NameI18NKey}{(item.Amount > 1 ? $" x{item.Amount}" : "")}{(item.Upgrade > 0 ? $" +{item.Upgrade}" : "")}" };
            words.AddRange(new (bool Applies, string Word)[]
            {
                (item.Rare != 0, $"rare {item.Rare}"),
                (item is SpecialistInstance, $"level {(item as SpecialistInstance)?.SpLevel}"),
                (item.IsLimited, "limited"),
                (item.BoundCharacterId != null, "bound"),
                (held.Type == NoscorePocketType.Wear, "worn")
            }.Where(w => w.Applies).Select(w => w.Word));
            return string.Join(", ", words);
        }

        private static void ReportUnwearableGear(PlayerComponentBundle character, Action<string> report)
        {
            var items = character.Inventory.Values.Select(i => i.ItemInstance).ToList();
            foreach (var item in items.Select(i => i.Item))
            {
                if (!item.FitsClass(character.Class))
                {
                    report($"cannot wear {item.NameI18NKey}, which is for another class");
                }

                if ((!item.IsHeroic && item.LevelMinimum > character.Level) || item.LevelJobMinimum > character.JobLevel)
                {
                    report($"cannot wear {item.NameI18NKey} yet");
                }

                if (item.AmmunitionVNum > 0 && items.All(i => i.ItemVNum != item.AmmunitionVNum))
                {
                    report($"has no ammunition for {item.NameI18NKey}");
                }
            }
        }

        private static string Courses(PlayerComponentBundle character, Start start, Action<string> report)
        {
            var known = character.Skills.Values.Select(s => s.Skill).Where(s => s.IsPassive()).ToList();
            foreach (var kind in StartingGameData.Skills().Where(s => s.IsPassive() && s.CastId != BreedingTechnique).GroupBy(s => s.CastId))
            {
                var best = kind.Where(c => RequiredLevel(c, character.Class) is > 0 and var level && level < character.Level)
                    .MaxBy(c => RequiredLevel(c, character.Class));
                var held = known.SingleOrDefault(c => c.CastId == kind.Key);
                if (best?.SkillVNum != held?.SkillVNum && !CoursesNotGiven.Contains((start, character.Class, best?.SkillVNum ?? 0)))
                {
                    report($"knows {held?.NameI18NKey ?? "no course"} where {best?.NameI18NKey ?? "no course"} is expected");
                }
            }

            return string.Join("<br>", known.OrderBy(c => c.CastId).Select(c => c.NameI18NKey));
        }

        private static byte RequiredLevel(SkillDto course, CharacterClassType characterClass) =>
            course is { MinimumSwordmanLevel: 0, MinimumArcherLevel: 0, MinimumMagicianLevel: 0 } ? course.MinimumAdventurerLevel : characterClass switch
            {
                Swordsman => course.MinimumSwordmanLevel,
                Archer => course.MinimumArcherLevel,
                Mage => course.MinimumMagicianLevel,
                _ => course.MinimumAdventurerLevel
            };
    }
}
