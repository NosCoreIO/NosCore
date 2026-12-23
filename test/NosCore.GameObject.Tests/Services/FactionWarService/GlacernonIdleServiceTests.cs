//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FactionWarService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.FactionWarService
{
    [TestClass]
    public class GlacernonIdleServiceTests
    {
        private const short PortMap = 145;
        private const short PortX = 48;
        private const short PortY = 44;

        private TestWorld World;
        private ClientSession _session;
        private Mock<IMapChangeService> _mapChange;
        private GlacernonIdleService _service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance.IsAct4 = true;
            World.Inject(new List<TeleporterDto>
            {
                new() { Runner = NrunRunnerType.ReturnFromGlacernon, MapId = PortMap, MapX = PortX, MapY = PortY },
            });
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            _service = World.Create<GlacernonIdleService>();
            await _service.CheckAsync(_session);
            _session.LastPackets.Clear();
        }

        [TestMethod]
        public async Task AnIdlePlayerIsWarnedAsTheHourRunsOut()
        {
            await new Spec("Each warning names the minutes left and is shown once")
                .WhenAsync(_MinutesPass, 29)
                .Then(NothingShouldBeShown)
                .WhenAsync(_MinutesPass, 1)
                .Then(ThePlayerShouldBeWarnedOf_MinutesLeft, 30)
                .WhenAsync(_MinutesPass, 1)
                .Then(NothingShouldBeShown)
                .WhenAsync(_MinutesPass, 28)
                .Then(ThePlayerShouldBeWarnedOf_MinutesLeft, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnHourWithoutPointsSendsThePlayerBackToThePort()
        {
            await new Spec("After an hour the player is told why, then sent where the way back from Glacernon leads")
                .WhenAsync(_MinutesPass, 60)
                .Then(ThePlayerShouldBeToldTheyAreSentOut)
                .And(ThePlayerShouldHaveBeenSentToThePort_Times, 0)
                .WhenAsync(TheNoticeHasBeenRead)
                .Then(ThePlayerShouldHaveBeenSentToThePort_Times, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EarningPointsStartsTheHourAgain()
        {
            await new Spec("Points earned late in the hour give the player a full hour more")
                .GivenAsync(_MinutesPass, 59)
                .And(ThePlayerEarnsPoints)
                .WhenAsync(_MinutesPass, 29)
                .Then(NothingShouldBeShown)
                .WhenAsync(_MinutesPass, 1)
                .Then(ThePlayerShouldBeWarnedOf_MinutesLeft, 30)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallenPlayerIsSentOnceTheyStand()
        {
            await new Spec("A fallen player answers their revival before being sent out")
                .GivenAsync(_MinutesPass, 60)
                .And(ThePlayerIsAlive_, false)
                .WhenAsync(TheNoticeHasBeenRead)
                .Then(ThePlayerShouldHaveBeenSentToThePort_Times, 0)
                .Given(ThePlayerIsAlive_, true)
                .WhenAsync(_MinutesPass, 0)
                .Then(ThePlayerShouldHaveBeenSentToThePort_Times, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TimeInARaidDoesNotCount()
        {
            await new Spec("A player inside a Glacernon raid is left alone and gets a full hour afterwards")
                .GivenAsync(_MinutesPass, 59)
                .And(ThePlayerIsOnA_, MapInstanceType.Act4Instance)
                .WhenAsync(_MinutesPass, 50)
                .Then(NothingShouldBeShown)
                .Given(ThePlayerIsOnA_, MapInstanceType.BaseMapInstance)
                .WhenAsync(_MinutesPass, 0)
                .AndAsync(_MinutesPass, 29)
                .Then(NothingShouldBeShown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PlayersOutsideGlacernonAreLeftAlone()
        {
            await new Spec("Nobody is sent away from an ordinary map")
                .Given(ThePlayerIsOutsideGlacernon)
                .WhenAsync(_MinutesPass, 60)
                .AndAsync(_MinutesPass, 60)
                .Then(NothingShouldBeShown)
                .And(ThePlayerShouldHaveBeenSentToThePort_Times, 0)
                .ExecuteAsync();
        }

        private Task _MinutesPass(int minutes)
        {
            _session.LastPackets.Clear();
            World.Clock.AdvanceMinutes(minutes);
            return _service.CheckAsync(_session);
        }

        private Task TheNoticeHasBeenRead()
        {
            World.Clock.Advance(GlacernonIdleService.NoticeTime);
            return _service.CheckAsync(_session);
        }

        private void ThePlayerEarnsPoints() => _session.Character.EarnContribution(30, World.Clock.GetCurrentInstant());

        private void ThePlayerIsAlive_(bool alive) => _session.Character.IsAlive = alive;

        private void ThePlayerIsOnA_(MapInstanceType type) => _session.Character.MapInstance.MapInstanceType = type;

        private void ThePlayerIsOutsideGlacernon() => _session.Character.MapInstance.IsAct4 = false;

        private void NothingShouldBeShown() => Assert.IsFalse(_session.LastPackets.OfType<MsgiPacket>().Any());

        private void ThePlayerShouldBeWarnedOf_MinutesLeft(int minutes) =>
            PacketAssert.AreEqual(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = Game18NConstString.IfYouDonTEarnAny,
                ArgumentType = 4,
                Game18NArguments = { minutes },
            }, _session.LastPackets.OfType<MsgiPacket>().Single());

        private void ThePlayerShouldBeToldTheyAreSentOut() =>
            Assert.AreEqual(Game18NConstString.YouWillBeKickedOutOf, _session.LastPackets.OfType<MsgiPacket>().Single().Message);

        private void ThePlayerShouldHaveBeenSentToThePort_Times(int times) =>
            _mapChange.Verify(s => s.ChangeMapAsync(_session, PortMap, PortX, PortY), Times.Exactly(times));
    }
}
