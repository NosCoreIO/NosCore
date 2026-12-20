//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.GameObject.Ecs;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FamilyService;

namespace NosCore.GameObject.Services.SkillService
{
    public interface IPassiveSkillService
    {
        /// <summary>What the character's training courses and tomes add, for as long as they are known, and
        /// the bonuses their family won.</summary>
        IReadOnlyList<BCardDto> GetBCards(PlayerComponentBundle character);
    }

    public sealed class PassiveSkillService(INpcCombatCatalog catalog) : IPassiveSkillService, ISingletonService
    {
        // Read on every regeneration step and every hit, so it walks the skills without copying them.
        public IReadOnlyList<BCardDto> GetBCards(PlayerComponentBundle character)
        {
            var family = character.FamilyBonusBCards();
            List<BCardDto>? cards = null;
            foreach (var (_, skill) in character.Skills)
            {
                if (skill.Skill.IsPassive())
                {
                    var skillCards = catalog.GetSkillBCards(skill.SkillVNum);
                    if (skillCards.Count > 0)
                    {
                        (cards ??= new List<BCardDto>(skillCards.Count + family.Count)).AddRange(skillCards);
                    }
                }
            }

            if (cards == null)
            {
                return family;
            }

            cards.AddRange(family);
            return cards;
        }
    }
}
