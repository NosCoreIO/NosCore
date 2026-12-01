//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Services.PenaltyService;

namespace NosCore.GameObject.Ecs.Extensions;

public static class ReputationExtensions
{
    public static async Task<bool> MayGainReputationAsync(this PlayerComponentBundle player, IPenaltyService penaltyService) =>
        !await penaltyService.IsRunningAsync(player.AccountId, PenaltyType.BlockRep);

    // Nothing is given while a BlockRep penalty runs on the account.
    public static async Task<bool> GainReputationAsync(this PlayerComponentBundle player, IPenaltyService penaltyService,
        long amount)
    {
        if (!await player.MayGainReputationAsync(penaltyService))
        {
            return false;
        }

        await player.SetReputationAsync(player.Reputation + amount);
        return true;
    }
}
