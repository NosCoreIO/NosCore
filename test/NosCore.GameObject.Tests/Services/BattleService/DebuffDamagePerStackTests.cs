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
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // BCard type 61 subtypes 21 and 22: damage over time grows or shrinks with each debuff the bearer has.
    [TestClass]
    public class DebuffDamagePerStackTests
    {
        private TestWorld World;
        private ClientSession Session;
        private BuffService Buffs;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.Freeze<Mock<IEquipmentStatsService>>()
                .Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            Session = await World.CreateSessionAsync();
            Session.Character.Level = 50;
            Session.Character.MaxHp = 1000;
            Session.Character.Hp = 1000;
            Buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(Buffs);
        }

        private static BCardDto Line(BCardEffect effect, int first, int second = 0, int interval = 0) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second, ThirdData = interval };

        private static BCardDto SideEffect(BCardEffect effect, int first)
        {
            var line = Line(effect, first);
            line.IsSideEffect = true;
            return line;
        }

        private Task CurseAsync(short cardId, params BCardDto[] lines) =>
            Buffs.ApplyAsync(Session.Character, new CardDto { CardId = cardId, Duration = 600, BuffType = BuffType.Bad }, lines, null);

        private async Task<int> HpLostOverOneIntervalAsync()
        {
            World.Clock.Advance(Duration.FromSeconds(2));
            await Buffs.TickAsync(Session.Character);
            return 1000 - Session.Character.Hp;
        }

        [TestMethod]
        public async Task EachDebuffRaisesTheDamageOverTime()
        {
            await CurseAsync(1, Line(BCardEffect.HpmpHpReduced, 100, interval: 1),
                Line(BCardEffect.DebuffDamagePerStackIncreased, 15, 100));
            await CurseAsync(2);

            Assert.AreEqual(130, await HpLostOverOneIntervalAsync());
        }

        [TestMethod]
        public async Task TheRaiseStopsAtItsCap()
        {
            await CurseAsync(1, Line(BCardEffect.HpmpHpReduced, 100, interval: 1),
                Line(BCardEffect.DebuffDamagePerStackIncreased, 15, 20));
            await CurseAsync(2);

            Assert.AreEqual(120, await HpLostOverOneIntervalAsync());
        }

        [TestMethod]
        public async Task ADelayedSideEffectThatFiresOnceIsNotScaled()
        {
            var delayed = new CardDto { CardId = 1, Duration = 600, Delay = 20, BuffType = BuffType.Bad };
            await Buffs.ApplyAsync(Session.Character, delayed,
                [Line(BCardEffect.DebuffDamagePerStackIncreased, 50, 100), SideEffect(BCardEffect.HpmpHpReduced, 100)], null);

            Assert.AreEqual(100, await HpLostOverOneIntervalAsync());
        }

        [TestMethod]
        public async Task ADelayedShareOfTheHpLeftIsNotScaled()
        {
            var delayed = new CardDto { CardId = 1, Duration = 600, Delay = 20, BuffType = BuffType.Bad };
            await Buffs.ApplyAsync(Session.Character, delayed,
                [Line(BCardEffect.DebuffDamagePerStackIncreased, 50, 100), SideEffect(BCardEffect.HpmpDecreaseRemainingHp, 10)], null);

            Assert.AreEqual(100, await HpLostOverOneIntervalAsync());
        }

        [TestMethod]
        public async Task ADelayedAndAPeriodicShareOfTheHpLeftStillCompound()
        {
            var delayed = new CardDto { CardId = 1, Duration = 600, Delay = 20, BuffType = BuffType.Bad };
            await Buffs.ApplyAsync(Session.Character, delayed,
                [Line(BCardEffect.HpmpDecreaseRemainingHp, 10, interval: 1), SideEffect(BCardEffect.HpmpDecreaseRemainingHp, 10)], null);

            Assert.AreEqual(190, await HpLostOverOneIntervalAsync());
        }

        [TestMethod]
        public async Task TheReducingLineLowersTheDamageOverTime()
        {
            await CurseAsync(1, Line(BCardEffect.HpmpHpReduced, 100, interval: 1),
                Line(BCardEffect.DebuffDamagePerStackReduced, 25, 100));

            Assert.AreEqual(75, await HpLostOverOneIntervalAsync());
        }
    }
}
