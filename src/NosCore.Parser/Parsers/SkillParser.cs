//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers.Generic;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    public class SkillParser(IDao<BCardDto, int> bCardDao, IDao<ComboDto, int> comboDao,
        IDao<SkillDto, short> skillDao, ILoggerFactory loggerFactory, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertSkillsAsync(input.Folder);

        private const byte SpecialistSkillClass = 32;
        private const short SkillsUnlockedAtOnce = 5;
        private const short LastLevelledCastId = 10;
        private const int LevelsPerUnlock = 4;
        // DATA c4 holds 999 when the skill's level requirement is a champion level.
        private const string ChampionLevelMarker = "999";

        // The Adventurer's skills cannot be told apart by class: Skill.dat files them under class 0
        // with every emote, course, shop action and passive. 209 is Capture, the pet catcher every
        // new character gets. 211 and 212 are excluded on purpose: the file calls them "Ultra Super
        // Cheating Skill" and "Admin Cheating Skill". 300 to 306 are upgrades of the
        // others; 301 comes with the opening story, the rest are bought from a teacher.
        private static readonly HashSet<short> AdventurerSkills = [200, 201, 202, 203, 204, 205, 206, 207, 208, 209, 210, 301];

        // The job levels the game teaches these at, one skill each: later than the level the file asks for.
        private static readonly Dictionary<short, byte> TaughtAtJobLevel = new()
        {
            [203] = 5,
            [210] = 6,
            [205] = 13,
            [207] = 14,
            [208] = 15,
            // The Angler card's
            [967] = 3,
            [968] = 6,
            [970] = 10,
            [971] = 15,
            [1006] = 20,
            [1007] = 25,
            [1008] = 25,
            [CastLinePro] = 45,
        };

        private const short HuntingFalconAttack = 1249;
        private const short Meditation = 1096;
        private const short GrowthShield = 896;
        private const short CastLine = 797;
        private const short ReelIn = 798;
        private const short CastLinePro = 1009;

        // After CELL's thirty triples: 1 centres the cells on the target instead of the caster.
        private const int CellAnchorField = 94;

        private readonly ILogger<SkillParser> _logger = loggerFactory.CreateLogger<SkillParser>();

        private const int DataC1 = 2;
        private const int DataC2 = 3;
        private const int DataC3 = 4;

        private sealed record CourseCard(BCardEffect Effect, int DataField, int Multiplier = 1, int Divisor = 1);

        private static readonly CourseCard[] MeleeTome =
        [
            new(BCardEffect.AttackPowerMeleeAttacksIncreased, DataC2),
            new(BCardEffect.DefenceMeleeIncreased, DataC2, Divisor: 2),
        ];

        private static readonly CourseCard[] RangedTome =
        [
            new(BCardEffect.AttackPowerRangedAttacksIncreased, DataC2),
            new(BCardEffect.DefenceRangedIncreased, DataC2, Divisor: 2),
            new(BCardEffect.TargetAllHitRateIncreased, DataC2, Multiplier: 2),
            new(BCardEffect.DodgeAndDefencePercentDodgeIncreased, DataC2),
        ];

        private static readonly CourseCard[] MagicTome =
        [
            new(BCardEffect.AttackPowerMagicalAttacksIncreased, DataC2),
            new(BCardEffect.DefenceMagicalIncreased, DataC2, Divisor: 2),
        ];

        private static readonly CourseCard[] AttackAndDefenceTome =
        [
            new(BCardEffect.AttackPowerAllAttacksIncreased, DataC2),
            new(BCardEffect.DefenceAllIncreased, DataC3),
        ];

        // A training course or tome has no BASIC line: its TYPE cast id names what it raises and
        // its DATA fields carry the amounts. Courses 4 to 9 keep the amount in DATA c1; the tomes
        // from 19 on keep their tier there, the amount in c2 and a second amount in c3. Where a
        // tome raises several stats from one amount, the ratios are the ones its tooltip lists.
        private static readonly Dictionary<short, CourseCard[]> CourseEffects = new()
        {
            [4] = [new(BCardEffect.MaxHpmpMaximumHpIncreased, DataC1)],
            [5] = [new(BCardEffect.MaxHpmpMaximumMpIncreased, DataC1)],
            [6] = [new(BCardEffect.AttackPowerAllAttacksIncreased, DataC1)],
            [7] = [new(BCardEffect.DefenceAllIncreased, DataC1)],
            [8] = [new(BCardEffect.RecoveryHpRecoveryIncreased, DataC1)],
            [9] = [new(BCardEffect.RecoveryMpRecoveryIncreased, DataC1)],
            [19] = [new(BCardEffect.LeonaPassiveSkillAttackIncreasedInPvp, DataC2)],
            [20] = [new(BCardEffect.LeonaPassiveSkillDefenceIncreasedInPvp, DataC2)],
            [21] = MeleeTome,
            [22] = RangedTome,
            [23] = MagicTome,
            [24] = [new(BCardEffect.MaxHpmpMaximumHpIncreased, DataC2)],
            [25] = [new(BCardEffect.MaxHpmpMaximumMpIncreased, DataC2)],
            [26] = [new(BCardEffect.DefenceAllIncreased, DataC2)],
            [27] = [new(BCardEffect.AttackPowerAllAttacksIncreased, DataC2)],
            [28] = [new(BCardEffect.ElementResistanceAllIncreased, DataC2)],
            [29] = [new(BCardEffect.ItemExpIncreased, DataC2)],
            [30] = [new(BCardEffect.ItemIncreaseEarnedGold, DataC2)],
            [31] = [new(BCardEffect.MaxHpmpMaximumHpIncreased, DataC2)],
            [32] = RangedTome,
            [33] = MagicTome,
            [34] = MeleeTome,
            [35] = [new(BCardEffect.MaxHpmpMaximumMpIncreased, DataC2)],
            [36] = AttackAndDefenceTome,
            [37] = AttackAndDefenceTome,
            [38] = AttackAndDefenceTome,
            // c3 is the extra raid token chance; NosCore hands out no raid tokens yet.
            [39] = [new(BCardEffect.ExtraRaidBoxChance, DataC2)],
            [40] = [new(BCardEffect.MaxHpmpMaximumHpIncreased, DataC2), new(BCardEffect.MaxHpmpMaximumMpIncreased, DataC3)],
            [41] = AttackAndDefenceTome,
            [42] = AttackAndDefenceTome,
            [43] = AttackAndDefenceTome,
            [44] = [new(BCardEffect.IncreaseFairyElement, DataC2)],
            [45] = [new(BCardEffect.MultAttackAllAttackIncreased, DataC2)],
            [46] = [new(BCardEffect.DropX2Chance, DataC2)],
        };
        //  VNUM    {VNum}
        //	NAME    {Name}

        //  TYPE	0	0	0	0	0	0
        //	COST	0	0	0
        //	LEVEL	0	0	0	0	0
        //	EFFECT	0	0	0	0	0	0	0	0	0
        //	TARGET	0	0	0	0	0
        //	DATA	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0
        //	BASIC	0	0	0	0	0	0
        //	BASIC	1	0	0	0	0	0
        //	BASIC	2	0	0	0	0	0
        //	BASIC	3	0	0	0	0	0
        //	BASIC	4	0	0	0	0	0
        //	FCOMBO	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0
        //	CELL	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0
        //	Z_DESC	0

        //#=========================================================
        private readonly string _fileCardDat = $"{Path.DirectorySeparatorChar}Skill.dat";

        public FluentParserBuilder<SkillDto> BuildParser(string folder)
        {
            return FluentParserBuilder<SkillDto>.Create(folder + _fileCardDat, "#=========================================================", 1)
                .Field(x => x.SkillVNum, "VNUM", 0, 2, "Skill vnum")
                .Field(x => x.NameI18NKey, "NAME", 0, 2, "Localization key (zts##e)")
                .Field(x => x.SkillType, "TYPE", 0, 2, "0 passive, 1 class or specialist skill, 2 upgrade of another skill, 3 menu action or emote, 4 monster skill, 5 partner skill")
                .Field(x => x.CastId, "TYPE", 0, 3, "Slot on the skill bar; on a passive, which stat the course or tome raises")
                .Field(x => x.Class, "TYPE", 0, 4, "Owning class: 0-3 the four classes, 31 monsters, 32 and up a specialist card")
                .Field(x => x.Type, "TYPE", 0, 5, "Attack kind: 0 melee, 1 ranged, 2 magic, 3 and 5 follow the caster's class, 4 a charge; 0 and 1 can be dodged")
                .Field(x => x.UsesSecondaryWeapon, "TYPE", 0, 6, s => s == "1", "Fired with the secondary weapon; the client never reads it")
                .Field(x => x.Element, "TYPE", 0, 7, "Element: 0 none, 1 fire, 2 water, 3 light, 4 dark")
                .Field(x => x.CpCost, "COST", 0, 2, s => s == "-1" ? (byte)0 : byte.Parse(s), "Skill points (CP) to learn it")
                .Field(x => x.Price, "COST", 0, 3, "Price in gold")
                .Doc("COST", 4, "secondCost", "999 on 42 specialist skills, 20 000 to 400 000 on the upgrade and advanced passives. The client never reads it; meaning unknown.")
                .Describe("COST", "Columns 5 to 34 continue the CELL area pattern for the few skills whose area does not fit in CELL.")
                .Field(x => x.LevelMinimum, "LEVEL", 0, 2, Level, "Level required")
                .Field(x => x.MinimumAdventurerLevel, "LEVEL", 0, 3, Level, "Level required in the skill window; a champion level when DATA[5] is 999")
                .Field(x => x.MinimumSwordmanLevel, "LEVEL", 0, 4, Level, "Swordsman level required")
                .Field(x => x.MinimumArcherLevel, "LEVEL", 0, 5, Level, "Archer level required")
                .Field(x => x.MinimumMagicianLevel, "LEVEL", 0, 6, Level, "Magician level required")
                .Doc("EFFECT", 2, "icon", "Skill icon: 5000 + vnum on the early skills, one shared icon on families of passives (7070 on 57 books).")
                .Field(x => x.CastEffect, "EFFECT", 0, 3, "Effect played while casting")
                .Field(x => x.CastAnimation, "EFFECT", 0, 4, "Caster animation while casting")
                .Field(x => x.Effect, "EFFECT", 0, 5, "Effect played on the target")
                .Field(x => x.AttackAnimation, "EFFECT", 0, 6, "Caster animation on release")
                .Doc("EFFECT", 7, "secondEffect", "A second effect id on 15 skills; the client stores it.")
                .Doc("EFFECT", 8, "finisher", "1 on 161 skills: the specialist finishers and many monster skills. The client never reads it; meaning unknown.")
                .Doc("EFFECT", 9, "effectFlag", "1 on 6 skills (Jack O'Lantern Summons 2, Hide in Rum Barrel, Hunting Horn, Cannon Shot, Targeted Stab, Dragon Spear). The client never reads it; meaning unknown.")
                .Doc("EFFECT", 10, "effectUnused", "0 on every skill.")
                .Field(x => x.TargetType, "TARGET", 0, 2, "0 a target, 1 the caster, 2 an ally, 3 the ground")
                .Field(x => x.HitType, "TARGET", 0, 3, "How many it hits, see TargetHitType")
                .Field(x => x.Range, "TARGET", 0, 4, "Cast range")
                .Field(x => x.TargetRange, "TARGET", 0, 5, "Radius of the area it hits")
                .Field(x => x.Kind, "TARGET", 0, 6, s => (SkillKind)Convert.ToByte(s), "0 attack, 1 debuff without damage, 2 support, 3 emote; the client never reads it")
                .Field(x => x.UpgradeSkill, "DATA", 0, 2, "On an upgrade (TYPE[2] = 2), the skill it upgrades; on a passive, the points of a Strength, Speed or Intelligence course and the tier of any other")
                .Field(x => x.UpgradeType, "DATA", 0, 3, "On a specialist skill, the card's morph; on an upgrade, its slot; on a passive, the amount it adds")
                .Doc("DATA", 4, "secondAmount", "On a passive, the second amount (tomes that raise two stats). On 20 active skills, 1 that goes with DATA[9], DATA[15] and DATA[16]; the client never reads it.")
                .Field(x => x.MinimumLevelIsChampionLevel, "DATA", 0, 5, s => s == ChampionLevelMarker, "999 when the level requirement is a champion level")
                .Field(x => x.CastTime, "DATA", 0, 6, "Cast time in tenths of a second")
                .Field(x => x.Cooldown, "DATA", 0, 7, "Cooldown in tenths of a second")
                .Doc("DATA", 8, "dataUnknown7", "2 on Death Cage and Dragon's Breath only. The client never reads it.")
                .Doc("DATA", 9, "areaOffsetX", "Small numbers, mostly negative, on 13 skills that all have DATA[4] = 1. The client never reads it.")
                .Field(x => x.MpCost, "DATA", 0, 10, "MP cost")
                .Doc("DATA", 11, "dashDistance", "40 to 200 on the dash and charge skills (Dash Attack 60, Rocket Charge 80). The client never reads it.")
                .Field(x => x.ItemVNum, "DATA", 0, 12, "Item consumed by each cast")
                .Doc("DATA", 13, "rangeCopy", "Equals TARGET[4] on all but a few rows. The client never reads it.")
                .Doc("DATA", 14, "targetRangeCopy", "Equals TARGET[5] on all but a few rows. The client never reads it.")
                .Doc("DATA", 15, "areaOffsetY", "Small numbers on the 10 skills that have DATA[16] = 1. The client never reads it.")
                .Doc("DATA", 16, "areaOffsetSwitch", "1 on 10 skills (Wing Blast, Dragon Harpoon, Typhoon, Full Bloom, Dragon's Breath...). The client never reads it; meaning unknown.")
                .Field(x => x.Combo, chunk => AddCombos(chunk),
                    source: "FCOMBO", description: "A switch, then five (hit, animation, effect) steps of the combo chain; the client never reads it")
                .Field(x => x.CellPattern, chunk => ReadCellPattern(chunk),
                    source: "CELL[4..93] + COST[5..34]", description: "Area cells as dx,dy pairs: thirty (dx, dy, on) triples in CELL, continued in COST for the few larger areas")
                .Field(x => x.CellsAroundTarget, chunk => chunk.TryGetValue("CELL", out var cell) && cell.Length > 0
                    && cell[0].Length > CellAnchorField && cell[0][CellAnchorField] == "1",
                    source: "CELL[94]", description: "1 centres the area on the target instead of the caster")
                .Field(x => x.BCards, chunk => AddBCards(chunk),
                    source: "BASIC (5 rows) or DATA", description: "One BCard per BASIC row (slot, type, subtype, first, second, who it lands on: 0 and 2 the caster, 1 the target, 3 everyone hit, 4 everyone in the area, 5 the group). Courses and tomes have none: their TYPE[3] kind and DATA amounts give them");
        }

        private static byte Level(string value) => value != "-1" ? byte.Parse(value) : (byte)0;

        public async Task InsertSkillsAsync(string folder)
        {
            var parser = BuildParser(folder).Build(loggerFactory, logLanguage);
            var skills = await parser.GetDtosAsync();

            // The file gives a specialist's own skills no level: a card unlocks them in cast order,
            // the first six straight away and then one every four specialist levels.
            foreach (var skill in skills.Where(s => s.Class >= SpecialistSkillClass
                                                    && s.LevelMinimum == 0
                                                    && s.CastId is > SkillsUnlockedAtOnce and <= LastLevelledCastId))
            {
                skill.LevelMinimum = (byte)((skill.CastId - SkillsUnlockedAtOnce) * LevelsPerUnlock);
            }

            foreach (var skill in skills)
            {
                skill.ItemVNum = SkillReagents.BySkillVNum.GetValueOrDefault(skill.SkillVNum, skill.ItemVNum);
                skill.IsAdventurerSkill = AdventurerSkills.Contains(skill.SkillVNum);
                skill.LevelMinimum = TaughtAtJobLevel.GetValueOrDefault(skill.SkillVNum, skill.LevelMinimum);
                skill.HoldsPose = skill.SkillVNum == GrowthShield;
                skill.Trigger = skill.SkillVNum switch
                {
                    HuntingFalconAttack => SkillTrigger.HuntingFalconAttack,
                    Meditation => SkillTrigger.Meditation,
                    CastLine or CastLinePro => SkillTrigger.CastLine,
                    ReelIn => SkillTrigger.ReelIn,
                    _ => SkillTrigger.None,
                };
            }

            await skillDao.TryInsertOrUpdateAsync(skills).OrThrowAsync();
            var skillVNums = skills.Select(s => s.SkillVNum).ToHashSet();
            await comboDao.TryDeleteAsync(await comboDao.Where(s => skillVNums.Contains(s.SkillVNum)).Select(s => s.ComboId).ToListAsync()).OrThrowAsync();
            await comboDao.TryInsertOrUpdateAsync(skills.Where(s => s.Combo != null).SelectMany(s => s.Combo)).OrThrowAsync();
            await bCardDao.TryDeleteAsync(await bCardDao.Where(s => s.SkillVNum != null && skillVNums.Contains(s.SkillVNum.Value)).Select(s => s.BCardId).ToListAsync()).OrThrowAsync();
            await bCardDao.TryInsertOrUpdateAsync(skills.Where(s => s.BCards != null).SelectMany(s => s.BCards)).OrThrowAsync();

            _logger.LogInformation(logLanguage[LogLanguageKey.SKILLS_PARSED], skills.Count);
        }

        private List<BCardDto> AddBCards(Dictionary<string, string[][]> chunks)
        {
            var list = new List<BCardDto>();
            // A support skill already lands on its caster, so only an attack has to turn the caster's lines away from its target.
            var isAttack = (SkillKind)byte.Parse(chunks["TARGET"][0][6]) == SkillKind.Attack;
            for (var j = 0; j < chunks["BASIC"].Length; j++)
            {
                var type = (byte)int.Parse(chunks["BASIC"][j][3]);
                if ((type == 0) || (type == 255))
                {
                    continue;
                }

                var recipient = (BCardRecipient)byte.Parse(chunks["BASIC"][j][7]);
                var first = int.Parse(chunks["BASIC"][j][5]);
                var value = EffectValue.Decode(first);
                var comb = new BCardDto
                {
                    SkillVNum = Convert.ToInt16(chunks["VNUM"][0][2]),
                    Type = (BCardType.CardType)type,
                    SubType = (byte)((int.Parse(chunks["BASIC"][j][4]) + 1) * 10 + 1 + (first < 0 ? 1 : 0)),
                    IsLevelScaled = value.IsLevelScaled,
                    IsLevelDivided = value.IsLevelDivided,
                    IsSecondLevelScaled = EffectValue.IsSecondLevelScaled(int.Parse(chunks["BASIC"][j][6])),
                    FirstData = (short)value.Value,
                    SecondData = (short)(int.Parse(chunks["BASIC"][j][6]) / 4),
                    ThirdData = (short)(int.Parse(chunks["BASIC"][j][7]) / 4),
                    Recipient = recipient,
                    AppliesToCaster = recipient == BCardRecipient.None || (recipient == BCardRecipient.Caster && isAttack)
                };
                list.Add(comb);
            }

            AddFollowUps(Convert.ToInt16(chunks["VNUM"][0][2]), list);

            if (list.Count == 0 && chunks["TYPE"][0][2] == "0"
                && CourseEffects.TryGetValue(Convert.ToInt16(chunks["TYPE"][0][3]), out var courseCards))
            {
                var skillVNum = Convert.ToInt16(chunks["VNUM"][0][2]);
                list.AddRange(courseCards.Select(c => new BCardDto
                {
                    SkillVNum = skillVNum,
                    Type = c.Effect.Type(),
                    SubType = c.Effect.SubType(),
                    FirstData = (short)(int.Parse(chunks["DATA"][0][c.DataField]) * c.Multiplier / c.Divisor)
                }));
            }

            return list;
        }

        private static void AddFollowUps(short skillVNum, List<BCardDto> list)
        {
            foreach (var followUp in SkillFollowUps.Of(skillVNum))
            {
                var line = followUp.IsExtraLine ? null : list.Find(b => b.Effect() == followUp.Effect);
                if (line == null)
                {
                    line = new BCardDto
                    {
                        SkillVNum = skillVNum,
                        Type = followUp.Effect.Type(),
                        SubType = followUp.Effect.SubType(),
                        AppliesToCaster = true,
                        IsSecondLevelScaled = followUp.IsSecondLevelScaled,
                    };
                    list.Add(line);
                }

                line.FirstData = followUp.FirstData;
                line.SecondData = followUp.SecondData;
                line.ThirdData = followUp.ThirdData;
            }
        }

        // CELL holds thirty cells at most; a longer pattern continues in the unused tail of
        // COST. A continues flag on the last available triple means the row ran out, not that
        // there is more, so the tail is read and may well be empty.
        private static string? ReadCellPattern(Dictionary<string, string[][]> chunks)
        {
            if (!chunks.TryGetValue("CELL", out var cell) || cell.Length == 0)
            {
                return null;
            }

            var cells = new List<int>();
            var ranOut = ReadTriples(cell[0], 4, cells);

            if (ranOut && chunks.TryGetValue("COST", out var cost) && cost.Length > 0)
            {
                ReadTriples(cost[0], 5, cells);
            }

            return cells.Count == 0 ? null : string.Join(",", cells);
        }

        // Field [0] is empty and [1] is the section name, so CELL's triples start at [4] and
        // COST's tail at [5].
        private static bool ReadTriples(string[] fields, int start, List<int> into)
        {
            for (var i = start; i + 2 < fields.Length; i += 3)
            {
                if (!int.TryParse(fields[i], out var dx)
                    || !int.TryParse(fields[i + 1], out var dy)
                    || !int.TryParse(fields[i + 2], out var continues)
                    || continues == 0)
                {
                    return false;
                }

                into.Add(dx);
                into.Add(dy);
            }

            return true;
        }

        // FCOMBO's first field is a switch (has a chain / has not), not a step. The row starts
        // at index 2, so triplet j starts at 3 + j*3; counting from the switch shifted every
        // step by one field and the chain never fired.
        private List<ComboDto> AddCombos(Dictionary<string, string[][]> chunks)
        {
            var list = new List<ComboDto>();
            for (var j = 0; j < 5; j++)
            {
                var comb = new ComboDto
                {
                    SkillVNum = Convert.ToInt16(chunks["VNUM"][0][2]),
                    Hit = short.Parse(chunks["FCOMBO"][0][(j * 3) + 3]),
                    Animation = short.Parse(chunks["FCOMBO"][0][(j * 3) + 4]),
                    Effect = short.Parse(chunks["FCOMBO"][0][(j * 3) + 5])
                };
                if ((comb.Hit == 0) && (comb.Animation == 0) && (comb.Effect == 0))
                {
                    continue;
                }
                list.Add(comb);
            }

            return list;
        }
    }
}
