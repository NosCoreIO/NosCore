//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;

namespace NosCore.GameObject.Services.CharacterRankingService;

public interface ICharacterRankingBuildService
{
    // Builds the day's rankings when the last ones are from before 5 AM.
    Task BuildIfDueAsync();
}
