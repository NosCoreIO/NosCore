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
    public sealed class ExperienceBonusService(IBuffService buffService, IEquipmentStatsService equipmentStatsService,
        IItemCatalog itemCatalog, ICardCatalog cardCatalog, SkillService.IPassiveSkillService passiveSkillService) : IExperienceBonusService
    {
        public ExperienceBonus GetBonus(PlayerComponentBundle player)
        {
            var totals = new ExperienceTotals();
            var cards = buffService.GetActiveBuffs(player).SelectMany(b => b.BCards)
                .Concat(equipmentStatsService.Resolve(player).BCards ?? [])
                .Concat(player.MedalBCards(itemCatalog, cardCatalog))
                .Concat(passiveSkillService.GetBCards(player));
            foreach (var bCard in cards)
            {
                BCardEffectDispatch.ApplyExperience(new BCardLineContext<ExperienceTotals>(totals, bCard, player.Level));
            }

            return new ExperienceBonus(totals.Experience, totals.JobExperience, totals.HeroExperience, totals.Reputation,
                totals.NoExperience, totals.FairyExperience);
        }
    }
}
