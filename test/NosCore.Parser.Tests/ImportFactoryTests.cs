//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Parser.Parsers;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class ImportFactoryTests
    {
        [TestMethod]
        public void EveryImporterRunsExactlyOnce()
        {
            var importers = typeof(CardParser).Assembly.GetTypes()
                .Where(t => typeof(IImporter).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false })
                .OrderBy(t => t.Name)
                .ToList();

            CollectionAssert.AreEqual(importers, ImportFactory.Importers.OrderBy(t => t.Name).ToList());
        }
    }
}
