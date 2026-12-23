//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using NosCore.GameObject.BCardEffects;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.ItemGenerationService;

namespace NosCore.GameObject.Services.ExperienceService
{
    public sealed class ExperienceBonusService(IHeldEffectService heldEffects) : IExperienceBonusService
    {
        public ExperienceBonus GetBonus(PlayerComponentBundle player)
        {
            var totals = new ExperienceTotals();
            foreach (var bCard in heldEffects.Of(player))
            {
                BCardEffectDispatch.ApplyExperience(new BCardLineContext<ExperienceTotals>(totals, bCard, player.Level));
            }

            return new ExperienceBonus(totals.Experience, totals.JobExperience, totals.HeroExperience, totals.Reputation,
                totals.NoExperience, totals.FairyExperience);
        }
    }
}
