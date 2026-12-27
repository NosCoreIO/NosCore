//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NosCore.Core;
using NosCore.Core.Hosting;
using NosCore.Core.Configuration;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.Networking;
using NosCore.Shared.Helpers;
using NosCore.Shared.I18N;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.LoginServer
{
    public class LoginServer(IOptions<LoginConfiguration> loginConfiguration, NetworkManager networkManager,
            ILogger<LoginServer> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage, Channel channel, IChannelHub channelHubClient)
        : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            StartupMemory.Release();
            ConsoleHelper.AppendTitle($@" - Port : {Convert.ToInt32(loginConfiguration.Value.Port)}");

            var connectTask = channelHubClient.BindUntilConnectedAsync(channel, () => Task.CompletedTask, logger, logLanguage,
                stoppingToken);

            var listenTask = networkManager.RunServerAsync(stoppingToken);
            // The master is pinged until the server stops, so a listener that failed is only noticed on its own.
            await await Task.WhenAny(connectTask, listenTask);
            await Task.WhenAll(connectTask, listenTask);
        }
    }
}
