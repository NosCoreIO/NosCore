//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterRankingService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

// The reputation icon can be a place in the ranking, so the ranking has to be there before the character is drawn.
public sealed class RankingBuildStep(ICharacterRankingService characterRankingService, IClock clock) : IWorldEntryStep
{
    public int Order => -300;

    public Task SendAsync(ClientSession session)
    {
        session.Character.StartRankingMonthIfDue(clock.GetCurrentInstant());
        return characterRankingService.GetRankingsAsync();
    }
}
