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
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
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
                    new() { ItemVNum = 1000, Time = 3 },
                    new() { ItemVNum = 2000, Time = -1 }
                }
            }, Session.LastPackets.OfType<UmiPacket>().Single());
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
    
        [TestMethod]
        public async Task EachItemBuffTellsItsMinutesLeftAsync()
        {
            var card = new CardDto { CardId = 4000 };
            var buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(buffs);
            await buffs.ApplyStaticAsync(Session.Character, card, Array.Empty<BCardDto>(),
                Duration.FromMinutes(50), 3000);

            await World.Create<RemindTimedItemsHandler>().Handle(new RemindTimedItemsMessage());

            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = Session.Character.CharacterId,
                Type = SayColorType.Red,
                Message = Game18NConstString.RemainingTimeMinutes,
                ArgumentType = 2,
                Game18NArguments = { "3000", 50 }
            }, Session.LastPackets.OfType<SayiPacket>().Single());
            Assert.IsFalse(Session.LastPackets.OfType<UmiPacket>().Any());
        }
    }
}
