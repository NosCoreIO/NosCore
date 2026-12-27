//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterRankingService;
using NosCore.GameObject.Services.FactionWarService;
using NosCore.GameObject.Services.TalentArenaService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.WorldEntryService;

public sealed class RankingStep(ICharacterRankingService characterRankingService, IClock clock) : IWorldEntryStep
{
    public int Order => 1800;

    public async Task SendAsync(ClientSession session)
    {
        var rankings = await characterRankingService.GetRankingsAsync();
        await session.SendPacketsAsync(rankings.GenerateLists());
        var now = clock.GetCurrentInstant();
        await session.Character.StartSeasonIfDueAsync(now);
        await session.Character.StartMasterArenaSeasonIfDueAsync(now);
        await session.SendPacketAsync(session.Character.GenerateScr());
    }
}
