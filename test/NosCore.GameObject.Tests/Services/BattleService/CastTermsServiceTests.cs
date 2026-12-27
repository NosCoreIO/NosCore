//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class CastTermsServiceTests
    {
        private TestWorld World;

        [TestInitialize]
        public async Task SetupAsync() => World = await TestWorld.CreateAsync();

        private async Task<int> CastOf(int castTime, AttackKind kind, params (BCardEffect Effect, int First)[] lines)
        {
            IAliveEntity caster = (await World.CreateSessionAsync()).Character;
            var bCards = System.Array.ConvertAll(lines, line =>
                new BCardDto { Type = line.Effect.Type(), SubType = line.Effect.SubType(), FirstData = line.First });
            var buffs = new Mock<IBuffService>();
            buffs.Setup(b => b.GetActiveBuffs(caster))
                .Returns([new BuffInstance(572, BuffType.Bad, null, Instant.MinValue, Instant.MaxValue, bCards)]);
            return new CastTermsService(Mock.Of<IHeldEffectService>(), buffs.Object, Mock.Of<INpcCombatCatalog>()).CastTimeMs(caster, castTime, kind);
        }

        [TestMethod]
        [DataRow(BCardEffect.JumpBackPushMeleeDurationIncreased, AttackKind.Melee, 1100)]
        [DataRow(BCardEffect.JumpBackPushMeleeDurationIncreased, AttackKind.Magical, 1000)]
        [DataRow(BCardEffect.JumpBackPushRangedDurationIncreased, AttackKind.Ranged, 1100)]
        [DataRow(BCardEffect.JumpBackPushRangedDurationIncreased, AttackKind.Melee, 1000)]
        [DataRow(BCardEffect.JumpBackPushMagicalDurationIncreased, AttackKind.Magical, 1100)]
        [DataRow(BCardEffect.JumpBackPushMagicalDurationIncreased, AttackKind.Ranged, 1000)]
        public async Task ACardSlowsItsOwnKindOfAttack(BCardEffect effect, AttackKind kind, int expected)
        {
            Assert.AreEqual(expected, await CastOf(11, kind, (effect, 10)));
        }

        [TestMethod]
        public async Task APercentageSlowsEveryKind()
        {
            Assert.AreEqual(1200, await CastOf(11, AttackKind.Magical, (BCardEffect.CastingEffectDurationIncreased, 20)));
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(1)]
        public async Task AnInstantSkillStaysInstant(int castTime)
        {
            Assert.AreEqual(0, await CastOf(castTime, AttackKind.Melee, (BCardEffect.JumpBackPushMeleeDurationIncreased, 100)));
        }
    }
}
