//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.GameObject.Ecs;
using System.Linq;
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
        public IReadOnlyList<BCardDto> GetBCards(PlayerComponentBundle character) =>
            character.Skills.Values
                .Where(s => s.Skill.IsPassive())
                .SelectMany(s => catalog.GetSkillBCards(s.SkillVNum))
                .Concat(character.FamilyBonusBCards())
                .ToList();
    }
}
