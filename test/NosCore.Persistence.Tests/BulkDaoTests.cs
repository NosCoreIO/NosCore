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
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.I18N;
using NosCore.Database;
using NosCore.Database.Entities;
using NosCore.Database.Mapping;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.Persistence.Tests
{
    [TestClass]
    public class BulkDaoTests
    {
        private PostgresDatabase _database;
        private TestWorld World;
        private BulkDao<I18NItem, I18NItemDto, int> Bulk;
        private List<I18NItemDto> _written = [];

        [TestInitialize]
        public async Task SetupAsync()
        {
            _database = await PostgresDatabase.CreateAsync();
            World = await TestWorld.CreateAsync(_database);
            var mapper = (IDaoMapper<I18NItem, I18NItemDto>)(object)EntityMapper.Instance;
            Bulk = new BulkDao<I18NItem, I18NItemDto, int>(
                new Dao<I18NItem, I18NItemDto, int>(NullLogger<Dao<I18NItem, I18NItemDto, int>>.Instance, World.DbContextBuilder, mapper),
                World.DbContextBuilder, mapper, NullLogger<BulkDao<I18NItem, I18NItemDto, int>>.Instance,
                new Mock<ILogLanguageLocalizer<LogLanguageKey>>().Object);
        }

        [TestCleanup]
        public async Task CleanupAsync()
        {
            if (_database is { } database)
            {
                await database.DisposeAsync();
            }
        }

        [TestMethod]
        public async Task NewRowsGetTheirGeneratedKeys()
        {
            await new Spec("Rows without a key are inserted and each gets the key the database generated for it")
                .WhenAsync(TwoTextsWithoutAKeyAreWritten)
                .Then(EachTextHasItsOwnKey)
                .And(TheStoredRowsMatchTheTexts)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARowWrittenAgainIsUpdated()
        {
            await new Spec("A row written again under its key is updated in place, and a key given twice keeps its last row")
                .GivenAsync(TwoTextsWithoutAKeyAreWritten)
                .WhenAsync(TheFirstTextIsWrittenTwiceWithNewWording)
                .Then(TheFirstTextHasItsLastWording)
                .And(NoRowWasAdded)
                .ExecuteAsync();
        }

        private async Task TwoTextsWithoutAKeyAreWritten()
        {
            _written =
            [
                new() { Key = "zts1e", RegionType = RegionType.EN, Text = "Wooden Stick" },
                new() { Key = "zts2e", RegionType = RegionType.FR, Text = "Bâton en bois" },
            ];
            Assert.IsTrue(await Bulk.TryInsertOrUpdateAsync(_written));
        }

        private async Task TheFirstTextIsWrittenTwiceWithNewWording()
        {
            var key = _written[0].I18NItemId;
            Assert.IsTrue(await Bulk.TryInsertOrUpdateAsync(
            [
                new() { I18NItemId = key, Key = "zts1e", RegionType = RegionType.EN, Text = "Short Stick" },
                new() { I18NItemId = key, Key = "zts1e", RegionType = RegionType.EN, Text = "Long Stick" },
            ]));
        }

        private void EachTextHasItsOwnKey()
        {
            Assert.IsTrue(_written.All(s => s.I18NItemId > 0));
            Assert.AreEqual(2, _written.Select(s => s.I18NItemId).Distinct().Count());
        }

        private void TheStoredRowsMatchTheTexts()
        {
            var stored = Stored();
            foreach (var text in _written)
            {
                Assert.AreEqual(text.Text, stored[text.I18NItemId].Text);
                Assert.AreEqual(text.RegionType, stored[text.I18NItemId].RegionType);
            }
        }

        private void TheFirstTextHasItsLastWording() => Assert.AreEqual("Long Stick", Stored()[_written[0].I18NItemId].Text);

        private void NoRowWasAdded() => Assert.AreEqual(2, Stored().Count);

        private Dictionary<int, I18NItemDto> Stored() => Bulk.LoadAll()
            .Where(s => s.Key is "zts1e" or "zts2e").ToDictionary(s => s.I18NItemId);
    }
}
