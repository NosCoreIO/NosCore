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
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.BattleService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class PvpCardTests
    {
        private const short MonsterCardId = 76;
        private const short PlayerCardId = 4439;

        private TestWorld World;
        private PlayerComponentBundle _target;
        private BuffService _buffs;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _target = (await World.CreateSessionAsync()).Character;
            var catalog = World.Freeze<Mock<ICardCatalog>>();
            catalog.Setup(c => c.GetCard(MonsterCardId)).Returns(new CardDto { CardId = MonsterCardId, Duration = 30, BuffType = BuffType.Bad });
            catalog.Setup(c => c.GetCard(PlayerCardId)).Returns(new CardDto { CardId = PlayerCardId, Duration = 30, BuffType = BuffType.Bad });
            catalog.Setup(c => c.GetCardBCards(It.IsAny<short>())).Returns(Array.Empty<BCardDto>());
            World.Freeze<Mock<IRandomProvider>>().Setup(r => r.Next(0, 100)).Returns(99);
            _buffs = World.Create<BuffService>();
        }

        [TestMethod]
        public async Task ASpecialistSkillGivesAPlayerItsPvpCard()
        {
            await new Spec("Type 49 subtype 3 always gives a player the card named for players, not the monsters' one")
                .WhenAsync(ASkillCarryingBothCardsLandsOnThePlayer)
                .Then(ThePlayerShouldHave_, PlayerCardId, true)
                .And(ThePlayerShouldHave_, MonsterCardId, false)
                .ExecuteAsync();
        }

        private Task ASkillCarryingBothCardsLandsOnThePlayer() => _buffs.InflictCardsAsync(_target, null,
        [
            new BCardDto
            {
                Type = BCardEffect.SpCardUpgradeMonsterAndPlayerEffect.Type(),
                SubType = BCardEffect.SpCardUpgradeMonsterAndPlayerEffect.SubType(),
                FirstData = MonsterCardId,
                SecondData = PlayerCardId,
            },
        ]);

        private void ThePlayerShouldHave_(short cardId, bool expected) => Assert.AreEqual(expected, _buffs.HasBuff(_target, cardId));
    }
}
