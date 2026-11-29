//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers;
using NosCore.Shared.I18N;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class PetTrainerBeadParserTests
    {
        private const short PetTrainerBead = 8570;
        private const short PetBead = 285;

        private readonly List<ItemDto> _items = new();
        private readonly List<ItemDto> _savedItems = new();
        private PetTrainerBeadParser _parser;

        [TestInitialize]
        public void Setup()
        {
            var items = new Mock<IDao<ItemDto, short>>();
            items.Setup(s => s.LoadAll()).Returns(_items);
            items.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<ItemDto>>()))
                .Callback<IEnumerable<ItemDto>>(rows => _savedItems.AddRange(rows))
                .ReturnsAsync(true);
            _parser = new PetTrainerBeadParser(items.Object, NullLogger<PetTrainerBeadParser>.Instance, new Mock<ILogLanguageLocalizer<LogLanguageKey>>().Object);
        }

        [TestMethod]
        public async Task APetTrainerBeadOnlyTakesTopStarPets()
        {
            _items.Add(new ItemDto { VNum = PetTrainerBead });

            await _parser.InsertPetTrainerBeadsAsync();

            Assert.IsTrue(_savedItems.Single().HoldsOnlyTopStarPets);
        }

        [TestMethod]
        public async Task ThePlainPetBeadIsLeftAlone()
        {
            _items.Add(new ItemDto { VNum = PetBead });

            await _parser.InsertPetTrainerBeadsAsync();

            Assert.AreEqual(0, _savedItems.Count);
            Assert.IsFalse(_items.Single().HoldsOnlyTopStarPets);
        }
    }
}
