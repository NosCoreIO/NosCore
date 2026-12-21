//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.ScheduledJobs;
using NosCore.Shared.I18N;
using Wolverine;

namespace NosCore.GameObject.Tests.Messaging
{
    [TestClass]
    public class RecurringMessageRegistrationTests
    {
        [TestMethod]
        public void EachRecurringMessageGetsItsOwnPublisher()
        {
            var services = new ServiceCollection();
            services.AddSingleton(new Mock<IMessageBus>().Object);
            services.AddSingleton(new Mock<ILogLanguageLocalizer<LogLanguageKey>>().Object);
            services.AddSingleton(TimeProvider.System);
            services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
            services.AddSingleton<ILoggerFactory, LoggerFactory>();

            services.AddRecurringMessage<SaveAllSessionsMessage>(TimeSpan.FromMinutes(5));
            services.AddRecurringMessage<TickTimeSpacesMessage>(TimeSpan.FromSeconds(1));

            var hosted = services.BuildServiceProvider().GetServices<IHostedService>().ToList();
            CollectionAssert.AreEquivalent(
                new[] { typeof(RecurringMessagePublisher<SaveAllSessionsMessage>), typeof(RecurringMessagePublisher<TickTimeSpacesMessage>) },
                hosted.Select(h => h.GetType()).ToArray());
        }
    }
}
