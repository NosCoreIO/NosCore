//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using JasperFx;
using JasperFx.CodeGeneration;
using Wolverine.Configuration;
using Wolverine.Runtime.Handlers;

namespace NosCore.GameObject.Messaging
{
    // Left alone, the generated handlers build each dependency's whole constructor graph inline,
    // so changing any service's constructor would break the server's build until it is regenerated.
    public sealed class ResolveHandlerDependenciesPolicy : IHandlerPolicy
    {
        public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
        {
            var dependencies = chains
                .SelectMany(chain => chain.Handlers)
                .SelectMany(call => call.HandlerType.GetConstructors()
                    .SelectMany(constructor => constructor.GetParameters())
                    .Concat(call.Method.GetParameters()))
                .Select(parameter => parameter.ParameterType)
                .Distinct()
                .Where(container.HasRegistrationFor);
            foreach (var dependency in dependencies)
            {
                rules.AlwaysUseServiceLocationFor(dependency);
            }
        }
    }
}
