//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//


using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.CharacterService;
using NosCore.Shared.Enumerations;

namespace NosCore.GameObject.Tests.Services.CharacterService
{
    [TestClass]
    public class ShownNamesTests
    {
        [TestMethod]
        [DataRow("Łukasz", "Lukasz", RegionType.FR, true)]
        [DataRow("Łukasz", "Lukasz", RegionType.PL, false)]
        [DataRow("Łukasz", "Łukasz", RegionType.CS, true)]
        [DataRow("Işığ", "Isig", RegionType.EN, true)]
        [DataRow("Peña", "Pena", RegionType.PL, true)]
        [DataRow("Peña", "Pena", RegionType.ES, false)]
        [DataRow("Lukasz", "Łukasz", RegionType.PL, false)]
        public void ANameIsKnownByWhatTheReadersClientShows(string name, string typed, RegionType reader, bool known)
        {
            Assert.AreEqual(known, name.IsShownAs(typed, reader));
        }

        [TestMethod]
        [DataRow("Lukasz", new[] { "Łukasz", "Lukasz" }, "Lukasz")]
        [DataRow("Lukasz", new[] { "Łukasz", "Lukaśz" }, null)]
        [DataRow("Lukasz", new[] { "Buddy", "Łukasz" }, "Łukasz")]
        public void TheNameAsWrittenWinsAndASharedOneNamesNobody(string typed, string[] names, string? found)
        {
            Assert.AreEqual(found, names.FindNamed(name => name, typed, RegionType.EN));
        }
    }
}
