//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterRankingService;

public interface IRankingMonthCloseService
{
    // Settles the places of the month that ended and sends their prizes, once.
    Task CloseIfDueAsync();
}
