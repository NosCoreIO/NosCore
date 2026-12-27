//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using Microsoft.Extensions.Localization;
using NosCore.Core.I18N;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.PacketHandlers.Command;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Command
{
    [TestClass]
    public class PenaltyCommandTests
    {
        private const string TargetName = "Target";
        private TestWorld World;
        private ClientSession _moderator;
        private Mock<IPenaltyService> _penalties;
        private readonly AccountDto _target = new() { AccountId = 42, Name = "target-account" };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _moderator = await World.CreateSessionAsync();
            _moderator.Account.Authority = AuthorityType.Moderator;
            _penalties = World.Freeze<Mock<IPenaltyService>>();
            _penalties.Setup(s => s.FindAccountAsync(TargetName, It.IsAny<int>())).ReturnsAsync(_target);
            _penalties.Setup(s => s.MayPunish(It.IsAny<AccountDto>(), _target)).Returns(true);
        }

        [TestMethod]
        public async Task MutingGivesAMuteForTheGivenMinutesAndTellsTheModerator()
        {
            await World.Create<MutePacketHandler>().ExecuteAsync(
                new MutePacket { Name = TargetName, Minutes = 30, Reason = "spam" }, _moderator);

            ShouldHaveGiven(PenaltyType.Muted, World.Clock.GetCurrentInstant().Plus(Duration.FromMinutes(30)), "spam");
            var told = _moderator.LastPackets.OfType<Msgi2Packet>().Single();
            Assert.AreEqual(Game18NConstString.HasBeenPunished, told.Message);
            Assert.AreEqual(TargetName, told.Game18NArguments[0]);
            Assert.AreEqual(30, told.Game18NArguments[1]);
        }

        [TestMethod]
        public async Task EachBlockGivesItsOwnPenalty()
        {
            var end = World.Clock.GetCurrentInstant().Plus(Duration.FromMinutes(30));

            await World.Create<BlockExpPacketHandler>().ExecuteAsync(new BlockExpPacket { Name = TargetName, Minutes = 30 }, _moderator);
            ShouldHaveGivenOnly(PenaltyType.BlockExp, end);
            await World.Create<BlockFExpPacketHandler>().ExecuteAsync(new BlockFExpPacket { Name = TargetName, Minutes = 30 }, _moderator);
            ShouldHaveGivenOnly(PenaltyType.BlockFExp, end);
            await World.Create<BlockRepPacketHandler>().ExecuteAsync(new BlockRepPacket { Name = TargetName, Minutes = 30 }, _moderator);
            ShouldHaveGivenOnly(PenaltyType.BlockRep, end);

            Assert.AreEqual(3, _moderator.LastPackets.OfType<Msgi2Packet>().Count(p => p.Message == Game18NConstString.HasBeenPunished));
        }

        [TestMethod]
        public async Task BanningGivesABanAndDisconnectsTheAccount()
        {
            await World.Create<BanPacketHandler>().ExecuteAsync(new BanPacket { Name = TargetName, Days = 3 }, _moderator);

            ShouldHaveGiven(PenaltyType.Banned, World.Clock.GetCurrentInstant().Plus(Duration.FromDays(3)), string.Empty);
            World.PubSubHub.Verify(s => s.DisconnectAccountAsync(_target.Name), Times.Once);
            Assert.AreEqual(3 * 24 * 60, _moderator.LastPackets.OfType<Msgi2Packet>().Single().Game18NArguments[1]);
        }

        [TestMethod]
        public async Task ABanOfZeroDaysLastsForever()
        {
            await World.Create<BanPacketHandler>().ExecuteAsync(new BanPacket { Name = TargetName, Days = 0 }, _moderator);

            ShouldHaveGiven(PenaltyType.Banned, NosCore.GameObject.Services.PenaltyService.PenaltyService.Forever, string.Empty);
        }

        [TestMethod]
        public async Task WarningGivesAWarningAndTellsTheModeratorTheCount()
        {
            _penalties.Setup(s => s.CountAsync(_target.AccountId, PenaltyType.Warning)).ReturnsAsync(2);
            var localizer = World.Freeze<Mock<IGameLanguageLocalizer>>();
            localizer.Setup(l => l[LanguageKey.WARNING_GIVEN, It.IsAny<RegionType>(), It.IsAny<object[]>()])
                .Returns((LanguageKey key, RegionType _, object[] arguments) => new LocalizedString(key.ToString(), string.Join("|", arguments)));

            await World.Create<WarnPacketHandler>().ExecuteAsync(new WarnPacket { Name = TargetName, Reason = "spam" }, _moderator);

            ShouldHaveGiven(PenaltyType.Warning, World.Clock.GetCurrentInstant(), "spam");
            var told = _moderator.LastPackets.OfType<SayPacket>().Single();
            Assert.AreEqual(SayColorType.Yellow, told.Type);
            Assert.AreEqual($"{TargetName}|2", told.Message);
        }

        [TestMethod]
        public async Task UnbanningAndUnmutingLiftTheirOwnPenalty()
        {
            _penalties.Setup(s => s.LiftAsync(_target.AccountId, PenaltyType.Banned)).ReturnsAsync(true);

            await World.Create<UnbanPacketHandler>().ExecuteAsync(new UnbanPacket { Name = TargetName }, _moderator);
            await World.Create<UnmutePacketHandler>().ExecuteAsync(new UnmutePacket { Name = TargetName }, _moderator);

            _penalties.Verify(s => s.LiftAsync(_target.AccountId, PenaltyType.Banned), Times.Once);
            _penalties.Verify(s => s.LiftAsync(_target.AccountId, PenaltyType.Muted), Times.Once);
            CollectionAssert.AreEqual(new[] { SayColorType.Green, SayColorType.Yellow },
                _moderator.LastPackets.OfType<SayPacket>().Select(p => p.Type).ToArray());
        }

        [TestMethod]
        public async Task AnUnknownNameIsRefusedAndNothingIsWritten()
        {
            await World.Create<BanPacketHandler>().ExecuteAsync(new BanPacket { Name = "Nobody", Days = 1 }, _moderator);
            await World.Create<MutePacketHandler>().ExecuteAsync(new MutePacket { Name = "Nobody", Minutes = 1 }, _moderator);
            await World.Create<UnbanPacketHandler>().ExecuteAsync(new UnbanPacket { Name = "Nobody" }, _moderator);

            Assert.AreEqual(3, _moderator.LastPackets.OfType<InfoiPacket>().Count(p => p.Message == Game18NConstString.UnknownCharacter));
            NothingShouldBeWritten();
        }

        [TestMethod]
        public async Task AnAccountTheModeratorMayNotPunishIsRefused()
        {
            _penalties.Setup(s => s.MayPunish(It.IsAny<AccountDto>(), _target)).Returns(false);

            await World.Create<BanPacketHandler>().ExecuteAsync(new BanPacket { Name = TargetName, Days = 3 }, _moderator);
            await World.Create<WarnPacketHandler>().ExecuteAsync(new WarnPacket { Name = TargetName }, _moderator);
            await World.Create<UnmutePacketHandler>().ExecuteAsync(new UnmutePacket { Name = TargetName }, _moderator);

            Assert.AreEqual(3, _moderator.LastPackets.OfType<SayPacket>().Count(p => p.Type == SayColorType.Red));
            Assert.IsFalse(_moderator.LastPackets.OfType<Msgi2Packet>().Any());
            NothingShouldBeWritten();
        }

        private void ShouldHaveGiven(PenaltyType penalty, Instant end, string reason)
        {
            var admin = _moderator.Character.Name;
            _penalties.Verify(s => s.GiveAsync(_target.AccountId, penalty, end, reason, admin), Times.Once);
        }

        private void ShouldHaveGivenOnly(PenaltyType penalty, Instant end)
        {
            ShouldHaveGiven(penalty, end, string.Empty);
            _penalties.Verify(s => s.GiveAsync(It.IsAny<long>(), It.IsAny<PenaltyType>(), It.IsAny<Instant>(), It.IsAny<string>(),
                It.IsAny<string>()), Times.Once);
            _penalties.Invocations.Clear();
        }

        private void NothingShouldBeWritten()
        {
            _penalties.Verify(s => s.GiveAsync(It.IsAny<long>(), It.IsAny<PenaltyType>(), It.IsAny<Instant>(), It.IsAny<string>(),
                It.IsAny<string>()), Times.Never);
            _penalties.Verify(s => s.LiftAsync(It.IsAny<long>(), It.IsAny<PenaltyType>()), Times.Never);
            World.PubSubHub.Verify(s => s.DisconnectAccountAsync(It.IsAny<string>()), Times.Never);
        }
    }
}
