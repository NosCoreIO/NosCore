//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.Dao;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Algorithm.MonsterStatService;
using NosCore.Core.Services;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers.Generic;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System;
using NosCore.Packets.Enumerations;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Parsers
{
    //    VNUM	{NpcMonsterVNum}
    //    NAME {NameI18NKey}

    //    LEVEL	{Level}
    //    RACE	{Race}	{RaceType}	{HeroLevel}
    //    ATTRIB	{Element}	{ElementRate}	{FireResistance}	{WaterResistance}	{LightResistance}	{DarkResistance}
    //    HP/MP	{HP}	{MP}
    //    EXP	{XP}	{JXP}
    //    PREATT	{IsHostile}	{NoticeRange}	{Speed}	{RespawnTime}	400
    //    SETTING	0	0	-1	0	0	0
    //    ETC	8	1	0	0	0	0	0	0
    //    PETINFO	1	10	0	50	1
    //    EFF	200	0	0
    //    ZSKILL	0	1	3	2	12	0	0
    //    WINFO	0	0	0
    //    WEAPON	16	1	0	0	0	11	-20
    //    AINFO	0	0
    //    ARMOR	{CloseDefence}	{DistanceDefence}	{MagicDefence}	{DefenceDodge}	{DistanceDefenceDodge}
    //    SKILL	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0
    //    PARTNER	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0
    //    BASIC	0	0	4	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0
    //    CARD	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0
    //    MODE	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0	0
    //    ITEM	2000	9000	1	16	800	1	-1	0	0	-1	0	0	-1	0	0	-1	0	0	-1	0	0	-1	0	0	-1	0	0	-1	0	0	-1	0	0	-1	0	0	-1	0	0	-1	0	0	-1	0	0	-1	0	0	-1	0	0	-1	0	0	-1	0	0	-1	0	0
    //#========================================================

    public class NpcMonsterParser : IImporter
    {
        public Task ImportAsync(ImportInput input) => InsertNpcMonstersAsync(input.Folder);

        private readonly string _fileNpcId = $"{Path.DirectorySeparatorChar}monster.dat";
        private readonly IDao<BCardDto, int> _bCardDao;
        private readonly IDao<DropDto, short> _dropDao;
        private readonly ILogger<NpcMonsterParser> _logger;
        private readonly ILoggerFactory _loggerFactory;
        private readonly IDao<NpcMonsterDto, short> _npcMonsterDao;
        private readonly IDao<NpcMonsterSkillDto, long> _npcMonsterSkillDao;
        private readonly IDao<SkillDto, short> _skillDao;
        private readonly IMonsterStatService _monsterStatService;
        private Dictionary<short, SkillDto>? _skilldb;
        private readonly ILogLanguageLocalizer<LogLanguageKey> _logLanguage;

        public NpcMonsterParser(IDao<SkillDto, short> skillDao, IDao<BCardDto, int> bCardDao,
            IDao<DropDto, short> dropDao, IDao<NpcMonsterSkillDto, long> npcMonsterSkillDao,
            IDao<NpcMonsterDto, short> npcMonsterDao, ILoggerFactory loggerFactory, ILogLanguageLocalizer<LogLanguageKey> logLanguage,
            IMonsterStatService monsterStatService)
        {
            _skillDao = skillDao;
            _bCardDao = bCardDao;
            _dropDao = dropDao;
            _npcMonsterSkillDao = npcMonsterSkillDao;
            _npcMonsterDao = npcMonsterDao;
            _loggerFactory = loggerFactory;
            _logger = loggerFactory.CreateLogger<NpcMonsterParser>();
            _logLanguage = logLanguage;
            _monsterStatService = monsterStatService;
        }


        public FluentParserBuilder<NpcMonsterDto> BuildParser(string folder)
        {
            return FluentParserBuilder<NpcMonsterDto>.Create(folder + _fileNpcId, "#========================================================", 1)
                .Field(x => x.NpcMonsterVNum, "VNUM", 0, 2, "Monster vnum")
                .Field(x => x.NameI18NKey, "NAME", 0, 2, "Localization key (zts##e)")
                .Field(x => x.Race, "RACE", 0, 2, "Race group (plant, animal, monster, dragon, …)")
                .Field(x => x.RaceType, "RACE", 0, 3, "Subtype within the race group")
                .Field(x => x.HeroLevel, "RACE", 0, 4, "Champion level, shown after the level as (+N)")
                .Field(x => x.Element, "ATTRIB", 0, 2, "Primary elemental alignment")
                .Field(x => x.ElementRate, "ATTRIB", 0, 3, "Element rate %")
                .Field(x => x.FireResistance, "ATTRIB", 0, 4, "Fire resistance")
                .Field(x => x.WaterResistance, "ATTRIB", 0, 5, "Water resistance")
                .Field(x => x.LightResistance, "ATTRIB", 0, 6, "Light resistance")
                .Field(x => x.DarkResistance, "ATTRIB", 0, 7, "Dark resistance")
                .Field(x => x.IsHostile, "PREATT", 0, 2, s => s != "0", "Non-zero means the mob aggroes on sight")
                .Field(x => x.GroupAttack, "PREATT", 0, 3, "Group-aggro mode (1 = with allies, 5 = with group)")
                .Field(x => x.NoticeRange, "PREATT", 0, 4, "Aggro radius in cells")
                .Field(x => x.Speed, "PREATT", 0, 5, "Movement speed")
                .Field(x => x.RespawnTime, "PREATT", 0, 6, "Respawn delay, deciseconds")
                .Field(x => x.BasicSkill, "EFF", 0, 2, "Basic on-attack effect id")
                .Field(x => x.EffectIdConstantly, "EFF", 0, 3, "Constantly-running aura effect id")
                .Field(x => x.EffectIdOnDeath, "EFF", 0, 4, "Effect id played on death")
                .Field(x => x.AttackClass, "ZSKILL", 0, 2, "Attack class (melee/ranged/magic)")
                .Field(x => x.BasicRange, "ZSKILL", 0, 3, "Basic attack range in cells")
                .Field(x => x.BasicHitChance, "ZSKILL", 0, 4, "How readily it strikes again: 5 as soon as its cooldown ends, lower values often a second or more later")
                .Field(x => x.BasicArea, "ZSKILL", 0, 5, "Basic attack cast time in fifths of a second, plus one")
                .Field(x => x.BasicCooldown, "ZSKILL", 0, 6, "Basic attack cooldown, deciseconds")
                .Field(x => x.DashSpeed, "ZSKILL", 0, 7, "Dash visual speed")
                .Field(x => x.IconId, "SETTING", 0, 2, "Target-info avatar index (NSip)")
                .Field(x => x.SpawnMobOrColor, "SETTING", 0, 3, "When hostility>20000: spawn-mob vnum, else packed RGBA color")
                .Field(x => x.SummonsForQuestId, "PREATT", 0, 2, s => QuestOfHostility(s), "Above 20000: the monster calls up waves for the holder of quest (value - 20000)")
                .Field(x => x.QuestWaveSize, chunk => QuestOfHostility(chunk["PREATT"][0][2]) == null ? (byte)0 : Convert.ToByte(chunk["SETTING"][0][4]),
                    reads: new[] { ("SETTING", 0, 4), ("PREATT", 0, 2) },
                    source: "SETTING[4]", description: "Monsters per wave a quest-giving monster calls up")
                .Field(x => x.SpriteSize, "SETTING", 0, 5, "Sprite scale bonus % (negative shrinks, positive grows)")
                .Field(x => x.CellSize, "SETTING", 0, 6, "Cells its size adds to the reach of an attack on it")
                .Field(x => x.PetInfoVal1, "PETINFO", 0, 2, "Pet stat factor 1 (collectable: harvests it gives per period; teleporter: itemVnum; mate: HP/melee factor)")
                .Field(x => x.PetInfoVal2, "PETINFO", 0, 3, "Pet stat factor 2 (collectable: that period in seconds, from its first harvest; teleporter: amount; mate: ranged/dodge factor)")
                .Field(x => x.PetInfoVal3, "PETINFO", 0, 4, "Pet stat factor 3 (collectable: needItem flag; teleporter: removeItem; mate: magic/MP factor)")
                .Field(x => x.PetInfoVal4, "PETINFO", 0, 5, "Pet stat factor 4 (harvestable object: harvest time in seconds; mate: level threshold)")
                .Field(x => x.BaseStarRating, "PETINFO", 0, 6, "Star rating a pet starts with, 1 to 5; 0 for a pet without one")
                .Field(x => x.CanWalk, "ETC", 0, 2, s => (Convert.ToInt64(s) & 1) == 0, "ETC bit 0 clear -> can walk")
                .Field(x => x.CanCollect, chunk => IsCollectable(chunk),
                    reads: new[] { ("RACE", 0, 2), ("RACE", 0, 3), ("ETC", 0, 2) },
                    source: "RACE[2,3] + ETC[2]", description: "Gathering object: race Object, subtype 7 or 8, with ETC bit 1 set")
                .Field(x => x.CantDebuff, "ETC", 0, 2, s => (Convert.ToInt64(s) & 4) != 0, "ETC bit 2 -> immune to debuffs")
                .Field(x => x.CanCatch, "ETC", 0, 2, s => (Convert.ToInt64(s) & 8) != 0, "ETC bit 3 -> catchable (mate)")
                .Field(x => x.DisappearAfterSeconds, "ETC", 0, 2, s => (Convert.ToInt64(s) & 16) != 0, "ETC bit 4 -> despawns on a timer")
                .Field(x => x.DisappearAfterHitting, "ETC", 0, 2, s => (Convert.ToInt64(s) & 32) != 0, "ETC bit 5 -> despawns after a hit")
                .Field(x => x.HasMode, "ETC", 0, 2, s => (Convert.ToInt64(s) & 64) != 0, "ETC bit 6 -> uses a MODE")
                .Field(x => x.DisappearAfterSecondsMana, "ETC", 0, 2, s => (Convert.ToInt64(s) & 128) != 0, "ETC bit 7 -> despawns when mana empties")
                .Field(x => x.OnDefenseOnlyOnce, "ETC", 0, 2, s => (Convert.ToInt64(s) & 256) != 0, "ETC bit 8 -> defensive AI fires once")
                .Field(x => x.HasDash, "ETC", 0, 2, s => (Convert.ToInt64(s) & 512) != 0, "ETC bit 9 -> has a dash skill")
                .Field(x => x.RegenerateHpOverTime, "ETC", 0, 2, s => (Convert.ToInt64(s) & 1024) != 0, "ETC bit 10 -> regains 2% MP every 2 s")
                .Field(x => x.CantBeMoved, "ETC", 0, 2, s => (Convert.ToInt64(s) & 2048) != 0, "ETC bit 11 -> never pushed or pulled")
                .Field(x => x.LosesHpOverTime, "ETC", 0, 2, s => (Convert.ToInt64(s) & 268435456) != 0, "ETC bit 28 -> loses HP every second and dies once none is left")
                .Field(x => x.CantTargetInfo, "ETC", 0, 2, s => (Convert.ToInt64(s) & 2147483648L) != 0, "ETC bit 31 -> hidden from target-info UI")
                .Field(x => x.ChatterGroup, "ETC", 0, 3, "Monsters sharing a non-zero group shout the same lines")
                .Field(x => x.IsPercentileDmg, "ETC", 0, 4, s => s != "0", "Every landed hit takes the same share of its max HP; no column says how big a share")
                .Field(x => x.CanOnlyBeDmgedByJajamaruLastSkill, "ETC", 0, 5, s => s != "0", "Only damageable by Jajamaru's final skill (Namaju)")
                .Field(x => x.VisibleOnMinimapAsGreenDot, "ETC", 0, 7, s => s != "0", "Renders as a green dot on the minimap")
                .Field(x => x.IsValhallaPartner, "ETC", 0, 9, s => s != "0", "Marks Valhalla raid partner mobs")
                .Field(x => x.AlwaysActive, "MODE", 0, 27, s => s != "0", "Mode always active when non-zero")
                .Field(x => x.Limiter, "MODE", 0, 28, "Mode limiter")
                .Field(x => x.HpThreshold, "MODE", 0, 29, "HP% threshold that swaps the mode / item vnum")
                .Field(x => x.RangeThreshold, "MODE", 0, 30, "Range threshold for mode swap")
                .Field(x => x.CModeVNum, "MODE", 0, 31, "c_mode vnum (transform target)")
                .Field(x => x.CellMinRange, "MODE", 0, 32, "Minimum cells before the mode engages")
                .Field(x => x.HitsToKill, chunk => HitsToKill(chunk), [("MODE", 0, 33)], source: "ObjectHitCounts",
                    description: "Positive: landed hits that kill the monster, each taking the same share of its max HP (Act 7 monsters, dimensional pillars)")
                .Field(x => x.OwnerBlessingCardId, "MODE", 0, 33, s => Convert.ToInt32(s) < 0 ? (short)-Convert.ToInt32(s) : (short)0, "Negative on a pet: the card it grants its owner")
                .Field(x => x.Level, chunk => Level(chunk),
                    reads: new[] { ("LEVEL", 0, 2) },
                    source: "LEVEL[2]", description: "Parsed by Level(chunk) helper")
                .Field(x => x.HeroXp, chunk => ImportXp(chunk) / 25,
                    reads: new[] { ("EXP", 0, 2), ("LEVEL", 0, 2) },
                    source: "EXP[2] / 25, MonsterExperiences", description: "Hero-level XP award, scaled down from XP")
                .Field(x => x.MaxHp, chunk => (int)(Convert.ToInt32(chunk["HP/MP"][0][2]) + _monsterStatService.GetMaxHp(Race(chunk), Level(chunk))),
                    reads: new[] { ("HP/MP", 0, 2), ("LEVEL", 0, 2), ("RACE", 0, 2) },
                    source: "HP/MP[2] + race/level HP curve", description: "Flat HP on top of the race and level baseline")
                .Field(x => x.MaxMp, chunk => (int)(Convert.ToInt32(chunk["HP/MP"][0][3]) + _monsterStatService.GetMaxMp(Race(chunk), Level(chunk))),
                    reads: new[] { ("HP/MP", 0, 3), ("LEVEL", 0, 2), ("RACE", 0, 2) },
                    source: "HP/MP[3] + race/level MP curve", description: "Flat MP on top of the race and level baseline")
                .Field(x => x.HpBonus, "HP/MP", 0, 2, s => Convert.ToInt32(s), "Flat HP added to the level-derived baseline")
                .Field(x => x.MpBonus, "HP/MP", 0, 3, s => Convert.ToInt32(s), "Flat MP added to the level-derived baseline")
                .Field(x => x.CloseDefenceBonus, "ARMOR", 0, 3, "Flat close defence added to the curve")
                .Field(x => x.DistanceDefenceBonus, "ARMOR", 0, 4, "Flat distance defence added to the curve")
                .Field(x => x.MagicDefenceBonus, "ARMOR", 0, 5, "Flat magic defence added to the curve")
                .Field(x => x.DodgeBonus, "ARMOR", 0, 6, "Flat dodge added to the curve")
                .Field(x => x.DamageMinimumBonus, "WEAPON", 0, 4, "Flat minimum damage added to the curve")
                .Field(x => x.DamageMaximumBonus, "WEAPON", 0, 5, "Flat maximum damage added to the curve")
                .Field(x => x.ConcentrateBonus, "WEAPON", 0, 6, "Flat hit rate added to the curve")
                .Field(x => x.Xp, chunk => ImportXp(chunk),
                    reads: new[] { ("EXP", 0, 2), ("LEVEL", 0, 2) },
                    source: "EXP[2], MonsterExperiences", description: "Base XP award")
                .Field(x => x.JobXp, chunk => ImportJxp(chunk),
                    reads: new[] { ("EXP", 0, 3), ("LEVEL", 0, 2) },
                    source: "EXP[3]", description: "Base job XP award")
                .Field(x => x.CloseDefence, chunk => Defence(chunk, _monsterStatService.GetCloseDefence, 3),
                    reads: new[] { ("ARMOR", 0, 2), ("ARMOR", 0, 3), ("LEVEL", 0, 2), ("RACE", 0, 2) },
                    source: "race/level/ARMOR[2] curve + ARMOR[3]", description: "Close defence")
                .Field(x => x.DistanceDefence, chunk => Defence(chunk, _monsterStatService.GetDistanceDefence, 4),
                    reads: new[] { ("ARMOR", 0, 2), ("ARMOR", 0, 4), ("LEVEL", 0, 2), ("RACE", 0, 2) },
                    source: "race/level/ARMOR[2] curve + ARMOR[4]", description: "Distance defence")
                .Field(x => x.MagicDefence, chunk => Defence(chunk, _monsterStatService.GetMagicDefence, 5),
                    reads: new[] { ("ARMOR", 0, 2), ("ARMOR", 0, 5), ("LEVEL", 0, 2), ("RACE", 0, 2) },
                    source: "race/level/ARMOR[2] curve + ARMOR[5]", description: "Magic defence")
                .Field(x => x.DefenceDodge, chunk => Defence(chunk, _monsterStatService.GetDodge, 6),
                    reads: new[] { ("ARMOR", 0, 2), ("ARMOR", 0, 6), ("LEVEL", 0, 2), ("RACE", 0, 2) },
                    source: "race/level/ARMOR[2] curve + ARMOR[6]", description: "Dodge")
                .Field(x => x.DistanceDefenceDodge, chunk => Defence(chunk, _monsterStatService.GetDodge, 6),
                    reads: new[] { ("ARMOR", 0, 2), ("ARMOR", 0, 6), ("LEVEL", 0, 2), ("RACE", 0, 2) },
                    source: "race/level/ARMOR[2] curve + ARMOR[6]", description: "Dodge against ranged attacks, the same as close dodge")
                .Field(x => x.AttackUpgrade, "WINFO", 0, 4, "Weapon upgrade level")
                .Field(x => x.DefenceUpgrade, "AINFO", 0, 3, "Armor upgrade level")
                .Field(x => x.VNumRequired, chunk => RequiredItem(chunk),
                    reads: new[] { ("SETTING", 0, 4), ("PETINFO", 0, 2), ("ETC", 0, 2), ("RACE", 0, 2), ("RACE", 0, 3) },
                    source: "SETTING[4] or PETINFO[2], ChestKeys", description: "VNum of the item required to tame/interact; for a harvestable object, the item a harvest uses up; for a locked chest, its key")
                .Field(x => x.AmountRequired, chunk => Convert.ToByte(IsCollectable(chunk) ? chunk["SETTING"][0][4] == "0" ? "0" : "1" : chunk["SETTING"][0][4] == "0" ? "1" : ShouldLoadPetinfo(chunk) ? chunk["PETINFO"][0][3] : "0"),
                    reads: new[] { ("SETTING", 0, 4), ("PETINFO", 0, 3), ("ETC", 0, 2), ("RACE", 0, 2), ("RACE", 0, 3) },
                    source: "SETTING[4] or PETINFO[3]", description: "Amount of the required item; one per harvest for a harvestable object")
                .Field(x => x.DamageMinimum, chunk => Attack(chunk, _monsterStatService.GetMinimumDamage, 4),
                    reads: new[] { ("WEAPON", 0, 2), ("WEAPON", 0, 4), ("LEVEL", 0, 2), ("RACE", 0, 2), ("ZSKILL", 0, 2) },
                    source: "race/level/WEAPON[2]/attack class curve + WEAPON[4]", description: "Min attack damage")
                .Field(x => x.DamageMaximum, chunk => Attack(chunk, _monsterStatService.GetMaximumDamage, 5),
                    reads: new[] { ("WEAPON", 0, 2), ("WEAPON", 0, 5), ("LEVEL", 0, 2), ("RACE", 0, 2), ("ZSKILL", 0, 2) },
                    source: "race/level/WEAPON[2]/attack class curve + WEAPON[5]", description: "Max attack damage")
                .Field(x => x.Concentrate, chunk => Attack(chunk, _monsterStatService.GetHitRate, 6),
                    reads: new[] { ("WEAPON", 0, 2), ("WEAPON", 0, 6), ("LEVEL", 0, 2), ("RACE", 0, 2), ("ZSKILL", 0, 2) },
                    source: "race/level/WEAPON[2]/attack class curve + WEAPON[6]", description: "Hit rate")
                .Field(x => x.CriticalChance, chunk => (byte)Math.Max(0, _monsterStatService.GetCriticalChance() + Convert.ToInt16(chunk["WEAPON"][0][7])),
                    reads: new[] { ("WEAPON", 0, 7) },
                    source: "base chance + WEAPON[7]", description: "Critical hit chance")
                .Field(x => x.CriticalRate, chunk => Convert.ToInt16(_monsterStatService.GetCriticalRate() + Convert.ToInt16(chunk["WEAPON"][0][8])),
                    reads: new[] { ("WEAPON", 0, 8) },
                    source: "base rate + WEAPON[8]", description: "Critical hit damage multiplier")
                .Field(x => x.NpcMonsterSkill, chunk => ImportNpcMonsterSkill(chunk),
                    reads: Enumerable.Range(2, 15).Select(c => ("SKILL", 0, c)).Append(("VNUM", 0, 2)).ToArray(),
                    source: "VNUM[2] + SKILL[2..16]", description: "Up to 5 NpcMonsterSkill entries (vnum / cast chance in percent / 2 for the skill used as the basic attack)")
                .Field(x => x.BCards, chunk => ImportBCards(chunk),
                    reads: Enumerable.Range(2, 50).Select(c => ("BASIC", 0, c))
                        .Concat(Enumerable.Range(2, 20).Select(c => ("CARD", 0, c)))
                        .Concat(Enumerable.Range(2, 20).Select(c => ("MODE", 0, c)))
                        .Append(("VNUM", 0, 2)).ToArray(),
                    source: "VNUM[2] + BASIC[2..51] + CARD[2..21] + MODE[2..21]", description: "BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages)")
                .Field(x => x.Drop, chunk => ImportDrops(chunk),
                    reads: Enumerable.Range(2, 60).Select(c => ("ITEM", 0, c)).Append(("VNUM", 0, 2)).ToArray(),
                    source: "VNUM[2] + ITEM[2..61] + merged DropDao catalog", description: "20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO")
                .Field(x => x.MonsterType, chunk => ImportMonsterType(chunk),
                    reads: new[] { ("VNUM", 0, 2), ("ETC", 0, 2), ("RACE", 0, 2), ("RACE", 0, 3) },
                    source: "VNUM[2] + ETC[2] + RACE[2,3]", description: "Categorisation (Boss when ETC bit 30 is set, Elite, Special or Unknown)")
                .Field(x => x.NoAggresiveIcon, chunk =>
                {
                    var unknowndata = LoadUnknownData(chunk);
                    return (unknowndata == -2147483616 || unknowndata == -2147483647 || unknowndata == -2147483646)
                        && (Convert.ToByte(chunk["RACE"][0][2]) == 8) && (Convert.ToByte(chunk["RACE"][0][3]) == 0);
                }, reads: new[] { ("ETC", 0, 2), ("RACE", 0, 2), ("RACE", 0, 3) },
                source: "ETC[2] + RACE[2,3]", description: "Talkable / trap entities: suppress the aggressive icon")
                .Describe("ETC", "32-bit flag word stored as a decimal integer. Each bit flips a named gameplay behaviour; only a subset is documented in NSgtd.")
                .Describe("MODE", "4 BCard groups of 5 + 7 mode-meta columns; AlwaysActive onwards is meta.")
                .Doc("LEVEL", 2, "monsterLevel", "Base monster level.")
                .Doc("HP/MP", 2, "monsterMaxHpBonus", "Additive HP bonus on top of the level-derived baseline.")
                .Doc("HP/MP", 3, "monsterMaxMpBonus", "Additive MP bonus on top of the level-derived baseline.")
                .Doc("EXP", 2, "monsterXpBonus", "Signed XP added to the level-based award (level × 60, × 70 from level 19), floored at 0.")
                .Doc("EXP", 3, "monsterJobXpBonus", "Signed job XP added to the base (120 up to level 60, 105 above), floored at 0.")
                .Doc("SETTING", 2, "iconID", "Target-info avatar index (NSip).")
                .Doc("SETTING", 3, "spawnMobOrColor", "When hostility>20000, the vnum of the mob this NPC spawns; otherwise a color.")
                .Doc("SETTING", 4, "amountOrItem", "Required item vnum (tame/interact) or spawn count.")
                .Doc("SETTING", 5, "spriteSize", "Sprite scale.")
                .Doc("SETTING", 6, "cellSize", "Collision cell footprint.")
                .Doc("SETTING", 7, "unknown0", "Always 0.")
                .Doc("ETC", 4, "isPercentileDmg", "Damage output is expressed as a % of the target's max HP.")
                .Doc("ETC", 5, "canOnlyBeDmgedByJajamaruLastSkill", "Only damageable by the final Jajamaru skill.")
                .Doc("ETC", 6, "unknown2", "Always 0.")
                .Doc("ETC", 7, "visibleOnMinimapAsGreenDot")
                .Doc("ETC", 8, "unknown3", "1 on 192 raid and dungeon bosses, their summons and raid objects; the client never reads it.")
                .Doc("ETC", 9, "isValhallaPartner")
                .Doc("PETINFO", 2, "petInfoVal1", "Role unclear; first PETINFO column.")
                .Doc("PETINFO", 3, "petInfoVal2")
                .Doc("PETINFO", 4, "petInfoVal3")
                .Doc("PETINFO", 5, "petInfoVal4")
                .Doc("EFF", 3, "effIdConstantly", "Constantly-running aura effect id.")
                .Doc("EFF", 4, "effIdOnDeath", "Effect id played on death.")
                .Doc("ZSKILL", 4, "hitChance", "How readily the monster strikes again once its cooldown has ended, 5 being at once.")
                .Doc("ZSKILL", 7, "dashSpeed", "Speed used when dashing.")
                .Doc("ZSKILL", 8, "unknown4", "0 except on 13 bosses (1, 2, 3 or 5); the client never reads it.")
                .Doc("WINFO", 2, "winfoAttType", "Attack type (0 melee, 1 ranged, 2 magic), the same as ZSKILL[2].")
                .Doc("WINFO", 3, "unknown5", "0 except on five monsters (Amora 3, Exterminator Bushi 6, Suspicious Spirit Swordsman 1).")
                .Doc("WINFO", 4, "weaponGrade", "Weapon upgrade.")
                .Doc("WEAPON", 2, "weaponLvl", "Weapon level; with the monster level and race it gives damage and hit rate.")
                .Doc("WEAPON", 3, "weaponRange", "Always equal to ZSKILL[3], the basic attack range.")
                .Doc("WEAPON", 4, "weaponDmgMin", "Flat minimum damage added to the curve.")
                .Doc("WEAPON", 5, "weaponDmgMax", "Flat maximum damage added to the curve.")
                .Doc("WEAPON", 6, "weaponHitRate", "Flat hit rate added to the curve.")
                .Doc("WEAPON", 7, "weaponCritChance", "Added to the base critical chance.")
                .Doc("WEAPON", 8, "weaponCritDmg", "Added to the base critical damage.")
                .Doc("AINFO", 2, "ainfoDefType", "Defence-type override for ARMOR derivation.")
                .Doc("AINFO", 3, "armorGrade", "Armor upgrade.")
                .Doc("ARMOR", 2, "armorLvl", "Armor level; with the monster level and race it gives every defence and dodge.")
                .Doc("ARMOR", 3, "meleeDef", "Flat amount added to the curve.")
                .Doc("ARMOR", 4, "rangedDef", "Flat amount added to the curve.")
                .Doc("ARMOR", 5, "magicDef", "Flat amount added to the curve.")
                .Doc("ARMOR", 6, "dodge", "Flat amount added to the curve.")
                .Doc("SKILL", 2, "skill1Vnum", "First skill vnum.")
                .Doc("SKILL", 3, "skill1Chance", "Cast chance % for skill 1.")
                .Doc("SKILL", 4, "skill1Force", "Priority force for skill 1; groups 2-5 repeat at cols 5/8/11/14.")
                .Doc("MODE", 22, "modeUnused1", "0 on every monster.")
                .Doc("MODE", 23, "modeUnused2", "0 on every monster.")
                .Doc("MODE", 24, "modeUnused3", "0 on every monster.")
                .Doc("MODE", 25, "modeUnused4", "0 on every monster.")
                .Doc("MODE", 26, "modeUnused5", "0 on every monster.")
                .Doc("PARTNER", 2, "partnerUnused", "PARTNER block is always 20 zeros in vanilla; unused.")
                .Doc("BASIC", 2, "basicBCard1Vnum", "First BASIC BCard vnum; 10 groups of 5 (cols 2..51) repeat the vnum/val1/val2/sub/target pattern.")
                .Doc("CARD", 2, "cardBCard1Vnum", "First CARD BCard vnum; 4 groups of 5 (cols 2..21) repeat the pattern. CARD slot 2 = death-trigger BCards.")
                .Doc("ITEM", 2, "drop1Vnum", "First drop vnum; 20 groups of 3 (cols 2..61) repeat the vnum/chance/amount triple.");
        }

        public async Task InsertNpcMonstersAsync(string folder)
        {
            _skilldb = (await _skillDao.LoadAllAsync()).ToDictionary(x => x.SkillVNum, x => x);
            var parser = BuildParser(folder).Build(_loggerFactory, _logLanguage);
            var monsters = (await parser.GetDtosAsync()).GroupBy(p => p.NpcMonsterVNum).Select(g => g.First()).ToList();
            foreach (var monster in monsters)
            {
                monster.BasicSkill = HeroBlowEffects.ByVNum.GetValueOrDefault(monster.NpcMonsterVNum, monster.BasicSkill);
                monster.Role = MonsterRoles.ByVNum.GetValueOrDefault(monster.NpcMonsterVNum, MonsterRole.None);
                monster.CookingDialog = CookingStation.ByVNum.GetValueOrDefault(monster.NpcMonsterVNum)?.Dialog;
                monster.Faction = MonsterFactions.ByVNum.GetValueOrDefault(monster.NpcMonsterVNum, FactionType.Neutral);
            }

            await _npcMonsterDao.TryInsertOrUpdateAsync(monsters).OrThrowAsync();
            var monsterVNums = monsters.Select(s => s.NpcMonsterVNum).ToHashSet();
            await _bCardDao.TryDeleteAsync(await _bCardDao.Where(s => s.NpcMonsterVNum != null && monsterVNums.Contains(s.NpcMonsterVNum.Value)).Select(s => s.BCardId).ToListAsync()).OrThrowAsync();
            await _bCardDao.TryInsertOrUpdateAsync(monsters.Where(s => s.BCards != null).SelectMany(s => s.BCards)).OrThrowAsync();
            await DropRows.SyncAsync(_dropDao, (await _dropDao.LoadAllAsync()).Where(s => s.MonsterVNum is { } vnum && monsterVNums.Contains(vnum)),
                monsters.Where(s => s.Drop != null).SelectMany(s => s.Drop)
                    .Concat(MonsterQuestDrops.All.Where(s => s.MonsterVNum is { } vnum && monsterVNums.Contains(vnum))));
            await _npcMonsterSkillDao.TryDeleteAsync(await _npcMonsterSkillDao.Where(s => monsterVNums.Contains(s.NpcMonsterVNum)).Select(s => s.NpcMonsterSkillId).ToListAsync()).OrThrowAsync();
            await _npcMonsterSkillDao.TryInsertOrUpdateAsync(monsters.Where(s => s.NpcMonsterSkill != null).SelectMany(s => s.NpcMonsterSkill)).OrThrowAsync();
            _logger.LogInformation(_logLanguage[LogLanguageKey.NPCMONSTERS_PARSED], monsters.Count);
        }

        private static int HitsToKill(Dictionary<string, string[][]> chunk) =>
            ObjectHitCounts.All.TryGetValue(Convert.ToInt16(chunk["VNUM"][0][2]), out var hits)
                ? hits
                : Math.Max(0, Convert.ToInt32(chunk["MODE"][0][33]));

        private int ImportJxp(Dictionary<string, string[][]> chunk)
        {
            return Math.Max(0, MonsterExperience.JobOfLevel(Level(chunk)) + Convert.ToInt32(chunk["EXP"][0][3]));
        }

        // A negative EXP column lowers the level's base award rather than replacing it.
        private int ImportXp(Dictionary<string, string[][]> chunk) =>
            MonsterExperiences.All.TryGetValue(Convert.ToInt16(chunk["VNUM"][0][2]), out var experience)
                ? experience
                : Math.Max(0, MonsterExperience.OfLevel(Level(chunk)) + Convert.ToInt32(chunk["EXP"][0][2]));

        private short Defence(Dictionary<string, string[][]> chunk, Func<byte, byte, byte, int> curve, int modifierColumn) =>
            Convert.ToInt16(curve(Race(chunk), Level(chunk), Convert.ToByte(chunk["ARMOR"][0][2]))
                + Convert.ToInt16(chunk["ARMOR"][0][modifierColumn]));

        private short Attack(Dictionary<string, string[][]> chunk, Func<byte, byte, byte, MonsterAttackClass, int> curve, int modifierColumn) =>
            Convert.ToInt16(curve(Race(chunk), Level(chunk), Convert.ToByte(chunk["WEAPON"][0][2]), (MonsterAttackClass)Convert.ToByte(chunk["ZSKILL"][0][2]))
                + Convert.ToInt16(chunk["WEAPON"][0][modifierColumn]));

        // The third column of a SKILL triple: 2 marks the skill the monster attacks with in place of a
        // plain blow, 0 one cast on its own chance (the second column, in percent).
        private const string BasicAttackSkillMarker = "2";

        private const byte PassiveSkillType = 0;

        private List<NpcMonsterSkillDto> ImportNpcMonsterSkill(Dictionary<string, string[][]> chunk)
        {
            var monstervnum = Convert.ToInt16(chunk["VNUM"][0][2]);
            var skills = new List<NpcMonsterSkillDto>();
            for (var i = 2; i + 2 < chunk["SKILL"][0].Length; i += 3)
            {
                // The slots after an empty one still count, and two monsters keep a leftover passive in their last one.
                var vnum = short.Parse(chunk["SKILL"][0][i]);
                if (vnum is -1 or 0 || _skilldb?.GetValueOrDefault(vnum) is null or { SkillType: PassiveSkillType })
                {
                    continue;
                }

                skills.Add(new NpcMonsterSkillDto
                {
                    SkillVNum = vnum,
                    Rate = Convert.ToInt16(chunk["SKILL"][0][i + 1]),
                    Force = Convert.ToByte(chunk["SKILL"][0][i + 2]),
                    IsBasicAttack = chunk["SKILL"][0][i + 2] == BasicAttackSkillMarker,
                    NpcMonsterVNum = monstervnum
                });
            }

            return skills;
        }


        // BASIC holds up to 10 passive BCards, CARD up to 4 triggered ones and MODE up to 4 taken when
        // the monster's mode engages, kept apart by Slot.
        // Each is a group of five: type, first value, second value, subtype index, third value.
        private static List<BCardDto> ImportBCards(Dictionary<string, string[][]> chunk)
        {
            var monstervnum = Convert.ToInt16(chunk["VNUM"][0][2]);
            return ReadBCardGroups(monstervnum, chunk["BASIC"][0], 10, _ => 0)
                .Concat(ReadBCardGroups(monstervnum, chunk["CARD"][0], 4, group => (byte)(group + 1)))
                .Concat(ReadBCardGroups(monstervnum, chunk["MODE"][0], 4, _ => BCardSlots.Mode))
                .ToList();
        }

        private static IEnumerable<BCardDto> ReadBCardGroups(short monstervnum, string[] row, int groups, Func<int, byte> slotOf)
        {
            for (var i = 0; i < groups; i++)
            {
                var column = 5 * i + 2;
                var type = int.Parse(row[column]);
                if (type is <= 0 or 255)
                {
                    continue;
                }

                var first = int.Parse(row[column + 1]);
                var value = EffectValue.Decode(first);
                yield return new BCardDto
                {
                    NpcMonsterVNum = monstervnum,
                    Type = (BCardType.CardType)type,
                    SubType = (byte)((int.Parse(row[column + 3]) + 1) * 10 + 1 + (first < 0 ? 1 : 0)),
                    IsLevelScaled = value.IsLevelScaled,
                    IsLevelDivided = value.IsLevelDivided,
                    IsSecondLevelScaled = EffectValue.IsSecondLevelScaled(int.Parse(row[column + 2])),
                    FirstData = (short)value.Value,
                    SecondData = (short)(int.Parse(row[column + 2]) / 4),
                    Recipient = (BCardRecipient)byte.Parse(row[column + 4]),
                    Slot = slotOf(i),
                };
            }
        }

        private List<DropDto> ImportDrops(Dictionary<string, string[][]> chunk)
        {
            var monstervnum = Convert.ToInt16(chunk["VNUM"][0][2]);
            var drops = new List<DropDto>();

            for (var i = 2; i < chunk["ITEM"][0].Length - 3; i += 3)
            {
                // An emptied slot keeps its chance, and the slots after it still drop. A slot that
                // gives none of its item is empty too.
                var vnum = Convert.ToInt16(chunk["ITEM"][0][i]);
                var amount = Convert.ToInt32(chunk["ITEM"][0][i + 2]);
                if (vnum == -1 || amount <= 0)
                {
                    continue;
                }

                drops.Add(new DropDto
                {
                    VNum = vnum,
                    Amount = amount,
                    MonsterVNum = monstervnum,
                    DropChance = Convert.ToInt32(chunk["ITEM"][0][i + 1])
                });
            }

            return drops;
        }

        // Set on the map and event bosses (Ginseng, Chicken King, Lord Morcos...) and on no ordinary monster.
        private const long MapBossFlag = 0x40000000;

        private MonsterType ImportMonsterType(Dictionary<string, string[][]> chunk)
        {
            var monstervnum = Convert.ToInt16(chunk["VNUM"][0][2]);
            var unknownData = LoadUnknownData(chunk);
            if ((unknownData & MapBossFlag) != 0)
            {
                return MonsterType.Boss;
            }

            if (monstervnum >= 588 && monstervnum <= 607)
            {
                return MonsterType.Elite;
            }

            if (unknownData == -2147481593)
            {
                return MonsterType.Special;
            }

            return MonsterType.Unknown;
        }

        private byte Race(Dictionary<string, string[][]> chunk)
        {
            return Convert.ToByte(chunk["RACE"][0][2]);
        }

        private byte Level(Dictionary<string, string[][]> chunk)
        {
            return Convert.ToByte(chunk["LEVEL"][0][2]);
        }

        private long LoadUnknownData(Dictionary<string, string[][]> chunk)
        {
            return Convert.ToInt64(chunk["ETC"][0][2]);
        }

        private const int QuestGiverHostility = 20000;

        private static short? QuestOfHostility(string hostility) =>
            Convert.ToInt32(hostility) is var value && value > QuestGiverHostility ? (short)(value - QuestGiverHostility) : null;

        private short RequiredItem(Dictionary<string, string[][]> chunk)
        {
            if (ChestKeys.ByMonster.TryGetValue(Convert.ToInt16(chunk["VNUM"][0][2]), out var key))
            {
                return key;
            }

            var named = chunk["SETTING"][0][4];
            return Convert.ToInt16(named != "0" && ShouldLoadPetinfo(chunk) && !IsCollectable(chunk) ? chunk["PETINFO"][0][2] : named);
        }

        private bool IsCollectable(Dictionary<string, string[][]> chunk) =>
            Race(chunk) == (byte)MonsterRace.Object
            && (ObjectRaceType)Convert.ToByte(chunk["RACE"][0][3]) is ObjectRaceType.Collectable or ObjectRaceType.TradeGoods
            && (LoadUnknownData(chunk) & 2) != 0;

        private bool ShouldLoadPetinfo(Dictionary<string, string[][]> chunk)
        {
            var unknownData = LoadUnknownData(chunk);
            return !((unknownData != -2147481593) && (unknownData != -2147481599) && (unknownData != -1610610681));
        }

    }
}
