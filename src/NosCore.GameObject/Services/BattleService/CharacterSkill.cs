using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.Services.BattleService
{
    public class CharacterSkill : CharacterSkillDto
    {
        public Instant? LastUse { get; set; }

        public Duration? CommittedCooldown { get; set; }

        // Whoever this cast hit gave it back at once.
        public bool IsCooldownForgiven { get; set; }

        public required SkillDto Skill { get; set; }
    }
}
