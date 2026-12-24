//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.BattleService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // A monster's own effects count wherever a player's gear would.
    [TestClass]
    public class MonsterOwnEffectTests
    {
        private TestWorld World;
        private MonsterComponentBundle Monster;
        private Mock<INpcCombatCatalog> Catalog;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Monster = World.SpawnMonster();
            Catalog = World.Freeze<Mock<INpcCombatCatalog>>();
        }

        private void Carries(BCardEffect effect, int first, int second, byte slot = 0,
            BCardRecipient recipient = BCardRecipient.None, bool levelScaled = false) =>
            Catalog.Setup(c => c.GetNpcBCards(Monster.NpcMonster.NpcMonsterVNum)).Returns(
                [new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second, Slot = slot, Recipient = recipient, IsLevelScaled = levelScaled }]);

        [TestMethod]
        [DataRow((byte)4, (byte)0, -90)]
        [DataRow((byte)5, (byte)0, 0)]
        [DataRow((byte)4, (byte)2, 0)]
        public void ItsResistanceTurnsAwayBadCardsUpToItsLevel(byte cardLevel, byte slot, int modifier)
        {
            Carries(BCardEffect.DebuffResistanceNeverBadEffectChance, 4, 90, slot);

            Assert.AreEqual(modifier, World.Create<DebuffResistanceService>().ChanceModifier(Monster,
                new CardDto { CardId = 7, Level = cardLevel, BuffType = BuffType.Bad }, []));
        }

        [TestMethod]
        public async Task ItRegainsItsShareOfTheDamageItDeals()
        {
            Monster.Hp = 1;
            Carries(BCardEffect.ReflectionHpIncreased, 200, 0);

            await World.Create<DamageLeechService>().ApplyAsync(Monster, 10);

            Assert.IsTrue(Monster.Hp > 1);
        }

        [TestMethod]
        [DataRow(BCardRecipient.Enemy, 100, 30)]
        [DataRow(BCardRecipient.Enemy, 50, 0)]
        [DataRow(BCardRecipient.None, 100, 100)]
        public async Task ItsHitTakesMpFromWhoeverItIsAimedAt(BCardRecipient recipient, int mp, int left)
        {
            var target = (await World.CreateSessionAsync()).Character;
            target.Mp = mp;
            Carries(BCardEffect.HealingBurningAndCastingDecreaseMp, 70, 0, recipient: recipient);

            await World.Create<DamageLeechService>().DrainAsync(Monster, target, []);

            Assert.AreEqual(left, target.Mp);
        }

        [TestMethod]
        public async Task ItsHitTakesMoreMpTheHigherItsLevel()
        {
            var target = (await World.CreateSessionAsync()).Character;
            target.Mp = 1000;
            Monster.Level = 47;
            Carries(BCardEffect.HealingBurningAndCastingDecreaseMp, 2, 0, recipient: BCardRecipient.Enemy, levelScaled: true);

            await World.Create<DamageLeechService>().DrainAsync(Monster, target, []);

            Assert.AreEqual(1000 - 2 * 47, target.Mp);
        }
    }
}
