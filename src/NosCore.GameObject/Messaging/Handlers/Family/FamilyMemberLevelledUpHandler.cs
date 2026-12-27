//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.FamilyService;

namespace NosCore.GameObject.Messaging.Handlers.Family
{
    [UsedImplicitly]
    public sealed class FamilyMemberLevelledUpHandler(IFamilyContributionService familyContributionService)
    {
        [UsedImplicitly]
        public async Task Handle(FamilyMemberLevelledUpEvent evt)
        {
            if (evt.Level > evt.PreviousLevel)
            {
                await familyContributionService.CharacterLevelledUpAsync(evt.FamilyId, evt.CharacterId, evt.CharacterName,
                    evt.PreviousLevel, evt.Level, evt.Boosted);
            }

            if (evt.HeroLevel > evt.PreviousHeroLevel)
            {
                await familyContributionService.ChampionLevelledUpAsync(evt.FamilyId, evt.CharacterName, evt.PreviousHeroLevel, evt.HeroLevel);
            }
        }
    }
}
