//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.CharacterService;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.CharacterService
{
    [TestClass]
    public class ClassChangeServiceTests
    {
        private const int SwordsmanMaxHp = 4321;

        private TestWorld World;
        private ClientSession _session;
        private Mock<IGameEventDispatcher> _gameEvents;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(1);
            World.Freeze<Mock<IVitalityService>>()
                .Setup(s => s.Refresh(It.IsAny<PlayerComponentBundle>()))
                .Callback<PlayerComponentBundle>(p => p.MaxHp = p.Class == CharacterClassType.Swordsman ? SwordsmanMaxHp : 100)
                .Returns(true);
            _gameEvents = World.Freeze<Mock<IGameEventDispatcher>>();
        }

        [TestMethod]
        public async Task TheNewClassHealthIsUsedAtOnce()
        {
            await new Spec("A class change fills the health bar of the new class, not the adventurer's")
                .Given(TheCharacterIsAnAdventurerWith_MaxHp, 100)
                .WhenAsync(ChangingClassTo_, CharacterClassType.Swordsman)
                .Then(TheMaxHpShouldBe_, SwordsmanMaxHp)
                .And(TheHpShouldBe_, SwordsmanMaxHp)
                .And(TheStatPacketShouldShow_, SwordsmanMaxHp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheNewClassWalkingSpeedIsApplied()
        {
            await new Spec("A class change refreshes the walking speed, which differs between classes")
                .Given(TheCharacterIsAnAdventurerWith_MaxHp, 100)
                .WhenAsync(ChangingClassTo_, CharacterClassType.Swordsman)
                .Then(TheMovementConditionShouldBeRefreshed)
                .ExecuteAsync();
        }

        private void TheCharacterIsAnAdventurerWith_MaxHp(int maxHp)
        {
            _session.Character.Class = CharacterClassType.Adventurer;
            _session.Character.MaxHp = maxHp;
            _session.Character.Hp = maxHp;
        }

        private Task ChangingClassTo_(CharacterClassType classType) =>
            World.Create<ClassChangeService>().ChangeClassAsync(_session, classType);

        private void TheMaxHpShouldBe_(int maxHp) => Assert.AreEqual(maxHp, _session.Character.MaxHp);

        private void TheHpShouldBe_(int hp) => Assert.AreEqual(hp, _session.Character.Hp);

        private void TheStatPacketShouldShow_(int maxHp) =>
            Assert.AreEqual(maxHp, _session.LastPackets.OfType<StatPacket>().Last().HpMaximum);

        private void TheMovementConditionShouldBeRefreshed()
        {
            var characterId = _session.Character.CharacterId;
            _gameEvents.Verify(e => e.RaiseAsync(It.Is<MovementConditionChangedEvent>(
                evt => evt.Target.VisualId == characterId)), Times.Once);
        }
    }
}
