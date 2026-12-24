//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.LandOfLifeService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using EntryService = NosCore.GameObject.Services.MapEntryService.MapEntryService;

namespace NosCore.GameObject.Tests.Services.MapEntryService
{
    [TestClass]
    public class MapEntryServiceTests
    {
        private const short Area = TestWorld.ShopMapId;

        private TestWorld World;
        private ClientSession _session;
        private GameObject.Map.Map _area;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(TestWorld.TestMapId);
            _area = World.GetBaseMap(Area).Map;
        }

        [TestMethod]
        [DataRow((byte)0)]
        [DataRow((byte)99)]
        public async Task AMapWithoutLevelsLetsEveryoneIn(byte championLevel)
        {
            _session.Character.HeroLevel = championLevel;

            Assert.IsTrue(await EnterAsync());
        }

        [TestMethod]
        [DataRow((byte)29, false)]
        [DataRow((byte)30, true)]
        [DataRow((byte)64, true)]
        [DataRow((byte)65, false)]
        public async Task OnlyTheChampionLevelsOfTheAreaGetIn(byte championLevel, bool allowed)
        {
            (_area.MinimumHeroLevel, _area.MaximumHeroLevel) = (30, 64);
            _session.Character.HeroLevel = championLevel;

            Assert.AreEqual(allowed, await EnterAsync());
        }

        [TestMethod]
        public async Task ALowerChampionIsToldTheLevel()
        {
            _area.MinimumHeroLevel = 60;

            await EnterAsync();

            PacketAssert.AreEqual(I18NPackets.Msgi(MessageType.Default, Game18NConstString.YouMustBeChampionLevelOr, 4, 60),
                _session.LastPackets.OfType<MsgiPacket>().Single());
        }

        [TestMethod]
        public async Task AHigherChampionIsToldTheirLevelIsTooHigh()
        {
            _area.MaximumHeroLevel = 64;
            _session.Character.HeroLevel = 65;

            await EnterAsync();

            PacketAssert.AreEqual(I18NPackets.Msgi(MessageType.Default, Game18NConstString.LevelTooHigh),
                _session.LastPackets.OfType<MsgiPacket>().Single());
        }

        [TestMethod]
        public async Task APlayerAlreadyInTheAreaCanWalkOn()
        {
            _area.MinimumHeroLevel = 60;
            _session.Character.MapInstance = World.GetBaseMap(Area);

            Assert.IsTrue(await EnterAsync());
        }

        [TestMethod]
        public async Task BeingInAnotherAreaDoesNotOpenThisOne()
        {
            _area.MinimumHeroLevel = 10;
            _session.Character.MapInstance.Map.MinimumHeroLevel = 30;

            Assert.IsFalse(await EnterAsync());
        }

        [TestMethod]
        public async Task TheLandOfLifeAddsItsOwnReasons()
        {
            var land = World.Freeze<Mock<ILandOfLifeService>>();
            land.Setup(s => s.IsLandOfLife(Area)).Returns(true);
            land.Setup(s => s.RefusalFor(It.IsAny<PlayerComponentBundle>())).Returns(Game18NConstString.LandOfLifeOnlyFamilyMember);

            Assert.IsFalse(await EnterAsync());
            PacketAssert.AreEqual(I18NPackets.Msgi(MessageType.Default, Game18NConstString.LandOfLifeOnlyFamilyMember),
                _session.LastPackets.OfType<MsgiPacket>().Single());
        }

        private Task<bool> EnterAsync() => World.Create<EntryService>().CanEnterAsync(_session, Area);
    }
}
