//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;

namespace NosCore.GameObject.Services.RaidService
{
    public interface IRaidEntryService
    {
        // The clears left to the character today in a raid allowing that many a day.
        int Remaining(long characterId, short raidId, byte perDay);

        Task UseAsync(long characterId, short raidId);
    }
}
