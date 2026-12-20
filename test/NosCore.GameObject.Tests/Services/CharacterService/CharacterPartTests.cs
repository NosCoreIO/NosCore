//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.CharacterService
{
    [TestClass]
    public class CharacterPartTests
    {
        // Two parts on one order would load and save in whatever order the container lists them.
        [TestMethod]
        public async Task NoTwoCharacterPartsShareAnOrder()
        {
            var world = await TestWorld.CreateAsync();

            var shared = world.Create<IEnumerable<ICharacterPart>>()
                .GroupBy(p => p.Order)
                .Where(g => g.Count() > 1)
                .Select(g => $"{g.Key}: {string.Join(", ", g.Select(p => p.GetType().Name))}")
                .ToList();

            Assert.AreEqual(0, shared.Count, string.Join("; ", shared));
        }
    }
}
