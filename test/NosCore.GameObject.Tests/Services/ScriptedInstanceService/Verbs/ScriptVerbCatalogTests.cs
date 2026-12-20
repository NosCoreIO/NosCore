//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.ScriptedInstanceService.Verbs;
using NosCore.GameObject.Services.ScriptedInstanceService.Verbs.Portals;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService.Verbs
{
    [TestClass]
    public class ScriptVerbCatalogTests
    {
        private TestWorld World;

        [TestInitialize]
        public async Task SetupAsync() => World = await TestWorld.CreateAsync();

        [TestMethod]
        public void EveryVerbRecordHasExactlyOneHandler()
        {
            var assembly = typeof(IScriptVerbHandler).Assembly;
            var handled = assembly.GetTypes()
                .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IScriptVerbHandler).IsAssignableFrom(t))
                .SelectMany(t => t.GetInterfaces().Where(i => i.IsGenericType && typeof(IScriptVerbHandler).IsAssignableFrom(i)))
                .Select(i => i.GetGenericArguments()[0])
                .ToList();
            var verbs = assembly.GetTypes()
                .Where(t => t.Namespace?.StartsWith(typeof(IScriptVerbHandler).Namespace + ".", StringComparison.Ordinal) == true
                    && (t.Name.EndsWith("Verb", StringComparison.Ordinal) || t.Name.EndsWith("Query", StringComparison.Ordinal)))
                .ToList();

            CollectionAssert.AreEquivalent(verbs, handled);
        }

        [TestMethod]
        public void AVerbIsHandedToItsOwnHandler()
        {
            Assert.IsInstanceOfType<SpawnPortalHandler>(World.ScriptVerbs.Verb<SpawnPortalVerb>());
            Assert.IsInstanceOfType<IsPortalOpenHandler>(World.ScriptVerbs.Query<IsPortalOpenQuery, bool>());
        }
    }
}
