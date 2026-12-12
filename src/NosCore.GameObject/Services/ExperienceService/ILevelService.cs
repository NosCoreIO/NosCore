//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.GameObject.Ecs;
using NosCore.Packets.ServerPackets.Player;

namespace NosCore.GameObject.Services.ExperienceService
{
    public interface ILevelService
    {
        LevPacket GenerateLev(PlayerComponentBundle player);

        Task SetLevelAsync(PlayerComponentBundle player, byte level);

        Task SetJobLevelAsync(PlayerComponentBundle player, byte jobLevel);

        Task SetHeroLevelAsync(PlayerComponentBundle player, byte level);
    }
}
