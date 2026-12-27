//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.MinilandService;
using SpecLight;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.MinilandService
{
    [TestClass]
    public class MinilandRegistryTests
    {
        private IMinilandRegistry Registry;

        [TestInitialize]
        public void Setup()
        {
            Registry = new MinilandRegistry();
        }

        [TestMethod]
        public async Task RegisterShouldAddMiniland()
        {
            await new Spec("Register should add miniland")
                .Given(MinilandIsCreated)
                .When(RegisteringMiniland)
                .Then(MinilandShouldBeRetrievable)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GetByCharacterIdShouldReturnNullForUnknownCharacter()
        {
            await new Spec("Get by character ID should return null for unknown character")
                .When(GettingUnknownMiniland)
                .Then(ResultShouldBeNull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GetByMapInstanceIdShouldReturnMiniland()
        {
            await new Spec("Get by map instance ID should return miniland")
                .Given(MinilandIsRegistered)
                .When(GettingByMapInstanceId)
                .Then(MinilandShouldBeFound)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GetByMapInstanceIdShouldReturnNullForUnknownId()
        {
            await new Spec("Get by map instance ID should return null for unknown ID")
                .When(GettingByUnknownMapInstanceId)
                .Then(ResultShouldBeNull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UnregisterShouldRemoveMiniland()
        {
            await new Spec("Unregister should remove miniland")
                .Given(MinilandIsRegistered)
                .When(UnregisteringMiniland)
                .Then(UnregisterShouldSucceed)
                .And(MinilandShouldNotExist)
                .ExecuteAsync();
        }

        private Miniland TestMiniland;
        private Miniland? ResultMiniland;
        private Miniland? UnregisteredMiniland;
        private bool UnregisterResult;
        private readonly Guid TestMapInstanceId = Guid.NewGuid();
        private const long TestCharacterId = 1;

        private void MinilandIsCreated()
        {
            TestMiniland = new Miniland
            {
                MapInstanceId = TestMapInstanceId,
                OwnerId = TestCharacterId
            };
        }

        private void MinilandIsRegistered()
        {
            MinilandIsCreated();
            Registry.Register(TestCharacterId, TestMiniland);
        }

        private void RegisteringMiniland()
        {
            Registry.Register(TestCharacterId, TestMiniland);
        }

        private void GettingUnknownMiniland()
        {
            ResultMiniland = Registry.GetByCharacterId(9999);
        }

        private void GettingByMapInstanceId()
        {
            ResultMiniland = Registry.GetByMapInstanceId(TestMapInstanceId);
        }

        private void GettingByUnknownMapInstanceId()
        {
            ResultMiniland = Registry.GetByMapInstanceId(Guid.NewGuid());
        }

        private void UnregisteringMiniland()
        {
            UnregisterResult = Registry.Unregister(TestCharacterId, out UnregisteredMiniland);
        }

        private void MinilandShouldBeRetrievable()
        {
            var result = Registry.GetByCharacterId(TestCharacterId);
            Assert.IsNotNull(result);
            Assert.AreEqual(TestMapInstanceId, result.MapInstanceId);
        }

        private void ResultShouldBeNull()
        {
            Assert.IsNull(ResultMiniland);
        }

        private void MinilandShouldBeFound()
        {
            Assert.IsNotNull(ResultMiniland);
            Assert.AreEqual(TestCharacterId, ResultMiniland.OwnerId);
        }

        private void UnregisterShouldSucceed()
        {
            Assert.IsTrue(UnregisterResult);
            Assert.IsNotNull(UnregisteredMiniland);
        }

        private void MinilandShouldNotExist()
        {
            var result = Registry.GetByCharacterId(TestCharacterId);
            Assert.IsNull(result);
        }
    }
}
