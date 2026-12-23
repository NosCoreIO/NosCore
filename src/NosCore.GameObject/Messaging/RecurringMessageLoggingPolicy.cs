//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using JasperFx;
using JasperFx.CodeGeneration;
using Microsoft.Extensions.Logging;
using Wolverine.Configuration;
using Wolverine.Runtime.Handlers;

namespace NosCore.GameObject.Messaging
{
    public sealed class RecurringMessageLoggingPolicy : IHandlerPolicy
    {
        public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
        {
            foreach (var chain in chains)
            {
                if (chain.MessageType.IsAssignableTo(typeof(IRecurringMessage)))
                {
                    chain.ProcessingLogLevel = LogLevel.None;
                    chain.SuccessLogLevel = LogLevel.None;
                }
            }
        }
    }
}
