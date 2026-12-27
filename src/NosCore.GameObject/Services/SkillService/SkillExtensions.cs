//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Algorithm.AttributeService;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Services.SkillService
{
    public static class SkillExtensions
    {
        // Training courses, PvP boosts, tomes: never cast, and not tied to a class. Their CastId
        // is the passive's kind, so it overlaps the cast ids of real skills.
        public static bool IsPassive(this SkillDto skill) => skill.SkillType == 0;

        // The courses of kinds 0 to 2 raise strength, agility and intelligence. A passive has no skill to
        // upgrade, so its UpgradeSkill holds the points it gives.
        public static CharacterAttributes TrainedAttributes(this PlayerComponentBundle character)
        {
            return new CharacterAttributes(Points(0), Points(1), Points(2));

            int Points(short kind) => character.Skills.Values
                .Where(s => s.Skill.IsPassive() && s.Skill.CastId == kind).Max(s => (int?)s.Skill.UpgradeSkill) ?? 0;
        }

        // Strengthens the skill named in UpgradeSkill, which has to be known first.
        public static bool IsUpgrade(this SkillDto skill) => skill.SkillType == 2;

        public static IReadOnlyList<SkillDto> UpgradesOf(this PlayerComponentBundle character, SkillDto skill) =>
            character.Skills.Values
                .Select(s => s.Skill)
                .OfType<SkillDto>()
                .Where(s => s.UpgradeSkill == skill.SkillVNum && s.IsUpgrade())
                .OrderBy(s => s.SkillVNum)
                .ToList();

        // Upgrades lengthen the reach of the skill they strengthen and widen its area. The client counts them too.
        public static (byte Range, short TargetRange) ReachWith(this SkillDto skill, IReadOnlyList<SkillDto> upgrades) =>
            ((byte)Math.Min(byte.MaxValue, skill.Range + upgrades.Sum(u => u.Range)),
                (short)(skill.TargetRange + upgrades.Sum(u => u.TargetRange)));

        // A partner card's skills and a pet's own: the only kind a NosMate's skill bar holds.
        public static bool IsMateSkill(this SkillDto skill) => skill.SkillType == 5;

        // Every tattoo is a class 27 skill whose cast id is 39 plus its loa, the number a tattoo
        // pattern carries in EffectValue (bear 1, lion 2, eagle 3, snake 4, corrupt shadow 5).
        public static bool IsTattoo(this SkillDto skill) => skill.Class == 27;

        public static bool IsTattooOfLoa(this SkillDto skill, int loa) => skill.IsTattoo() && skill.CastId == 39 + loa;

        // Specialist card skills start at the pyjama card's class.
        public static bool IsSpecialist(this SkillDto skill) => skill.Class >= 32;

        // A specialist's skills replace those of the class while transformed; a tattoo stays on the skin either way.
        public static bool IsHeldWhile(this SkillDto skill, bool transformed) =>
            skill.IsTattoo() || skill.IsSpecialist() == transformed;

        // A class's two basic attacks are its active skills with cast ids 0 and 1.
        public static bool IsBasicAttackOf(this SkillDto skill, CharacterClassType @class) =>
            skill.SkillType == 1 && skill.Class == (byte)@class && skill.CastId is 0 or 1;
    }
}
