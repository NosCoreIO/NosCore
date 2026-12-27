//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Shared.Enumerations;
using System.Linq;
using NosCore.Tests.Shared;
using PenaltyServiceImpl = NosCore.GameObject.Services.PenaltyService.PenaltyService;

namespace NosCore.GameObject.Tests.Services.PenaltyService
{
    [TestClass]
    public class PenaltyServiceTests
    {
        private const long AccountId = 7;

        private TestWorld World;
        private PenaltyServiceImpl _service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _service = World.Create<PenaltyServiceImpl>();
        }

        [TestMethod]
        public async Task AnAccountWithoutPenaltiesMaySpeakAndLogIn()
        {
            Assert.IsNull(await _service.GetMuteLeftAsync(AccountId));
            Assert.IsFalse(await _service.IsBannedAsync(AccountId));
        }

        [TestMethod]
        public async Task ARunningMuteSaysHowLongIsLeft()
        {
            await GiveAsync(PenaltyType.Muted, Duration.FromMinutes(90));

            World.Clock.Advance(Duration.FromMinutes(30));

            Assert.AreEqual(Duration.FromMinutes(60), await _service.GetMuteLeftAsync(AccountId));
        }

        [TestMethod]
        public async Task AMuteThatHasEndedIsGone()
        {
            await GiveAsync(PenaltyType.Muted, Duration.FromMinutes(10));

            World.Clock.Advance(Duration.FromMinutes(10));

            Assert.IsNull(await _service.GetMuteLeftAsync(AccountId));
        }

        [TestMethod]
        public async Task TheLongestOfSeveralMutesCounts()
        {
            await GiveAsync(PenaltyType.Muted, Duration.FromMinutes(10));
            await GiveAsync(PenaltyType.Muted, Duration.FromHours(2));
            await GiveAsync(PenaltyType.Muted, Duration.FromMinutes(30));

            Assert.AreEqual(Duration.FromHours(2), await _service.GetMuteLeftAsync(AccountId));
        }

        [TestMethod]
        public async Task AMuteIsNotABanAndABanIsNotAMute()
        {
            await GiveAsync(PenaltyType.Muted, Duration.FromHours(1));
            Assert.IsFalse(await _service.IsBannedAsync(AccountId));

            await GiveAsync(PenaltyType.Banned, Duration.FromHours(1), accountId: 8);
            Assert.IsNull(await _service.GetMuteLeftAsync(8));
            Assert.IsTrue(await _service.IsBannedAsync(8));
        }

        [TestMethod]
        public async Task ABanEndsOnItsDate()
        {
            await GiveAsync(PenaltyType.Banned, Duration.FromDays(1));
            Assert.IsTrue(await _service.IsBannedAsync(AccountId));

            World.Clock.Advance(Duration.FromDays(1));
            Assert.IsFalse(await _service.IsBannedAsync(AccountId));
        }

        [TestMethod]
        public async Task AnotherAccountsPenaltyDoesNotCount()
        {
            await GiveAsync(PenaltyType.Muted, Duration.FromHours(1), accountId: 8);
            await GiveAsync(PenaltyType.Banned, Duration.FromHours(1), accountId: 8);

            Assert.IsNull(await _service.GetMuteLeftAsync(AccountId));
            Assert.IsFalse(await _service.IsBannedAsync(AccountId));
        }

        [TestMethod]
        public async Task APenaltyWrittenElsewhereIsSeenOnceTheSnapshotExpires()
        {
            Assert.IsFalse(await _service.IsRunningAsync(AccountId, PenaltyType.BlockRep));
            await GiveAsync(PenaltyType.BlockRep, Duration.FromHours(1));

            Assert.IsFalse(await _service.IsRunningAsync(AccountId, PenaltyType.BlockRep));
            World.Clock.Advance(PenaltyServiceImpl.SnapshotLifetime);
            Assert.IsTrue(await _service.IsRunningAsync(AccountId, PenaltyType.BlockRep));
        }

        [TestMethod]
        public async Task WorkThatKeepsItsMapDoesNotWaitForAnExpiredSnapshot()
        {
            var map = World.GetBaseMap(TestWorld.TestMapId);
            Assert.IsFalse(await _service.IsRunningAsync(AccountId, PenaltyType.BlockExp));
            await GiveAsync(PenaltyType.BlockExp, Duration.FromHours(1));
            World.Clock.Advance(PenaltyServiceImpl.SnapshotLifetime);

            Assert.IsFalse(await OnTheMapAsync(), "the last snapshot still counts");

            for (var tries = 0; tries < 100 && !await OnTheMapAsync(); tries++)
            {
                await Task.Delay(20);
            }

            Assert.IsTrue(await OnTheMapAsync(), "the one read meanwhile counts next");

            Task<bool> OnTheMapAsync() => map.Executor.RunAsync(() => _service.IsRunningAsync(AccountId, PenaltyType.BlockExp));
        }

