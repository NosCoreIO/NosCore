//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.Packets.ServerPackets.Player;
using System.Linq;

namespace NosCore.GameObject.Services.SkillService;

public static class SkillPackets
{
    /// <summary>The class's two basic attacks, which every character of the class holds.</summary>
    public static (short Primary, short Secondary) BasicSkills(this PlayerComponentBundle character)
    {
        var basics = character.Skills.Values.Where(s => s.Skill.IsBasicAttackOf(character.Class)).ToList();
        short Find(short castId) => basics.FirstOrDefault(s => s.Skill.CastId == castId)?.SkillVNum ?? 0;
        return (Find(0), Find(1));
    }

    public static SkiPacket GenerateSki(this PlayerComponentBundle characterEntity, bool useSpecialist)
    {
        // The client takes the first listed skill for the basic attack, so passives and upgrades go last.
        var ordered = characterEntity.Skills.Values
            .Where(s => s.Skill != null && s.Skill.IsHeldWhile(useSpecialist))
            .OrderBy(s => s.Skill.IsUpgrade())
            .ThenBy(s => s.Skill.IsPassive())
            .ThenBy(s => s.Skill.CastId)
            .ToList();

        var cardAttack = ordered.FirstOrDefault(s => s.Skill.IsSpecialist())?.SkillVNum ?? 0;
        var (primary, secondary) = characterEntity.BasicSkills();
        return new SkiPacket
        {
            PrimarySkillVnum = useSpecialist ? cardAttack : primary,
            SecondarySkillVnum = useSpecialist ? cardAttack : secondary,
            Skills = ordered.Select(s => (SkiSubPacket?)new SkiSubPacket
            {
                SkillVnum = s.SkillVNum,
                Level = s.Skill.IsTattoo() ? s.Level : null,
            }).ToList(),
        };
    }
}
