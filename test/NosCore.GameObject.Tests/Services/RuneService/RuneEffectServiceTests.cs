//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.RuneCarvingService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.RuneService;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.RuneService
{
    [TestClass]
    public class RuneEffectServiceTests
    {
        private const short WolfCard = 1912;

        private static readonly RuneEffectService Service = new(new RuneCarvingService(), new CardCatalog(
            [new CardDto { CardId = WolfCard, NameI18NKey = "", RunePower = RuneType.WeaponWolfPower, RunePowerLevel = 3 }], [], []));

        private RuneBench _bench;

        [TestInitialize]
        public async Task SetupAsync() => _bench = await RuneBench.CreateAsync();

        [TestMethod]
        public void EveryRuneHasAnEffectAtEveryLevel()
        {
            _bench.WithGear(runes: [.. Enum.GetValues<RuneType>().Select(type => new CarvedRune(type, 6, false))]);

            Assert.IsTrue(Service.GetEffects(_bench.Gear).All(e => Enum.IsDefined(e.Effect()) && e.FirstData > 0));
        }

        [TestMethod]
        public void ARunePowerGivesAChanceOfItsLevelsCard()
        {
            _bench.WithGear(runes: new CarvedRune(RuneType.WeaponWolfPower, 3, true));

            var effect = Service.GetEffects(_bench.Gear).Single();

            Assert.AreEqual((BCardEffect.WolfPowerChance, 3, (int)WolfCard), (effect.Effect(), effect.FirstData, effect.SecondData));
            PacketAssert.AreEqual(new EInfoRuneSubPacket { Type = 105, SubType = 2, FirstData = 3, SecondData = WolfCard, Level = 3, IsNewest = true },
                Service.DescribeNewest(_bench.Gear).NotNull());
        }

        [TestMethod]
        public void AResistanceIsShownWithTheClientsNegativeValue()
        {
            _bench.WithGear(runes: new CarvedRune(RuneType.ArmorDebuffResistance, 2, false));

            Assert.AreEqual(4, Service.GetEffects(_bench.Gear).Single().FirstData);
            PacketAssert.AreEqual(new EInfoRuneSubPacket { Type = 45, SubType = 0, FirstData = -4, SecondData = 2, Level = 2 },
                Service.Describe(_bench.Gear).Single());
        }

        [TestMethod]
        public void DamagedGearLosesItsRunesEffectsButStillShowsThem()
        {
            _bench.WithGear(runes: new CarvedRune(RuneType.WeaponAttackIncreased, 1, true));
            _bench.Gear.IsRuneDamaged = true;

            Assert.AreEqual((0, 1), (Service.GetEffects(_bench.Gear).Count, Service.Describe(_bench.Gear).Count));
        }
    }
}
