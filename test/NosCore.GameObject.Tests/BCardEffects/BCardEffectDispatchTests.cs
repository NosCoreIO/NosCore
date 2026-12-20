//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.BCardEffects;

namespace NosCore.GameObject.Tests.BCardEffects
{
    [TestClass]
    public class BCardEffectDispatchTests
    {
        private static BCardDto Card(BCardEffect effect, int first) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = first };

        private static (bool Claimed, CardStatTotals Totals) Apply(BCardDto card)
        {
            var totals = new CardStatTotals();
            return (BCardEffectDispatch.ApplyStat(new BCardStatContext(totals, card, null, 1, [])), totals);
        }

        [TestMethod]
        public void ClaimedLineAddsToItsTotal()
        {
            var (claimed, totals) = Apply(Card(BCardEffect.AttackPowerAllAttacksIncreased, 30));

            Assert.IsTrue(claimed);
            Assert.AreEqual(30, totals.AttackAll);
        }

        [TestMethod]
        public void ReducingLineSubtractsFromTheSameTotal()
        {
            var (_, totals) = Apply(Card(BCardEffect.AttackPowerAllAttacksDecreased, 30));

            Assert.AreEqual(-30, totals.AttackAll);
        }

        [TestMethod]
        public void UnclaimedLineAddsNothing()
        {
            var (claimed, totals) = Apply(Card(BCardEffect.LightAndShadowRemoveBadEffects, 30));

            Assert.IsFalse(claimed);
            Assert.AreEqual(0, totals.AttackAll);
        }
    }
}
