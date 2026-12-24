//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using NosCore.Data.StaticEntities;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.ServerPackets.Player;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.HpService;
using NosCore.Algorithm.MpService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.SkillService;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Ticks;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService.StandingCards;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Ecs.Ticks
{
    [TestClass]
    public class PlayerUpkeepTickTests
    {
        private TestWorld World;
        private ClientSession Alice;
        private ClientSession Bob;
        private Mock<IStandingCardService> Cards;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Alice = await World.CreateSessionAsync();
            Bob = await World.CreateSessionAsync();
            Cards = World.Freeze<Mock<IStandingCardService>>();
        }

        private Task TickAsync() =>
            World.Create<PlayerUpkeepTick>().TickAsync(Alice.Character.MapInstance, World.Clock.GetCurrentInstant());

        private void WasRefreshed(ClientSession session, Times times) =>
            Cards.Verify(c => c.RefreshAsync(It.Is<PlayerComponentBundle>(p => Is(p, session))), times);

        private static bool Is(PlayerComponentBundle player, ClientSession session) => player.CharacterId == session.Character.CharacterId;

        [TestMethod]
        public async Task APlayerStillArrivingWaitsForTheNextTick()
        {
            Alice.Character.IsChangingMapInstance = true;

            await TickAsync();

            WasRefreshed(Alice, Times.Never());
            WasRefreshed(Bob, Times.Once());
        }

        [TestMethod]
        public async Task OneFailingPlayerDoesNotCostTheOthersTheirCards()
        {
            Cards.Setup(c => c.RefreshAsync(It.IsAny<PlayerComponentBundle>())).ThrowsAsync(new InvalidOperationException());

            await TickAsync();

            WasRefreshed(Alice, Times.Once());
            WasRefreshed(Bob, Times.Once());
        }

        [TestMethod]
        public async Task APlayerWhoLeftDuringTheTickIsNotRefreshed()
        {
            var map = Alice.Character.MapInstance;
            var (alice, bob) = (Alice.Character, Bob.Character);
            var refreshed = new List<long>();
            Cards.Setup(c => c.RefreshAsync(It.IsAny<PlayerComponentBundle>())).Callback((PlayerComponentBundle player) =>
            {
                refreshed.Add(player.CharacterId);
                map.EcsWorld.DestroyEntity((player.CharacterId == alice.CharacterId ? bob : alice).Entity);
            }).Returns(Task.CompletedTask);

            await TickAsync();

            Assert.HasCount(1, refreshed);
        }

        [TestMethod]
        public async Task ABuffLandedByAnotherPlayerRaisesTheMaximumHp()
        {
            var buffs = World.UseReal<IBuffService, BuffService>().UseReal<IEquipmentStatsService, EquipmentStatsService>()
                .UseReal<IPassiveSkillService, PassiveSkillService>().UseReal<IHpService, HpService>().UseReal<IMpService, MpService>()
                .UseReal<IVitalityService, VitalityService>().Create<IBuffService>();
            await TickAsync();
            var before = Alice.Character.MaxHp;
            Alice.LastPackets.Clear();
            var blessing = new CardDto { CardId = 166, Duration = 100 };
            var moreHp = new BCardDto
            {
                CardId = 166, Type = BCardEffect.MaxHpmpMaximumHpIncreased.Type(), SubType = BCardEffect.MaxHpmpMaximumHpIncreased.SubType(),
                FirstData = 500,
            };

            await buffs.ApplyAsync(Alice.Character, blessing, [moreHp], Bob.Character);
            await TickAsync();

            Assert.AreEqual(before + 500, Alice.Character.MaxHp);
            PacketAssert.AreEqual(Alice.Character.GenerateStat(), Alice.LastPackets.OfType<StatPacket>().Single());
        }
    }
}
