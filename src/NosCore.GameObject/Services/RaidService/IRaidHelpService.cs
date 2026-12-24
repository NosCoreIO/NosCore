//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;

namespace NosCore.GameObject.Services.RaidService
{
    public interface IRaidHelpService
    {
        // Records a win above the raid's recommended level. False when the character already helped in that raid today.
        bool TryRecord(PlayerComponentBundle player, short raidId);
    }
}
