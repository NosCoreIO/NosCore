//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core.Dao;
using SpecLight;
using System;
using System.Threading.Tasks;

namespace NosCore.Core.Tests.Dao
{
    [TestClass]
    public class DaoWriteExtensionsTests
    {
        private string? Row;
        private Exception? Thrown;

        [TestMethod]
        public async Task ASavedRowIsHandedBack()
        {
            await new Spec("A saved row is handed back")
                .WhenAsync(WaitingOnAWriteThatReturns_, (string?)"row")
                .Then(TheRowShouldBe_, (string?)"row")
                .And(NothingShouldBeThrown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWriteWithoutARowThrows()
        {
            await new Spec("A write without a row throws")
                .WhenAsync(WaitingOnAWriteThatReturns_, (string?)null)
                .Then(AWriteFailureShouldBeThrown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASucceededWriteDoesNotThrow()
        {
            await new Spec("A succeeded write does not throw")
                .WhenAsync(WaitingOnAWriteThatSucceeds_, true)
                .Then(NothingShouldBeThrown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedWriteThrows()
        {
            await new Spec("A failed write throws")
                .WhenAsync(WaitingOnAWriteThatSucceeds_, false)
                .Then(AWriteFailureShouldBeThrown)
                .ExecuteAsync();
        }

        private async Task WaitingOnAWriteThatReturns_(string? row)
        {
            try
            {
                Row = await Task.FromResult(row).OrThrowAsync();
            }
            catch (DaoWriteFailedException ex)
            {
                Thrown = ex;
            }
        }

        private async Task WaitingOnAWriteThatSucceeds_(bool succeeded)
        {
            try
            {
                await Task.FromResult(succeeded).OrThrowAsync();
            }
            catch (DaoWriteFailedException ex)
            {
                Thrown = ex;
            }
        }

        private void TheRowShouldBe_(string? expected) => Assert.AreEqual(expected, Row);

        private void NothingShouldBeThrown() => Assert.IsNull(Thrown);

        private void AWriteFailureShouldBeThrown() => Assert.IsInstanceOfType<DaoWriteFailedException>(Thrown);
    }
}
