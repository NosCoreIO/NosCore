//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Services.ItemGenerationService;

namespace NosCore.GameObject.Tests.Services.ItemCatalogTests
{
    [TestClass]
    public class ItemCatalogTests
    {
        private static ItemCatalog Catalog() => new(new List<ItemDto>
        {
            new() { VNum = 1, Effect = ItemEffectType.NoEffect },
            new() { VNum = 1046, Effect = ItemEffectType.Gold },
            new() { VNum = 9039, Effect = ItemEffectType.SoulRevival },
            new() { VNum = 1365, Effect = ItemEffectType.SoulRevival },
            new() { VNum = 1014, Material = MaterialType.CellaPowder },
        });

        [TestMethod]
        public void TheItemCarryingAnEffectIsFound() =>
            Assert.AreEqual((short)1046, Catalog().GetItemWithEffect(ItemEffectType.Gold)?.VNum);

        [TestMethod]
        public void TheLowestVnumWinsWhenItemsShareAnEffect() =>
            Assert.AreEqual((short)1365, Catalog().GetItemWithEffect(ItemEffectType.SoulRevival)?.VNum);

        [TestMethod]
        public void AnEffectNoItemCarriesFindsNothing() =>
            Assert.IsNull(Catalog().GetItemWithEffect(ItemEffectType.CuarryBankSavingsBook));

        [TestMethod]
        public void AMaterialGivesItsItem() =>
            Assert.AreEqual((short)1014, Catalog().GetMaterialVNum(MaterialType.CellaPowder));

        [TestMethod]
        public void AMaterialNoItemIsGivesZero() =>
            Assert.AreEqual((short)0, Catalog().GetMaterialVNum(MaterialType.RiverSand));

        [TestMethod]
        public void AnItemIsFoundByItsVnum() =>
            Assert.AreEqual(ItemEffectType.Gold, Catalog().GetItem(1046)?.Effect);

        [TestMethod]
        [DataRow(2, 2, 1)]
        [DataRow(2, 11, 3)]
        [DataRow(4, 4, 1)]
        [DataRow(31, 1, 0)]
        public void ACardIsNumberedAmongItsClassesCards(int @class, int morph, int number)
        {
            var catalog = new ItemCatalog(new[] { (2, 2), (2, 3), (2, 3), (2, 11), (4, 4), (31, 1) }
                .Select((c, i) => Card((short)(i + 1), c.Item1, c.Item2)).ToList());

            Assert.AreEqual(number, catalog.GetSpecialistNumber(Card(50, @class, morph)));
        }

        private static ItemDto Card(short vnum, int @class, int morph) =>
            new() { VNum = vnum, EquipmentSlot = EquipmentType.Sp, Class = (byte)@class, Morph = (short)morph };
    }
}
