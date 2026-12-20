//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.PacketHandlers.Family;
using NosCore.Packets.ClientPackets.Families;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using DataFamilyLogType = NosCore.Data.Enumerations.Family.FamilyLogType;
using FamilyAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;

namespace NosCore.PacketHandlers.Tests.Family
{
    [TestClass]
    public class FamilyHistoryRankingAndTodayPacketHandlerTests
    {
        private TestWorld World;
        private const long FamilyId = 42;
        private const long OtherId = 900;
        private readonly List<FamilyLogDto> _logs = new();
        private ClientSession _session;
        private GameObject.Services.FamilyService.Family _family;
        private Mock<IFamilyLogService> _familyLogService;
        private Mock<IFamilyRankingService> _familyRankingService;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _logs.Clear();
            _session = await World.CreateSessionAsync();
            _family = new GameObject.Services.FamilyService.Family
            {
                FamilyId = FamilyId,
                Name = "Testers",
                Members = new List<FamilyCharacterDto>
                {
                    new() { FamilyId = FamilyId, CharacterId = _session.Character.CharacterId, Authority = FamilyAuthority.Head }
                }
            };
            _session.Character.Family = _family;

            _familyLogService = World.Freeze<Mock<IFamilyLogService>>();
            _familyLogService.Setup(s => s.GetHistoryAsync(FamilyId)).ReturnsAsync(() => _logs);
            _familyRankingService = World.Freeze<Mock<IFamilyRankingService>>();
            _session.LastPackets.Clear();
        }

        [TestMethod]
        public async Task TheHeadReadsTheHistory()
        {
            await new Spec("The history lists each entry's type, its arguments and how many hours ago it happened")
                .Given(TheFamilyLogged_With_And__HoursAgo, DataFamilyLogType.UserManaged, "Newbie", "Head", 3)
                .WhenAsync(AskingForTheHistory)
                .Then(TheHistoryShouldHoldOneEntry_With_And__HoursAgo, FamilyLogType.UserManaged, "Newbie", "Head", 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberCannotReadTheHistoryWhileTheFamilyForbidsIt()
        {
            await new Spec("A plain member gets no history while members may not read it")
                .Given(TheCharacterIsA_, FamilyAuthority.Member)
                .And(MembersMayReadTheHistory_, false)
                .And(TheFamilyLogged_With_And__HoursAgo, DataFamilyLogType.UserManaged, "Newbie", "Head", 3)
                .WhenAsync(AskingForTheHistory)
                .Then(NoHistoryShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberReadsTheHistoryOnceTheFamilyAllowsIt()
        {
            await new Spec("A plain member gets the history once members may read it")
                .Given(TheCharacterIsA_, FamilyAuthority.Member)
                .And(MembersMayReadTheHistory_, true)
                .And(TheFamilyLogged_With_And__HoursAgo, DataFamilyLogType.UserManaged, "Newbie", "Head", 3)
                .WhenAsync(AskingForTheHistory)
                .Then(TheHistoryShouldHoldOneEntry_With_And__HoursAgo, FamilyLogType.UserManaged, "Newbie", "Head", 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AKeeperFollowsTheKeeperPermission()
        {
            await new Spec("A keeper gets no history while keepers may not read it, even if members may")
                .Given(TheCharacterIsA_, FamilyAuthority.Manager)
                .And(MembersMayReadTheHistory_, true)
                .WhenAsync(AskingForTheHistory)
                .Then(NoHistoryShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NoFamilyMeansNoHistory()
        {
            await new Spec("A character without a family gets no history")
                .Given(TheCharacterHasNoFamily)
                .WhenAsync(AskingForTheHistory)
                .Then(NoHistoryShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRankingAskedForIsSentForItsTab()
        {
            _familyRankingService.Setup(s => s.GetRankingAsync(FamilyRankingType.DailyReputation))
                .ReturnsAsync(new List<FamilyRankingEntry> { new(1, "Alpha", 3, 700) });

            await World.Create<FrankCtsPacketHandler>().ExecuteAsync(new FrankCtsPacket { Type = FamilyRankingType.DailyReputation }, _session);

            var ranking = _session.LastPackets.OfType<FrankStcPacket>().Single();
            Assert.AreEqual(FamilyRankingTab.More, ranking.Type);
            Assert.AreEqual("Alpha", ranking.Entries.NotNull().Single().NotNull().FamilyName);
        }

        [TestMethod]
        public async Task AFamilyMemberOpensTheDailyMessageBox()
        {
            await new Spec("A family member asking to write today's message gets the box")
                .WhenAsync(AskingToWriteTodaysMessage)
                .Then(TheDailyMessageBoxShouldOpen_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NoFamilyMeansNoDailyMessageBox()
        {
            await new Spec("A character without a family gets no daily message box")
                .Given(TheCharacterHasNoFamily)
                .WhenAsync(AskingToWriteTodaysMessage)
                .Then(TheDailyMessageBoxShouldOpen_, false)
                .ExecuteAsync();
        }

        private void TheFamilyLogged_With_And__HoursAgo(DataFamilyLogType type, string first, string second, int hours) =>
            _logs.Add(new FamilyLogDto
            {
                FamilyId = FamilyId,
                FamilyLogType = type,
                FirstArgument = first,
                SecondArgument = second,
                Timestamp = World.Clock.GetCurrentInstant() - Duration.FromHours(hours)
            });

        private void TheCharacterIsA_(FamilyAuthority authority) => _family.Members = new List<FamilyCharacterDto>
        {
            new() { FamilyId = FamilyId, CharacterId = OtherId, Authority = FamilyAuthority.Head },
            new() { FamilyId = FamilyId, CharacterId = _session.Character.CharacterId, Authority = authority }
        };

        private void MembersMayReadTheHistory_(bool allowed) => _family.MemberCanGetHistory = allowed;

        private void TheCharacterHasNoFamily() => _session.Character.Family = null;

        private Task AskingForTheHistory() =>
            World.Create<FhistCtsPacketHandler>().ExecuteAsync(new FhistCtsPacket(), _session);

        private Task AskingToWriteTodaysMessage() => World.Create<TodayPacketHandler>().ExecuteAsync(new TodayPacket(), _session);

        private void TheHistoryShouldHoldOneEntry_With_And__HoursAgo(FamilyLogType type, string first, string second, int hours)
        {
            var entry = _session.LastPackets.OfType<GhisPacket>().Single().Entries.NotNull().Single().NotNull();
            Assert.AreEqual(type, entry.Type);
            Assert.AreEqual(first, entry.FirstArgument);
            Assert.AreEqual(second, entry.SecondArgument);
            Assert.IsNull(entry.ThirdArgument);
            Assert.AreEqual(hours, entry.HoursAgo);
        }

        private void NoHistoryShouldBeSent() => Assert.IsFalse(_session.LastPackets.OfType<GhisPacket>().Any());

        private void TheDailyMessageBoxShouldOpen_(bool opened) =>
            Assert.AreEqual(opened, _session.LastPackets.OfType<TodayStcPacket>().Any());
    }
}
