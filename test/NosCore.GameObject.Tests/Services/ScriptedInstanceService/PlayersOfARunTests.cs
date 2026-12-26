//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService
{
    // A player can leave while a run serves the ones before them. A plain loop then fails on them and the players
    // after them get nothing.
    [TestClass]
    public class PlayersOfARunTests
    {
        private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            | BindingFlags.Static | BindingFlags.DeclaredOnly;

        [TestMethod]
        public void NoLoopGoesOverThePlayersOfARun()
        {
            var loops = typeof(ScriptedInstanceRun).Assembly.GetTypes()
                .SelectMany(type => type.GetMethods(Declared))
                .Where(method =>
                {
                    var calls = MethodCalls.In(method).ToList();
                    return calls.Any(call => call.DeclaringType == typeof(ScriptedInstanceRun) && call.Name == nameof(ScriptedInstanceRun.Players))
                        && calls.Any(call => call.Name == nameof(IEnumerable<ClientSession>.GetEnumerator)
                            && call.DeclaringType?.GenericTypeArguments is [var item] && item == typeof(ClientSession));
                })
                .Select(method => method.DeclaringType?.FullName).ToList();

            Assert.IsEmpty(loops, $"{string.Join(", ", loops)} loops over the players of a run. Use "
                + $"{nameof(ClientSessionExtensions.ForEachPlayerAsync)}, which goes on with the others when one of them leaves.");
        }
    }
}
