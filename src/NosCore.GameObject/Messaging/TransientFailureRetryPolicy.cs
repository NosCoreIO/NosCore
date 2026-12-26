//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Data.Common;
using JasperFx;
using JasperFx.CodeGeneration;
using JasperFx.Core;
using NosCore.Dao;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Services.CatchUpService;
using Wolverine.Configuration;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace NosCore.GameObject.Messaging
{
    // A master request that only reads is run again when the database drops it for a moment,
    // within the caller's ten second wait, instead of failing back to the channel. Nobody waits for a
    // report, so one that could not be stored is tried for longer.
    public sealed class TransientFailureRetryPolicy : IHandlerPolicy
    {
        public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
        {
            foreach (var chain in chains)
            {
                if (chain.MessageType.IsAssignableTo(typeof(IRetrySafeRequest)))
                {
                    chain.OnException(IsTransient).RetryWithCooldown(50.Milliseconds(), 250.Milliseconds(), 1.Seconds());
                }

                if (chain.MessageType.IsAssignableTo(typeof(IMasterReport)))
                {
                    chain.OnException(e => e is DaoWriteFailedException || IsTransient(e))
                        .RetryWithCooldown(50.Milliseconds(), 250.Milliseconds(), 1.Seconds())
                        .Then.ScheduleRetry(1.Minutes(), 10.Minutes(), 1.Hours());
                }

                if (chain.MessageType == typeof(ChannelMessage))
                {
                    chain.OnException<CatchUpInterruptedException>().ScheduleRetry(5.Seconds(), 30.Seconds(), 2.Minutes());
                }
            }
        }

        public static bool IsTransient(Exception exception)
        {
            for (Exception? current = exception; current != null; current = current.InnerException)
            {
                if (current is DbException { IsTransient: true })
                {
                    return true;
                }
            }

            return false;
        }
    }
}
