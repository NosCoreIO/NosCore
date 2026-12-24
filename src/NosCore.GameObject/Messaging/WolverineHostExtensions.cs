//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using JasperFx.Core;
using JasperFx.CodeGeneration;
using JasperFx.CodeGeneration.Model;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NodaTime;
using NodaTime.Serialization.SystemTextJson;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.Messaging.Events;
using NosCore.Shared.Configuration;
using Wolverine;
using Wolverine.Postgresql;
using Wolverine.Postgresql.Transport;
using Wolverine.RabbitMQ;
using IMessage = NosCore.GameObject.InterChannelCommunication.Messages.IMessage;

namespace NosCore.GameObject.Messaging
{
    public static class WolverineHostExtensions
    {
        // A queue that hands over a full batch waits 250 ms before reading again, so the batch
        // size caps how many requests a node takes per second: Wolverine's 20 lets the master fall
        // behind once a channel has a few hundred players.
        private const int MessagesPerPoll = 1000;

        // Nothing here is sent for later, so the loop that releases scheduled messages only has
        // retries to move.
        private static readonly TimeSpan ScheduledMessagePolling = TimeSpan.FromSeconds(5);

        // Pinning ApplicationAssembly scopes Wolverine's default scan so it doesn't
        // sweep every loaded native runtime DLL looking for IWolverineExtension impls
        // — that's what produced the "To disable automatic Wolverine extension finding"
        // startup notice. Handler convention stays enabled unless the caller turns it
        // off, so new *Handler classes are picked up without an explicit registration.
        public static IHostBuilder UseNosCoreWolverine(this IHostBuilder builder, IConfiguration configuration,
            InterChannelNode node, Action<WolverineOptions>? configure = null)
        {
            var messaging = configuration.GetSection("Messaging").Get<MessagingConfiguration>() ?? new MessagingConfiguration();
            var database = configuration.GetSection("Database").Get<SqlConnectionConfiguration>()
                ?? throw new InvalidOperationException("Database configuration is required for inter-channel messaging");

            builder.ConfigureServices(services =>
            {
                services.AddSingleton(messaging);
                services.AddSingleton(node);
                services.AddSingleton<MasterLink>();
                services.AddTransient<MasterBus>();
            });

            return builder.UseWolverine(opts =>
            {
                opts.ServiceName = node.ServiceName;
                opts.ApplicationAssembly = typeof(WolverineHostExtensions).Assembly;

                // The handlers are generated ahead of time into the server's own project, so no server
                // carries a compiler. A handler added or changed since then fails the start until the
                // server is run once with `codegen`.
                var server = Assembly.GetEntryAssembly()
                    ?? throw new InvalidOperationException("The server assembly is needed to find its generated handlers");
                opts.CodeGeneration.TypeLoadMode = TypeLoadMode.Static;
                opts.CodeGeneration.ApplicationAssembly = server;
                opts.CodeGeneration.GeneratedCodeOutputPath = Path.Combine(AppContext.BaseDirectory,
                    "..", "..", "src", server.GetName().Name ?? "", "Internal", "Generated");

                // Wolverine's code generation only sees the IServiceCollection, not Autofac, so
                // handlers backed by Autofac registrations take IServiceProvider and resolve there.
                opts.ServiceLocationPolicy = ServiceLocationPolicy.AlwaysAllowed;
                opts.Policies.Add<RecurringMessageLoggingPolicy>();
                opts.Policies.Add<ResolveHandlerDependenciesPolicy>();
                opts.Policies.Add<TransientFailureRetryPolicy>();
                opts.UseSystemTextJsonForSerialization(ConfigureMessageSerialization);
                ConfigureTransport(opts, messaging, database, node);
                configure?.Invoke(opts);
            }, ExtensionDiscovery.ManualOnly);
        }

        // `codegen` writes the server's handlers into its project instead of starting it.
        public static async Task RunOrGenerateHandlersAsync(this IHost host, string[] args)
        {
            if (args is not ["codegen", ..])
            {
                await host.RunAsync();
                return;
            }

            var collections = host.Services.GetServices<ICodeFileCollection>().ToArray();
            var builder = new DynamicCodeBuilder(host.Services, collections)
            {
                ServiceVariableSource = host.Services.GetService<IServiceVariableSource>()
            };
            builder.DeleteAllGeneratedCode();
            builder.WriteGeneratedCode(file => Console.WriteLine(file));
        }

        public static void ConfigureMessageSerialization(JsonSerializerOptions json)
        {
            json.ConfigureForNodaTime(DateTimeZoneProviders.Tzdb);
            json.Converters.Add(new PolymorphicJsonConverter<IMessage>());
        }

        private static void ConfigureTransport(WolverineOptions opts, MessagingConfiguration messaging,
            SqlConnectionConfiguration database, InterChannelNode node)
        {
            if (messaging.Transport == MessagingTransport.RabbitMq)
            {
                opts.UseRabbitMq(new Uri(messaging.RabbitMqUri
                    ?? throw new InvalidOperationException("Messaging.RabbitMqUri is required when Messaging.Transport is RabbitMq")))
                    .AutoProvision();
                opts.ListenToRabbitQueue(node.QueueName).BufferedInMemory();
                if (node.HearsNews)
                {
                    opts.ListenToRabbitQueue(InterChannelNode.NewsQueueOf(node.QueueName)).BufferedInMemory();
                }

                if (node.HearsReports)
                {
                    opts.ListenToRabbitQueue(InterChannelNode.ReportQueue).ProcessInline();
                }

                opts.Publish(rule =>
                {
                    rule.MessagesImplementing<IMasterRequest>();
                    rule.ToRabbitQueue(InterChannelNode.MasterQueue).BufferedInMemory();
                });
                opts.Publish(rule =>
                {
                    rule.MessagesImplementing<IMasterReport>();
                    rule.ToRabbitQueue(InterChannelNode.ReportQueue).SendInline();
                });
                return;
            }

            // Each node keeps its envelope storage in its own schema so a node never
            // recovers envelopes addressed to another one; only the queue tables are shared.
            opts.UsePostgresqlPersistenceAndTransport(database.ConnectionString, $"wolverine_{node.QueueName}",
                    transportSchema: "wolverine_queues")
                .AutoProvision()
                .EnableQueueNotifications();
            opts.Durability.Mode = DurabilityMode.Solo;
            Listen(node.QueueName).BufferedInMemory().UseForReplies();
            if (node.HearsNews)
            {
                Listen(InterChannelNode.NewsQueueOf(node.QueueName)).BufferedInMemory();
            }

            if (node.HearsReports)
            {
                Listen(InterChannelNode.ReportQueue).UseDurableInbox().Sequential();
            }

            opts.Publish(rule =>
            {
                rule.MessagesImplementing<IMasterRequest>();
                rule.ToPostgresqlQueue(InterChannelNode.MasterQueue).BufferedInMemory();
            });
            opts.Publish(rule =>
            {
                rule.MessagesImplementing<IMasterReport>();
                rule.ToPostgresqlQueue(InterChannelNode.ReportQueue).UseDurableOutbox();
            });

            PostgresqlListenerConfiguration Listen(string queue) => opts.ListenToPostgresqlQueue(queue)
                .PollingInterval(messaging.PollingIntervalMs.Milliseconds())
                .ScheduledMessagePollingInterval(ScheduledMessagePolling)
                .MaximumMessagesToReceive(MessagesPerPoll);
        }
    }
}
