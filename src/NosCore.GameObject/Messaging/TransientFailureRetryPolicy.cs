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
using NosCore.GameObject.InterChannelCommunication;
using Wolverine.Configuration;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace NosCore.GameObject.Messaging
{
    // A master request that only reads is run again when the database drops it for a moment,
    // within the caller's ten second wait, instead of failing back to the channel.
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
