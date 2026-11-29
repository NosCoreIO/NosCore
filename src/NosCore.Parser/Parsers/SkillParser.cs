//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Core.Dao;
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
        IDao<SkillDto, short> skillDao, ILoggerFactory loggerFactory, ILogLanguageLocalizer<LogLanguageKey> logLanguage)
    {
        private const byte SpecialistSkillClass = 32;
        private const short SkillsUnlockedAtOnce = 5;
        private const short LastLevelledCastId = 10;
        private const int LevelsPerUnlock = 4;
        // DATA c4 holds 999 when the skill's level requirement is a champion level.
        private const string ChampionLevelMarker = "999";

        private readonly ILogger<SkillParser> _logger = loggerFactory.CreateLogger<SkillParser>();

        // A training course has no BASIC line. Its kind is the TYPE cast id and its amount the
        // first DATA field; the client's own tooltip names what each kind raises.
        private static readonly Dictionary<short, BCardEffect> CourseEffects = new()
        {
            [4] = BCardEffect.MaxHpmpMaximumHpIncreased,
            [5] = BCardEffect.MaxHpmpMaximumMpIncreased,
            [6] = BCardEffect.AttackPowerAllAttacksIncreased,
            [7] = BCardEffect.DefenceAllIncreased,
            [8] = BCardEffect.RecoveryHpRecoveryIncreased,
            [9] = BCardEffect.RecoveryMpRecoveryIncreased,
        };

        // Collector's Guide: its tooltip reads DATA c2 as the chance, in percent, of an additional raid box.
        private const short CollectorsGuideKind = 39;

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
                .Field(x => x.SkillVNum, chunk => Convert.ToInt16(chunk["VNUM"][0][2]))
                .Field(x => x.NameI18NKey, chunk => chunk["NAME"][0][2])
                .Field(x => x.SkillType, chunk => Convert.ToByte(chunk["TYPE"][0][2]))
                .Field(x => x.CastId, chunk => Convert.ToInt16(chunk["TYPE"][0][3]))
                .Field(x => x.Class, chunk => Convert.ToByte(chunk["TYPE"][0][4]))
                .Field(x => x.Type, chunk => Convert.ToByte(chunk["TYPE"][0][5]))
                .Field(x => x.UsesSecondaryWeapon, chunk => chunk["TYPE"][0][6] == "1")
                .Field(x => x.Element, chunk => Convert.ToByte(chunk["TYPE"][0][7]))
                .Field(x => x.Combo, chunk => AddCombos(chunk))
                .Field(x => x.CellPattern, chunk => ReadCellPattern(chunk))
                .Field(x => x.CpCost, chunk => chunk["COST"][0][2] == "-1" ? (byte)0 : byte.Parse(chunk["COST"][0][2]))
                .Field(x => x.Price, chunk => Convert.ToInt32(chunk["COST"][0][3]))
                .Field(x => x.CastEffect, chunk => Convert.ToInt16(chunk["EFFECT"][0][3]))
                .Field(x => x.CastAnimation, chunk => Convert.ToInt16(chunk["EFFECT"][0][4]))
                .Field(x => x.Effect, chunk => Convert.ToInt16(chunk["EFFECT"][0][5]))
                .Field(x => x.AttackAnimation, chunk => Convert.ToInt16(chunk["EFFECT"][0][6]))
                .Field(x => x.TargetType, chunk => Convert.ToByte(chunk["TARGET"][0][2]))
                .Field(x => x.HitType, chunk => Convert.ToByte(chunk["TARGET"][0][3]))
                .Field(x => x.Range, chunk => Convert.ToByte(chunk["TARGET"][0][4]))
                .Field(x => x.TargetRange, chunk => Convert.ToByte(chunk["TARGET"][0][5]))
                .Field(x => x.Kind, chunk => (SkillKind)Convert.ToByte(chunk["TARGET"][0][6]))
                .Field(x => x.UpgradeSkill, chunk => Convert.ToInt16(chunk["DATA"][0][2]))
                .Field(x => x.UpgradeType, chunk => Convert.ToInt16(chunk["DATA"][0][3]))
                .Field(x => x.CastTime, chunk => Convert.ToInt16(chunk["DATA"][0][6]))
                .Field(x => x.Cooldown, chunk => Convert.ToInt16(chunk["DATA"][0][7]))
                .Field(x => x.MpCost, chunk => Convert.ToInt16(chunk["DATA"][0][10]))
                .Field(x => x.ItemVNum, chunk => Convert.ToInt16(chunk["DATA"][0][12]))
                .Field(x => x.BCards, chunk => AddBCards(chunk))
                .Field(x => x.MinimumAdventurerLevel, chunk => chunk["LEVEL"][0][3] != "-1" ? byte.Parse(chunk["LEVEL"][0][3]) : (byte)0)
                .Field(x => x.MinimumSwordmanLevel, chunk => chunk["LEVEL"][0][4] != "-1" ? byte.Parse(chunk["LEVEL"][0][4]) : (byte)0)
                .Field(x => x.MinimumArcherLevel, chunk => chunk["LEVEL"][0][5] != "-1" ? byte.Parse(chunk["LEVEL"][0][5]) : (byte)0)
                .Field(x => x.MinimumMagicianLevel, chunk => chunk["LEVEL"][0][6] != "-1" ? byte.Parse(chunk["LEVEL"][0][6]) : (byte)0)
                .Field(x => x.LevelMinimum, chunk => chunk["LEVEL"][0][2] != "-1" ? byte.Parse(chunk["LEVEL"][0][2]) : (byte)0)
                .Field(x => x.MinimumLevelIsChampionLevel, chunk => chunk["DATA"][0][5] == ChampionLevelMarker);
        }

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

            foreach (var course in skills.Where(s => s.SkillType == 0 && (s.BCards == null || s.BCards.Count == 0)))
            {
                if (CourseEffects.TryGetValue(course.CastId, out var effect))
                {
                    course.BCards = new List<BCardDto>
                    {
                        new()
                        {
                            SkillVNum = course.SkillVNum,
                            Type = effect.Type(),
                            SubType = effect.SubType(),
                            FirstData = course.UpgradeSkill
                        }
                    };
                }
            }

            foreach (var guide in skills.Where(s => s.SkillType == 0 && s.CastId == CollectorsGuideKind && (s.BCards == null || s.BCards.Count == 0)))
            {
                guide.BCards = new List<BCardDto>
                {
                    new()
                    {
                        SkillVNum = guide.SkillVNum,
                        Type = BCardEffect.ExtraRaidBoxChance.Type(),
                        SubType = BCardEffect.ExtraRaidBoxChance.SubType(),
                        FirstData = guide.UpgradeType
                    }
                };
            }

            await skillDao.TryInsertOrUpdateAsync(skills).OrThrowAsync();
            var skillVNums = skills.Select(s => s.SkillVNum).ToHashSet();
            await comboDao.TryDeleteAsync(comboDao.Where(s => skillVNums.Contains(s.SkillVNum))?.Select(s => s.ComboId).ToList() ?? []).OrThrowAsync();
            await comboDao.TryInsertOrUpdateAsync(skills.Where(s => s.Combo != null).SelectMany(s => s.Combo)).OrThrowAsync();
            await bCardDao.TryDeleteAsync(bCardDao.Where(s => s.SkillVNum != null && skillVNums.Contains(s.SkillVNum.Value))?.Select(s => s.BCardId).ToList() ?? []).OrThrowAsync();
            await bCardDao.TryInsertOrUpdateAsync(skills.Where(s => s.BCards != null).SelectMany(s => s.BCards)).OrThrowAsync();

            _logger.LogInformation(logLanguage[LogLanguageKey.SKILLS_PARSED], skills.Count);
        }

        private List<BCardDto> AddBCards(Dictionary<string, string[][]> chunks)
        {
            var list = new List<BCardDto>();
            for (var j = 0; j < chunks["BASIC"].Length; j++)
            {
                var type = (byte)int.Parse(chunks["BASIC"][j][3]);
                if ((type == 0) || (type == 255))
                {
                    continue;
                }

                var first = int.Parse(chunks["BASIC"][j][5]);
                var value = EffectValue.Decode(first);
                var comb = new BCardDto
                {
                    SkillVNum = Convert.ToInt16(chunks["VNUM"][0][2]),
                    Type = (BCardType.CardType)type,
                    SubType = (byte)((int.Parse(chunks["BASIC"][j][4]) + 1) * 10 + 1 + (first < 0 ? 1 : 0)),
                    IsLevelScaled = value.IsLevelScaled,
                    IsLevelDivided = value.IsLevelDivided,
                    FirstData = (short)value.Value,
                    SecondData = (short)(int.Parse(chunks["BASIC"][j][6]) / 4),
                    ThirdData = (short)(int.Parse(chunks["BASIC"][j][7]) / 4),
                    AppliesToCaster = chunks["BASIC"][j][7] == "0"
                };
                list.Add(comb);
            }

            return list;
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
