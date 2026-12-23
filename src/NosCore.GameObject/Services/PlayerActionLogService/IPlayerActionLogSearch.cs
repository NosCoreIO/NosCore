//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.PlayerActionLogService
{
    public interface IPlayerActionLogSearch
    {
        // Newest first.
        Task<IReadOnlyList<PlayerActionLogEntry>> SearchAsync(PlayerActionLogFilter filter);
    }
}
