//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NodaTime.Testing;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Messaging.ScheduledJobs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.ScheduledJobs
{
    [TestClass]
    public class RemindTimedItemsHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private FakeClock Clock;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Clock = new FakeClock(Instant.FromUtc(2026, 1, 1, 0, 0));
            World.Inject<IClock>(Clock);
            World.Freeze<Mock<ISessionRegistry>>()
                .Setup(s => s.GetSessions(It.IsAny<Func<ClientSession, bool>?>()))
                .Returns(() => new[] { Session });
        }

        [TestMethod]
        public async Task EachBonusItemIsListedWithItsHoursLeftAsync()
        {
            Session.Character.StaticBonusList.Add(new StaticBonusDto
            {
                CharacterId = Session.Character.CharacterId,
                ItemVNum = 1000,
                DateEnd = Clock.GetCurrentInstant().Plus(Duration.FromMinutes(150)),
                StaticBonusType = StaticBonusType.AdventurersMedal
            });
            Session.Character.StaticBonusList.Add(new StaticBonusDto
            {
                CharacterId = Session.Character.CharacterId,
                ItemVNum = 2000,
                StaticBonusType = StaticBonusType.BackPack
            });

            await World.Create<RemindTimedItemsHandler>().Handle(new RemindTimedItemsMessage());

            PacketAssert.AreEqual(new UmiPacket
            {
                Items = new List<UmiSubPacket?>
                {
                    new() { ItemVNum = 1000, Time = 2 },
                    new() { ItemVNum = 2000, Time = -1 }
                }
            }, Session.LastPackets.OfType<UmiPacket>().Single());
        }

        [TestMethod]
        public async Task EachRunningItemBuffGetsALineWithItsMinutesLeftAsync()
        {
            var buffs = World.Create<BuffService>();
            await buffs.ApplyStaticAsync(Session.Character, new CardDto { CardId = 131 }, [], Duration.FromMinutes(50), 1286);
            await buffs.ApplyStaticAsync(Session.Character, new CardDto { CardId = 121 }, [], Duration.FromMinutes(20));
            Session.LastPackets.Clear();

            await World.Create<RemindTimedItemsHandler>().Handle(new RemindTimedItemsMessage());

            PacketAssert.AreEqual(Session.Character.GenerateSayi(SayColorType.Red, Game18NConstString.RemainingTimeMinutes, 2, "1286", 50),
                Session.LastPackets.OfType<SayiPacket>().Single());
            Assert.IsFalse(Session.LastPackets.OfType<UmiPacket>().Any(), "no bonus item, no umi");
        }

        [TestMethod]
        [DataRow(121, 0)]
        [DataRow(120, 2)]
        [DataRow(119, 0)]
        [DataRow(60, 1)]
        [DataRow(59, 0)]
        public async Task ABonusItemWarnsTwoHoursAndOneHourBeforeItRunsOutAsync(int minutesLeft, int hoursTold)
        {
            Session.Character.StaticBonusList.Add(new StaticBonusDto
            {
                CharacterId = Session.Character.CharacterId,
                ItemVNum = 5061,
                DateEnd = Clock.GetCurrentInstant().Plus(Duration.FromMinutes(minutesLeft)),
                StaticBonusType = StaticBonusType.BazaarMedalGold
            });

            await World.Create<RemoveTimeoutStaticBonusesHandler>().Handle(new RemoveTimeoutStaticBonusesMessage());

            if (hoursTold == 0)
            {
                Assert.IsFalse(Session.LastPackets.OfType<SayiPacket>().Any());
                return;
            }

            PacketAssert.AreEqual(Session.Character.GenerateSayi(SayColorType.Red, Game18NConstString.RemainingTimeHours, 2, "5061", hoursTold),
                Session.LastPackets.OfType<SayiPacket>().Single());
        }

        [TestMethod]
        public async Task NoBonusItemSendsNothingAsync()
        {
            Session.Character.StaticBonusList.Add(new StaticBonusDto
            {
                CharacterId = Session.Character.CharacterId,
                ItemVNum = 1000,
                DateEnd = Clock.GetCurrentInstant().Minus(Duration.FromMinutes(1)),
                StaticBonusType = StaticBonusType.AdventurersMedal
            });

            await World.Create<RemindTimedItemsHandler>().Handle(new RemindTimedItemsMessage());

            Assert.IsFalse(Session.LastPackets.OfType<UmiPacket>().Any());
        }
    }
}
