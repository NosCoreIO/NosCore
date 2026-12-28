//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.AbsenceService;

public interface IAbsenceService
{
    // Shows the character as offline to their friends and family, on every channel.
    Task AnnounceAsync(Character character, AccountClaim leaving);

    // Announces those who were expected back on a channel and did not come.
    Task AnnounceOverdueAsync();
}