        [TestMethod]
        public async Task APenaltyGivenOrLiftedHereIsSeenAtOnce()
        {
            Assert.IsFalse(await _service.IsRunningAsync(AccountId, PenaltyType.BlockRep));

            await _service.GiveAsync(AccountId, PenaltyType.BlockRep, World.Clock.GetCurrentInstant().Plus(Duration.FromHours(1)),
                "test", "admin");
            Assert.IsTrue(await _service.IsRunningAsync(AccountId, PenaltyType.BlockRep));
            Assert.IsFalse(await _service.IsRunningAsync(AccountId, PenaltyType.BlockExp));

            Assert.IsTrue(await _service.LiftAsync(AccountId, PenaltyType.BlockRep));
            Assert.IsFalse(await _service.IsRunningAsync(AccountId, PenaltyType.BlockRep));
        }

        [TestMethod]
        public async Task ASnapshotStillEndsAPenaltyOnItsDate()
        {
            await GiveAsync(PenaltyType.BlockRep, Duration.FromSeconds(5));
            Assert.IsTrue(await _service.IsRunningAsync(AccountId, PenaltyType.BlockRep));

            World.Clock.Advance(Duration.FromSeconds(5));
            Assert.IsFalse(await _service.IsRunningAsync(AccountId, PenaltyType.BlockRep));
        }

        [TestMethod]
        public async Task AnActiveCharacterNameLeadsToItsAccount()
        {
            var target = await World.CreateSessionAsync();

            var account = await _service.FindAccountAsync(target.Character.Name, target.Character.ServerId);

            Assert.AreEqual(target.Account.AccountId, account?.AccountId);
            Assert.IsNull(await _service.FindAccountAsync("Nobody", target.Character.ServerId));
            Assert.IsNull(await _service.FindAccountAsync(null, target.Character.ServerId));
        }

        [TestMethod]
        public void AModeratorOnlyPunishesAccountsBelowThem()
        {
            var moderator = new AccountDto { AccountId = 1, Authority = AuthorityType.Moderator };

            Assert.IsTrue(_service.MayPunish(moderator, new AccountDto { AccountId = 2, Authority = AuthorityType.User }));
            Assert.IsFalse(_service.MayPunish(moderator, new AccountDto { AccountId = 2, Authority = AuthorityType.GameMaster }));
            Assert.IsFalse(_service.MayPunish(moderator, new AccountDto { AccountId = 2, Authority = AuthorityType.Moderator }));
            Assert.IsFalse(_service.MayPunish(moderator, moderator));
        }

        [TestMethod]
        public async Task AGivenPenaltyIsLoggedWithItsReasonAndAdmin()
        {
            await _service.GiveAsync(AccountId, PenaltyType.Warning, World.Clock.GetCurrentInstant(), "spam", "admin");
            await _service.GiveAsync(AccountId, PenaltyType.Warning, World.Clock.GetCurrentInstant(), string.Empty, "admin");

            Assert.AreEqual(2, await _service.CountAsync(AccountId, PenaltyType.Warning));
            Assert.AreEqual(0, await _service.CountAsync(AccountId, PenaltyType.Muted));
            var first = (await World.PenaltyLogDao.Where(p => p.AccountId == AccountId).ToListAsync()).First();
            Assert.AreEqual("spam", first?.Reason);
            Assert.AreEqual("admin", first?.AdminName);
        }

        [TestMethod]
        public async Task APenaltyUntilForeverNeverEnds()
        {
            await _service.GiveAsync(AccountId, PenaltyType.Banned, PenaltyServiceImpl.Forever, string.Empty, "admin");

            World.Clock.Advance(Duration.FromDays(36500));

            Assert.IsTrue(await _service.IsBannedAsync(AccountId));
        }

        [TestMethod]
        public async Task LiftingABanLeavesAMuteInPlace()
        {
            var end = World.Clock.GetCurrentInstant().Plus(Duration.FromMinutes(30));
            await _service.GiveAsync(AccountId, PenaltyType.Banned, end, string.Empty, "admin");
            await _service.GiveAsync(AccountId, PenaltyType.Muted, end, string.Empty, "admin");

            Assert.IsTrue(await _service.LiftAsync(AccountId, PenaltyType.Banned));

            Assert.IsFalse(await _service.IsBannedAsync(AccountId));
            Assert.AreEqual(Duration.FromMinutes(30), await _service.GetMuteLeftAsync(AccountId));
            Assert.IsFalse(await _service.LiftAsync(AccountId, PenaltyType.Banned));
        }

        [TestMethod]
        public async Task ACharacterPenaltyCoversOnlyThatAccountsCharacters()
        {
            var target = await World.CreateSessionAsync();
            var other = await World.CreateSessionAsync();

            await _service.GiveAsync(target.Account.AccountId, PenaltyType.BlockFExp,
                World.Clock.GetCurrentInstant().Plus(Duration.FromMinutes(30)), string.Empty, "admin");

            Assert.IsTrue(await _service.IsRunningForCharacterAsync(target.Character.CharacterId, PenaltyType.BlockFExp));
            Assert.IsFalse(await _service.IsRunningForCharacterAsync(other.Character.CharacterId, PenaltyType.BlockFExp));
        }

        private Task GiveAsync(PenaltyType penalty, Duration length, long accountId = AccountId)
        {
            var now = World.Clock.GetCurrentInstant();
            return World.PenaltyLogDao.TryInsertOrUpdateAsync(new PenaltyLogDto
            {
                AccountId = accountId,
                Penalty = penalty,
                DateStart = now,
                DateEnd = now.Plus(length),
                AdminName = "admin",
                Reason = "test",
            });
        }
    }
}
