//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using JetBrains.Annotations;
using NosCore.GameObject.Services.PlayerActionLogService;
using System.Threading.Tasks;

namespace NosCore.GameObject.Messaging.ScheduledJobs
{
    [UsedImplicitly]
    public sealed class FlushPlayerActionLogHandler(IPlayerActionLogService playerActionLog)
    {
        [UsedImplicitly]
        public Task Handle(FlushPlayerActionLogMessage _) => playerActionLog.FlushAsync();
    }
}
