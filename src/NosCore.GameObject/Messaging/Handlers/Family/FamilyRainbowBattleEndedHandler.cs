//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.FamilyService;

namespace NosCore.GameObject.Messaging.Handlers.Family
{
    [UsedImplicitly]
    public sealed class FamilyRainbowBattleEndedHandler(IFamilyContributionService familyContributionService)
    {
        [UsedImplicitly]
        public async Task Handle(RainbowBattleEndedEvent evt)
        {
            foreach (var family in evt.Finishers.GroupBy(s => s.FamilyId))
            {
                await familyContributionService.RainbowBattleEndedAsync(family.Key,
                    family.Select(s => s.CharacterId).ToList(),
                    family.Where(s => s.Won).Select(s => s.CharacterId).ToList());
            }
        }
    }
}
