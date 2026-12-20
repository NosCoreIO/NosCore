//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterRankingService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class RankingStep(ICharacterRankingService characterRankingService) : IWorldEntryStep
{
    public int Order => 1800;

    public async Task SendAsync(ClientSession session)
    {
        var rankings = await characterRankingService.GetRankingsAsync();
        await session.SendPacketAsync(rankings.GeneratePopularityList());
        await session.SendPacketAsync(rankings.GenerateReputationList());
        await session.SendPacketAsync(rankings.GenerateCombatPointsList());
    }
}
