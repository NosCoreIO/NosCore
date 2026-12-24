//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Map;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Map
{
    [TestClass]
    public class StoredDamageLossHandlerTests
    {
        private TestWorld World;
        private Mock<IBuffService> _buffs;
        private StoredDamageLossHandler _handler;
        private ClientSession _session;
        private MapInstance _otherMap;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _buffs = World.Freeze<Mock<IBuffService>>();
            _handler = World.Create<StoredDamageLossHandler>();
            _session = await World.CreateSessionAsync();
            _otherMap = World.MapInstanceGeneratorService.CreateMapInstance(World.GetBaseMap(0).Map, Guid.NewGuid(), false,
                MapInstanceType.BaseMapInstance);
        }

        [TestMethod]
        public async Task ANewMapEndsTheStoredDamage()
        {
            await new Spec("A player who moves to another map loses the card holding their stored damage")
                .WhenAsync(ThePlayerArrivesFromAnotherMap_, true)
                .Then(TheCardShouldBeRemoved_, true)
                .And(TheStoredDamageShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSameMapKeepsTheStoredDamage()
        {
            await new Spec("A player placed again on the map they were on keeps their stored damage")
                .WhenAsync(ThePlayerArrivesFromAnotherMap_, false)
                .Then(TheCardShouldBeRemoved_, false)
                .And(TheStoredDamageShouldBe_, 500)
                .ExecuteAsync();
        }

        private Task ThePlayerArrivesFromAnotherMap_(bool another)
        {
            var character = _session.Character;
            character.StoredDamage = 500;
            return _handler.Handle(new MapInstanceEnteredEvent(_session, World.GetBaseMap(0), another ? _otherMap : World.GetBaseMap(0)));
        }

        private void TheStoredDamageShouldBe_(int damage) => Assert.AreEqual(damage, _session.Character.StoredDamage);

        private void TheCardShouldBeRemoved_(bool removed)
        {
            foreach (var effect in new[] { BCardEffect.BearSpiritNextSkillDamageFromStored, BCardEffect.BearSpiritNextSkillDamageFromStoredNegated })
            {
                _buffs.Verify(b => b.RemoveEffectAsync(It.IsAny<IAliveEntity>(), effect), removed ? Times.Once() : Times.Never());
            }
        }
    }
}
