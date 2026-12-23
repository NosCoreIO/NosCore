//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class BuffServiceTests
    {
        private TestWorld World;
        private BuffService Service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Service = World.Create<BuffService>();
        }

        [TestMethod]
        public async Task AnAppliedCardIsActiveOnAMonster()
        {
            var target = World.SpawnMonster();

            await Service.ApplyAsync(target, new CardDto { CardId = 1, Duration = 10 }, Array.Empty<BCardDto>(), null);

            Assert.AreEqual(1, Service.GetActiveBuffs(target).Single().CardId);
        }

        [TestMethod]
        public async Task ACardWithAnEffectPlaysItOnTheTarget()
        {
            var target = World.SpawnMonster();

            await Service.ApplyAsync(target, new CardDto { CardId = 7, Duration = 50, EffectId = 6003 }, Array.Empty<BCardDto>(), null);

            PacketAssert.AreEqual(new EffectPacket { EffectType = VisualType.Monster, VisualEntityId = target.VisualId, Id = 6003 },
                target.MapInstance.LastPackets.OfType<EffectPacket>().Single());
        }

        [TestMethod]
        [DataRow(-1)]
        [DataRow(0)]
        public async Task ACardWithoutAnEffectPlaysNone(int effectId)
        {
            var target = World.SpawnMonster();

            await Service.ApplyAsync(target, new CardDto { CardId = 1, Duration = 10, EffectId = effectId }, Array.Empty<BCardDto>(), null);

            Assert.IsFalse(target.MapInstance.LastPackets.OfType<EffectPacket>().Any());
        }

        [TestMethod]
        public void BuffExpirationOrderMatchesStartAndDuration()
        {
            var start = World.Clock.GetCurrentInstant();
            var a = new BuffInstance(1, BuffType.Good, null, start, start.Plus(Duration.FromSeconds(1)), Array.Empty<BCardDto>());
            var b = new BuffInstance(2, BuffType.Good, null, start, start.Plus(Duration.FromSeconds(5)), Array.Empty<BCardDto>());

            Assert.IsTrue(a.ExpiresAt < b.ExpiresAt);
        }
    }
}
