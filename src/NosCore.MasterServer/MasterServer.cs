//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NosCore.Core;
using NosCore.Core.Hosting;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.Helpers;
using NosCore.Shared.I18N;
using Microsoft.Extensions.Logging;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.MasterServer
{
    public class MasterServer(IOptions<MasterConfiguration> masterConfiguration, ILogger<MasterServer> logger, 
            ILogLanguageLocalizer<LogLanguageKey> logLanguage)
        : BackgroundService
    {
        protected override Task ExecuteAsync(CancellationToken stoppingToken)
        {
            StartupMemory.Release();
            logger.LogInformation(logLanguage[LogLanguageKey.SUCCESSFULLY_LOADED]);
            ConsoleHelper.AppendTitle($@" - Port : {masterConfiguration.Value.Port}");

            return Task.CompletedTask;
        }
    }
}
