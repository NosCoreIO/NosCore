//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.StaticEntities;
using NosCore.Parser.Parsers;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Parser.Tests
{
    [TestClass]
    public class NumberedRowsTests
    {
        private readonly Mock<IDao<ShopTypeServiceDto, short>> _dao = new();
        private readonly List<short> _deleted = [];
        private readonly List<short> _saved = [];

        [TestInitialize]
        public void Setup()
        {
            _dao.Setup(d => d.TryDeleteAsync(It.IsAny<IEnumerable<short>>()))
                .Callback<IEnumerable<short>>(ids => _deleted.AddRange(ids))
                .ReturnsAsync((IEnumerable<short> ids) => ids.Select(Row));
            _dao.Setup(d => d.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<ShopTypeServiceDto>>()))
                .Callback<IEnumerable<ShopTypeServiceDto>>(rows => _saved.AddRange(rows.Select(r => r.ShopTypeServiceId)))
                .ReturnsAsync(true);
        }

        private static ShopTypeServiceDto Row(short id) => new() { ShopTypeServiceId = id };

        [TestMethod]
        public async Task RowsPastTheNewSetAreDeleted()
        {
            _dao.Setup(d => d.LoadAllAsync()).ReturnsAsync([Row(1), Row(2), Row(3)]);

            await NumberedRows.ReplaceAsync(_dao.Object, [Row(1), Row(2)], r => r.ShopTypeServiceId);

            CollectionAssert.AreEqual(new short[] { 3 }, _deleted);
            CollectionAssert.AreEqual(new short[] { 1, 2 }, _saved);
        }

        [TestMethod]
        public async Task NothingIsDeletedWhenNoRowIsStale()
        {
            _dao.Setup(d => d.LoadAllAsync()).ReturnsAsync([Row(1)]);

            await NumberedRows.ReplaceAsync(_dao.Object, [Row(1), Row(2)], r => r.ShopTypeServiceId);

            _dao.Verify(d => d.TryDeleteAsync(It.IsAny<IEnumerable<short>>()), Times.Never);
            CollectionAssert.AreEqual(new short[] { 1, 2 }, _saved);
        }

        [TestMethod]
        public async Task AFailedDeleteStopsTheImport()
        {
            _dao.Setup(d => d.LoadAllAsync()).ReturnsAsync([Row(1), Row(2)]);
            _dao.Setup(d => d.TryDeleteAsync(It.IsAny<IEnumerable<short>>())).Returns(Task.FromResult<IEnumerable<ShopTypeServiceDto>?>(null));

            await Assert.ThrowsExactlyAsync<DaoWriteFailedException>(
                () => NumberedRows.ReplaceAsync(_dao.Object, [Row(1)], r => r.ShopTypeServiceId));

            Assert.AreEqual(0, _saved.Count);
        }
    }
}
