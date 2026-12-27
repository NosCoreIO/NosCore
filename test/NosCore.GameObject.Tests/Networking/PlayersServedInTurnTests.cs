//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Handlers.Quest;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.PacketHandlers.Group;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Networking
{
    // A player can leave while the ones before them are served, and reading them then fails. In a plain loop or query
    // the players after them get nothing.
    [TestClass]
    public class PlayersServedInTurnTests
    {
        private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            | BindingFlags.Static | BindingFlags.DeclaredOnly;

        private static readonly Type[] ServesSafely =
        [
            typeof(ClientSessionExtensions),
            // Loops over drops and catches what each of them throws.
            typeof(QuestDropHandler),
        ];

        private static IEnumerable<MethodInfo> Methods => new[] { typeof(ClientSession).Assembly, typeof(PartyLocationPacketHandler).Assembly }
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => !ServesSafely.Contains(type) && !ServesSafely.Contains(type.DeclaringType))
            .SelectMany(type => type.GetMethods(Declared));

        [TestMethod]
        public void NoLoopThatAwaitsOrQueuesWorkGoesOverPlayers()
        {
            var loops = Methods
                .Where(method => (typeof(IAsyncStateMachine).IsAssignableFrom(method.DeclaringType) || ReadsThePlayersOfARun(method))
                    && MethodCalls.In(method).Any(call => call.Name == nameof(IEnumerable<>.GetEnumerator)
                        && Elements(call.DeclaringType).Any(HoldsAPlayer)))
                .Select(Name).ToList();

            Assert.IsEmpty(loops, $"{string.Join(", ", loops)} loops over players and serves them later. Use "
                + $"{nameof(ClientSessionExtensions.ForEachPlayerAsync)}, which goes on with the others when one of them leaves.");
        }

        [TestMethod]
        public void NoQueryReadsTheCharacterOfASessionThatMayBeGone()
        {
            var queries = Methods.SelectMany(method =>
            {
                var calls = MethodCalls.In(method).ToList();
                return calls.Where((call, i) => call is MethodInfo lambda && ReadsTheCharacterOfItsSession(lambda)
                        && !IsSafeWithPlayers(calls.Skip(i + 1).FirstOrDefault(next => !next.IsConstructor)))
                    .Select(_ => Name(method));
            }).Distinct().ToList();

            Assert.IsEmpty(queries, $"{string.Join(", ", queries)} reads session.Character in a query. Use "
                + $"{nameof(ClientSessionExtensions.WherePlayer)} or {nameof(ClientSessionExtensions.Characters)}, which leave out whoever is gone.");
        }

        // A run queues what it does for its players, so there a loop that never awaits is no safer.
        private static bool ReadsThePlayersOfARun(MethodInfo method) => MethodCalls.In(method)
            .Any(call => call.DeclaringType == typeof(ScriptedInstanceRun) && call.Name == nameof(ScriptedInstanceRun.Players));

        private static bool ReadsTheCharacterOfItsSession(MethodInfo method) =>
            method.Name.Contains(">b__", StringComparison.Ordinal)
            && method.GetParameters().Any(parameter => parameter.ParameterType == typeof(ClientSession))
            && MethodCalls.In(method).Any(call => call.DeclaringType == typeof(ClientSession) && call.Name == $"get_{nameof(ClientSession.Character)}");

        private static bool IsSafeWithPlayers(MethodBase? receiver) =>
            receiver?.DeclaringType == typeof(ISessionRegistry) || receiver?.DeclaringType == typeof(SessionRegistryExtensions)
            || receiver?.DeclaringType == typeof(ClientSessionExtensions);

        private static IEnumerable<Type> Elements(Type? collection) => collection == null ? []
            : collection.GetInterfaces().Append(collection)
                .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                .Select(type => type.GenericTypeArguments[0]);

        private static bool HoldsAPlayer(Type type) => type == typeof(ClientSession) || type == typeof(PlayerComponentBundle)
            || type.FullName?.StartsWith("System.", StringComparison.Ordinal) == true && type.GenericTypeArguments.Any(HoldsAPlayer);

        private static string Name(MethodInfo method) => $"{method.DeclaringType?.FullName}.{method.Name}";
    }
}
