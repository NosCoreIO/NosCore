//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using SpecLight;
using System;
using System.IO;
using System.Threading.Tasks;

namespace NosCore.Core.Tests
{
    [TestClass]
    public class ProcessBoundaryTests
    {
        private readonly StringWriter _stderr = new();
        private int _exitCode;

        [TestMethod]
        public async Task AProcessThatFailsExitsWithAFailureCodeAndTheFullException()
        {
            await new Spec("A process that fails exits with code 1 and writes the whole exception to stderr")
                .WhenAsync(TheProcessFails)
                .Then(TheExitCodeShouldBe_, 1)
                .And(StderrShouldNameTheException)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnExplainedFailureWritesOnlyItsMessage()
        {
            await new Spec("A failure that already tells the operator what to do is written as its message alone")
                .WhenAsync(TheProcessFailsWithAnExplainedFailure)
                .Then(TheExitCodeShouldBe_, 1)
                .And(StderrShouldBeOnlyTheMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AProcessThatEndsNormallyKeepsASuccessCode()
        {
            await new Spec("A process that ends normally keeps exit code 0")
                .WhenAsync(TheProcessEndsNormally)
                .Then(TheExitCodeShouldBe_, 0)
                .ExecuteAsync();
        }

        private async Task TheProcessFails() =>
            _exitCode = await ProcessBoundary.RunAsync<TimeoutException>(() => throw new InvalidOperationException("the database is not reachable"), _stderr);

        private async Task TheProcessFailsWithAnExplainedFailure() =>
            _exitCode = await ProcessBoundary.RunAsync<TimeoutException>(() => throw new TimeoutException("Start the database, then the server."), _stderr);

        private void StderrShouldBeOnlyTheMessage() =>
            Assert.AreEqual("Start the database, then the server.", _stderr.ToString().Trim());

        private async Task TheProcessEndsNormally() => _exitCode = await ProcessBoundary.RunAsync<TimeoutException>(() => Task.CompletedTask, _stderr);

        private void TheExitCodeShouldBe_(int code) => Assert.AreEqual(code, _exitCode);

        private void StderrShouldNameTheException()
        {
            var written = _stderr.ToString();
            StringAssert.Contains(written, nameof(InvalidOperationException));
            StringAssert.Contains(written, "the database is not reachable");
            StringAssert.Contains(written, nameof(TheProcessFails));
        }
    }
}
