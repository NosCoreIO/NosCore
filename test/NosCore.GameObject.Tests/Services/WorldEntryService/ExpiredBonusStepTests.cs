//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.WorldEntryService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.WorldEntryService
{
    [TestClass]
    public class ExpiredBonusStepTests
    {
        private TestWorld World;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            World.Inject<IExpiredBonusService>(World.Create<ExpiredBonusService>());
        }

        [TestMethod]
        public async Task ABonusThatRanOutWhileAwayIsGoneOnComingBack()
        {
            Holds(StaticBonusType.FamilyExperienceBooster, daysLeft: -3);
            Holds(StaticBonusType.BackPack, daysLeft: 3);

            await World.Create<ExpiredBonusStep>().SendAsync(Session);

            Assert.AreEqual(StaticBonusType.BackPack, Session.Character.StaticBonusList.Single().StaticBonusType);
            Assert.AreEqual(Game18NConstString.MagicItemExpired, Session.LastPackets.OfType<MsgiPacket>().Single().Message);
            Assert.AreEqual(1, Session.LastPackets.OfType<ExtsPacket>().Count());
        }

        [TestMethod]
        public async Task APetBasketThatRanOutLosesItsButton()
        {
            Holds(StaticBonusType.PetBasket, daysLeft: -1);

            await World.Create<ExpiredBonusStep>().SendAsync(Session);

            PacketAssert.AreEqual(new IbPacket { Storage = CarriedStorageType.PetBasket, IsAvailable = false },
                Session.LastPackets.OfType<IbPacket>().Single());
        }

        [TestMethod]
        [DataRow(StaticBonusType.MedalOfErenia, Game18NConstString.MedalEreniaExpired)]
        [DataRow(StaticBonusType.AdventurersMedal, Game18NConstString.AdventurerMedalExpired)]
        public async Task AMedalThatRanOutIsNamed(StaticBonusType medal, Game18NConstString line)
        {
            Holds(medal, daysLeft: -1);

            await World.Create<ExpiredBonusStep>().SendAsync(Session);

            Assert.AreEqual(line, Session.LastPackets.OfType<MsgiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task BonusesWithTimeLeftSayNothing()
        {
            Holds(StaticBonusType.BackPack, daysLeft: 3);

            await World.Create<ExpiredBonusStep>().SendAsync(Session);

            Assert.AreEqual(1, Session.Character.StaticBonusList.Count);
            Assert.AreEqual(0, Session.LastPackets.Count);
        }

        private void Holds(StaticBonusType type, int daysLeft) =>
            Session.Character.StaticBonusList.Add(new StaticBonusDto
            {
                CharacterId = Session.Character.CharacterId,
                StaticBonusType = type,
                DateEnd = World.Clock.GetCurrentInstant() + Duration.FromDays(daysLeft)
            });
    }
}
