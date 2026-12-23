//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.Enumerations;
using System.Collections.Generic;

namespace NosCore.Parser.Parsers
{
    public sealed record ScriptRunRewardLine(short? SkillVNum = null, short? ItemVNum = null, short Amount = 1,
        sbyte Rare = 0, byte Upgrade = 0, byte? Level = null, byte? JobLevel = null, Game18NConstString? Line = null, Game18NConstString? Notice = null);

    // What each tutorial "run" step hands over, in order, as one packet trace per run shows it. The rare and
    // upgrade of each item are those of that single trace.
    public static class ScriptRunRewards
    {
        public static readonly IReadOnlyDictionary<short, ScriptRunRewardLine[]> All =
            new Dictionary<short, ScriptRunRewardLine[]>
            {
                [4] =
                [
                    new(SkillVNum: 20, Line: Game18NConstString.LearnedBeginnerCoursePhysicalStrength),
                    new(SkillVNum: 24, Line: Game18NConstString.LearnedBeginnerSpeedCourse),
                    new(SkillVNum: 28, Line: Game18NConstString.LearnedBeginnerIntelligenceDevelopment),
                    new(SkillVNum: 52, Line: Game18NConstString.LearnedBeginnerHPRecovery,
                        Notice: Game18NConstString.BasicSkillsLearned),
                ],
                [5] =
                [
                    new(SkillVNum: 202, Line: Game18NConstString.LearnedStrongHitSkill),
                    new(SkillVNum: 203),
                ],
                [7] =
                [
                    new(ItemVNum: 14, Rare: 2, Line: Game18NConstString.ReceivedAdventurerUniform,
                        Notice: Game18NConstString.ReceivedAdventurerUniform),
                ],
                [10] =
                [
                    new(ItemVNum: 3, Upgrade: 1, Line: Game18NConstString.ReceivedWoodenSword,
                        Notice: Game18NConstString.ReceivedWoodenSword),
                ],
                [14] =
                [
                    new(SkillVNum: 204, Line: Game18NConstString.LearnedStrengthenSwingSkill),
                    new(SkillVNum: 210),
                    new(SkillVNum: 301),
                ],
                [15] = [new(Level: 10)],
                [19] = [new(Level: 14, JobLevel: 15)],
                [20] = [new(Level: 15, JobLevel: 16)],
                [21] = [new(Level: 16, JobLevel: 17)],
                [22] = [new(Level: 17, JobLevel: 18)],
                [23] =
                [
                    new(ItemVNum: 62, Upgrade: 3, Line: Game18NConstString.CombinationThreeAdventuerShoesReceived,
                        Notice: Game18NConstString.CombinationThreeAdventuerShoesReceived),
                ],
                [24] = [new(JobLevel: 19)],
                [28] =
                [
                    new(ItemVNum: 2018, Line: Game18NConstString.ReceivedDeliciousLunch,
                        Notice: Game18NConstString.ReceivedDeliciousLunch),
                ],
            };
    }
}
