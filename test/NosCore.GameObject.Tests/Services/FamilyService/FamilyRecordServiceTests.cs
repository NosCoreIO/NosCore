//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using NosCore.Database.Mapping;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Miniland;
using NosCore.Data.WebApi;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.WarehouseService;
using NosCore.Tests.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FamilyAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;
using FamilyEntity = NosCore.Database.Entities.Family;
using FamilyLogType = NosCore.Data.Enumerations.Family.FamilyLogType;
using FamilyMemberRank = NosCore.Data.Enumerations.Family.FamilyMemberRank;
using GenderType = NosCore.Packets.Enumerations.GenderType;

namespace NosCore.GameObject.Tests.Services.FamilyService
{
    [TestClass]
    public class FamilyRecordServiceTests
    {
        private const long HeadId = 1;
        private const long DeputyId = 2;
        private const long OutsiderId = 3;

        private TestWorld World;

        private IDao<FamilyDto, long> _familyDao;
        private IDao<FamilyCharacterDto, long> _familyCharacterDao;
        private IDao<FamilyLogDto, long> _familyLogDao;
        private IDao<FamilyQuestProgressDto, long> _familyQuestProgressDao;
        private IDao<FamilyQuestContributionDto, long> _familyQuestContributionDao;
        private IDao<FamilyWaitDto, long> _familyWaitDao;
        private FamilyRecordService _service;
        private Mock<IWarehouseService> _warehouse;
        private long _familyId;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            var context = World.DbContextBuilder;
            _familyDao = new Dao<FamilyEntity, FamilyDto, long>(NullLogger<Dao<FamilyEntity, FamilyDto, long>>.Instance, TestLocalizers.DaoLog, context, EntityMapper.Instance);
            _familyCharacterDao = new Dao<Database.Entities.FamilyCharacter, FamilyCharacterDto, long>(
                NullLogger<Dao<Database.Entities.FamilyCharacter, FamilyCharacterDto, long>>.Instance, TestLocalizers.DaoLog, context, EntityMapper.Instance);
            _familyLogDao = new Dao<Database.Entities.FamilyLog, FamilyLogDto, long>(
                NullLogger<Dao<Database.Entities.FamilyLog, FamilyLogDto, long>>.Instance, TestLocalizers.DaoLog, context, EntityMapper.Instance);
            _familyQuestProgressDao = new Dao<Database.Entities.FamilyQuestProgress, FamilyQuestProgressDto, long>(
                NullLogger<Dao<Database.Entities.FamilyQuestProgress, FamilyQuestProgressDto, long>>.Instance, TestLocalizers.DaoLog, context, EntityMapper.Instance);
            _familyQuestContributionDao = new Dao<Database.Entities.FamilyQuestContribution, FamilyQuestContributionDto, long>(
                NullLogger<Dao<Database.Entities.FamilyQuestContribution, FamilyQuestContributionDto, long>>.Instance, TestLocalizers.DaoLog, context, EntityMapper.Instance);
            _familyId = (await _familyDao.TryInsertOrUpdateAsync(new FamilyDto
            {
                Name = "Testers", FamilyLevel = 1, MaxSize = 3, FamilyMessage = string.Empty
            })).NotNull().FamilyId;
            await _familyCharacterDao.TryInsertOrUpdateAsync(new FamilyCharacterDto
            {
                FamilyId = _familyId, CharacterId = HeadId, Authority = FamilyAuthority.Head, DailyMessage = string.Empty
            }).OrThrowAsync();
            await _familyCharacterDao.TryInsertOrUpdateAsync(new FamilyCharacterDto
            {
                FamilyId = _familyId, CharacterId = DeputyId, Authority = FamilyAuthority.Assistant, DailyMessage = string.Empty
            }).OrThrowAsync();
            World.Inject(_familyDao);
            World.Inject(_familyCharacterDao);
            World.Inject(_familyLogDao);
            World.Inject(_familyQuestProgressDao);
            World.Inject(_familyQuestContributionDao);
            _familyWaitDao = new Dao<Database.Entities.FamilyWait, FamilyWaitDto, long>(
                NullLogger<Dao<Database.Entities.FamilyWait, FamilyWaitDto, long>>.Instance, TestLocalizers.DaoLog, context, EntityMapper.Instance);
            World.Inject(_familyWaitDao);
            _warehouse = World.Freeze<Mock<IWarehouseService>>();
            _warehouse.Setup(s => s.GetItemsAsync(null, It.IsAny<long?>(), WarehouseType.FamilyWareHouse, null))
                .ReturnsAsync(new List<WarehouseLink>());
            _service = World.Create<FamilyRecordService>();
        }

        private async Task<FamilyDto?> FamilyAsync() => await _familyDao.FirstOrDefaultAsync(s => s.FamilyId == _familyId);

        private async Task<FamilyCharacterDto?> MemberAsync(long characterId) =>
            await _familyCharacterDao.FirstOrDefaultAsync(s => s.CharacterId == characterId);

        [TestMethod]
        public async Task ANoticeTouchesNothingElseOnTheFamily()
        {
            var family = (await FamilyAsync()).NotNull();
            family.FamilyLevel = 4;
            family.FamilyExperience = 1200;
            await _familyDao.TryInsertOrUpdateAsync(family).OrThrowAsync();

            Assert.IsTrue(await _service.ChangeAsync(_familyId, HeadId, new FamilyChange { FamilyMessage = "meet at the bank" }, []));

            var stored = (await FamilyAsync()).NotNull();
            Assert.AreEqual("meet at the bank", stored.FamilyMessage);
            Assert.AreEqual(4, stored.FamilyLevel);
            Assert.AreEqual(1200, stored.FamilyExperience);
        }

        [TestMethod]
        public async Task ATitleKeepsTheMembersContribution()
        {
            var membership = (await MemberAsync(DeputyId)).NotNull();
            membership.Experience = 500;
            await _familyCharacterDao.TryInsertOrUpdateAsync(membership).OrThrowAsync();

            Assert.IsTrue(await _service.ChangeAsync(_familyId, HeadId, null,
                [new FamilyMemberChange(DeputyId) { Rank = FamilyMemberRank.Uncle }]));

            var stored = (await MemberAsync(DeputyId)).NotNull();
            Assert.AreEqual(FamilyMemberRank.Uncle, stored.Rank);
            Assert.AreEqual(500, stored.Experience);
            Assert.AreEqual(FamilyAuthority.Assistant, stored.Authority);
        }

        [TestMethod]
        public async Task TheHeadsGenderAndEveryTitleChangeTogether()
        {
            Assert.IsTrue(await _service.ChangeAsync(_familyId, HeadId, null,
                [new FamilyMemberChange(DeputyId) { Rank = FamilyMemberRank.Uncle }]));

            Assert.IsTrue(await _service.ChangeAsync(_familyId, HeadId, new FamilyChange { FamilyHeadGender = GenderType.Female },
            [
                new FamilyMemberChange(HeadId) { Rank = FamilyMemberRank.Nothing },
                new FamilyMemberChange(DeputyId) { Rank = FamilyMemberRank.Nothing }
            ]));

            Assert.AreEqual(GenderType.Female, (await FamilyAsync()).NotNull().FamilyHeadGender);
            Assert.AreEqual(FamilyMemberRank.Nothing, (await MemberAsync(DeputyId)).NotNull().Rank);
        }

        [TestMethod]
        public async Task AFamilyThatIsGoneIsNotRecreated()
        {
            Assert.IsFalse(await _service.ChangeAsync(_familyId + 1, HeadId, new FamilyChange { FamilyMessage = "hello" }, []));
            Assert.IsNull(await _familyDao.FirstOrDefaultAsync(s => s.FamilyId == _familyId + 1));
        }

        [TestMethod]
        public async Task AMemberWhoMovedToAnotherFamilyIsNotChanged()
        {
            Assert.IsFalse(await _service.ChangeAsync(_familyId + 1, HeadId, null,
                [new FamilyMemberChange(DeputyId) { Rank = FamilyMemberRank.Uncle }]));

            Assert.AreNotEqual(FamilyMemberRank.Uncle, (await MemberAsync(DeputyId)).NotNull().Rank);
        }

        [TestMethod]
        public async Task NothingIsWrittenWhenOneOfTheMembersHasLeft()
        {
            Assert.IsFalse(await _service.ChangeAsync(_familyId, HeadId, new FamilyChange { FamilyMessage = "hello" },
            [
                new FamilyMemberChange(DeputyId) { Authority = FamilyAuthority.Head },
                new FamilyMemberChange(OutsiderId) { Authority = FamilyAuthority.Assistant }
            ]));

            Assert.AreEqual(string.Empty, (await FamilyAsync()).NotNull().FamilyMessage);
            Assert.AreEqual(FamilyAuthority.Assistant, (await MemberAsync(DeputyId)).NotNull().Authority);
        }

        [TestMethod]
        public async Task AFailedSaveIsReported()
        {
            var familyCharacterDao = DaoMock.Create<FamilyCharacterDto, long>();
            familyCharacterDao.Setup(s => s.Where(It.IsAny<System.Linq.Expressions.Expression<System.Func<FamilyCharacterDto, bool>>>()))
                .Returns((new List<FamilyCharacterDto>
                {
                    new FamilyCharacterDto { CharacterId = HeadId, FamilyId = _familyId, Authority = FamilyAuthority.Head },
                    new FamilyCharacterDto { CharacterId = DeputyId, FamilyId = _familyId, Authority = FamilyAuthority.Assistant }
                }).AsAsyncQueryable());
#nullable disable
            familyCharacterDao.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<FamilyCharacterDto>()))
                .Returns(Task.FromResult<FamilyCharacterDto>(null));
#nullable restore
            World.Inject(familyCharacterDao.Object);
            var service = World.Create<FamilyRecordService>();

            Assert.IsFalse(await service.ChangeAsync(_familyId, HeadId, null,
                [new FamilyMemberChange(DeputyId) { Rank = FamilyMemberRank.Uncle }]));
        }

        private async Task SetAuthorityAsync(long characterId, FamilyAuthority authority)
        {
            var membership = (await MemberAsync(characterId)).NotNull();
            membership.Authority = authority;
            await _familyCharacterDao.TryInsertOrUpdateAsync(membership).OrThrowAsync();
        }

        private Task<bool> NoticeAsync(long actorId) =>
            _service.ChangeAsync(_familyId, actorId, new FamilyChange { FamilyMessage = "by " + actorId }, []);

        [TestMethod]
        public async Task ADeputyWhoWasDemotedNoLongerSetsTheNotice()
        {
            Assert.IsTrue(await NoticeAsync(DeputyId));
            await SetAuthorityAsync(DeputyId, FamilyAuthority.Member);

            Assert.IsFalse(await NoticeAsync(DeputyId));

            Assert.AreEqual("by " + DeputyId, (await FamilyAsync()).NotNull().FamilyMessage);
        }

        [TestMethod]
        public async Task AKeeperSetsTheNoticeOnlyWhileTheStoredFamilyAllowsIt()
        {
            await SetAuthorityAsync(DeputyId, FamilyAuthority.Manager);
            Assert.IsFalse(await NoticeAsync(DeputyId));

            Assert.IsTrue(await _service.ChangeAsync(_familyId, HeadId, new FamilyChange { ManagerCanNotice = true }, []));

            Assert.IsTrue(await NoticeAsync(DeputyId));
        }

        [TestMethod]
        public async Task SomeoneOutsideTheFamilyChangesNothing()
        {
            Assert.IsFalse(await NoticeAsync(OutsiderId));

            Assert.AreEqual(string.Empty, (await FamilyAsync()).NotNull().FamilyMessage);
        }

        [TestMethod]
        public async Task OnlyTheStoredHeadChangesPermissionsAndTheHeadsGender()
        {
            Assert.IsFalse(await _service.ChangeAsync(_familyId, DeputyId, new FamilyChange { ManagerCanInvite = true }, []));
            Assert.IsFalse(await _service.ChangeAsync(_familyId, DeputyId, new FamilyChange { FamilyHeadGender = GenderType.Female }, []));
            // A notice the deputy may set does not carry a permission along with it.
            Assert.IsFalse(await _service.ChangeAsync(_familyId, DeputyId,
                new FamilyChange { FamilyMessage = "hello", ManagerCanInvite = true }, []));

            var stored = (await FamilyAsync()).NotNull();
            Assert.IsFalse(stored.ManagerCanInvite);
            Assert.AreEqual(GenderType.Male, stored.FamilyHeadGender);
            Assert.AreEqual(string.Empty, stored.FamilyMessage);
        }

        [TestMethod]
        public async Task OnlyTheStoredHeadGivesTitles()
        {
            Assert.IsFalse(await _service.ChangeAsync(_familyId, DeputyId, null,
                [new FamilyMemberChange(DeputyId) { Rank = FamilyMemberRank.Uncle }]));

            Assert.AreNotEqual(FamilyMemberRank.Uncle, (await MemberAsync(DeputyId)).NotNull().Rank);
        }

        [TestMethod]
        public async Task ADailyMessageIsOnlyWrittenByItsOwner()
        {
            Assert.IsFalse(await _service.ChangeAsync(_familyId, HeadId, null,
                [new FamilyMemberChange(DeputyId) { DailyMessage = "not mine" }]));
            Assert.IsTrue(await _service.ChangeAsync(_familyId, DeputyId, null,
                [new FamilyMemberChange(DeputyId) { DailyMessage = "mine" }]));

            Assert.AreEqual("mine", (await MemberAsync(DeputyId)).NotNull().DailyMessage);
        }

        [TestMethod]
        public async Task ADeputyWhoWasDemotedNoLongerAppointsKeepers()
        {
            Assert.IsTrue(await _service.AddMemberAsync(_familyId, HeadId, OutsiderId) == FamilyMemberAddition.Added);
            await SetAuthorityAsync(DeputyId, FamilyAuthority.Member);

            Assert.IsFalse(await _service.ChangeAsync(_familyId, DeputyId, null,
                [new FamilyMemberChange(OutsiderId) { Authority = FamilyAuthority.Manager }]));

            Assert.AreEqual(FamilyAuthority.Member, (await MemberAsync(OutsiderId)).NotNull().Authority);
        }

        [TestMethod]
        public async Task AHeadPassRequestedByAnyoneButTheStoredHeadIsRefused()
        {
            Assert.IsFalse(await _service.ChangeAsync(_familyId, DeputyId, null,
            [
                new FamilyMemberChange(DeputyId) { Authority = FamilyAuthority.Head },
                new FamilyMemberChange(HeadId) { Authority = FamilyAuthority.Assistant }
            ]));

            Assert.AreEqual(FamilyAuthority.Head, (await MemberAsync(HeadId)).NotNull().Authority);
        }

        [TestMethod]
        public async Task APlainMemberInvitesNobody()
        {
            await SetAuthorityAsync(DeputyId, FamilyAuthority.Member);

            Assert.AreEqual(FamilyMemberAddition.NotAdded, await _service.AddMemberAsync(_familyId, DeputyId, OutsiderId));

            Assert.IsNull(await MemberAsync(OutsiderId));
        }

        [TestMethod]
        public async Task ANewMemberIsStoredWithTheTimeTheyJoined()
        {
            await _service.AddMemberAsync(_familyId, HeadId, OutsiderId);

            Assert.AreEqual(World.Clock.GetCurrentInstant(), (await MemberAsync(OutsiderId)).NotNull().JoinedAt);
        }

        [TestMethod]
        public async Task DismissingFollowsTheStoredRanks()
        {
            Assert.AreEqual(FamilyMemberAddition.Added, await _service.AddMemberAsync(_familyId, HeadId, OutsiderId));

            Assert.IsFalse(await _service.RemoveMemberAsync(_familyId, OutsiderId, DeputyId));
            Assert.IsFalse(await _service.RemoveMemberAsync(_familyId, DeputyId, HeadId));
            Assert.IsTrue(await _service.RemoveMemberAsync(_familyId, DeputyId, OutsiderId));

            Assert.IsNotNull(await MemberAsync(DeputyId));
            Assert.IsNull(await MemberAsync(OutsiderId));
        }

        [TestMethod]
        public async Task TheHeadCannotLeave()
        {
            Assert.IsFalse(await _service.RemoveMemberAsync(_familyId, HeadId, HeadId));

            Assert.IsNotNull(await MemberAsync(HeadId));
        }

        [TestMethod]
        public async Task ANewMemberJoinsAsAMember()
        {
            Assert.AreEqual(FamilyMemberAddition.Added, await _service.AddMemberAsync(_familyId, HeadId, OutsiderId));

            var stored = (await MemberAsync(OutsiderId)).NotNull();
            Assert.AreEqual(_familyId, stored.FamilyId);
            Assert.AreEqual(FamilyAuthority.Member, stored.Authority);
        }

        [TestMethod]
        public async Task SomeoneAlreadyInAFamilyIsNotAddedToAnother()
        {
            var other = (await _familyDao.TryInsertOrUpdateAsync(new FamilyDto
            {
                Name = "Others", FamilyLevel = 1, MaxSize = 50, FamilyMessage = string.Empty
            })).NotNull();

            await _familyCharacterDao.TryInsertOrUpdateAsync(new FamilyCharacterDto
            {
                FamilyId = other.FamilyId, CharacterId = OutsiderId, Authority = FamilyAuthority.Head, DailyMessage = string.Empty
            }).OrThrowAsync();

            Assert.AreEqual(FamilyMemberAddition.NotAdded, await _service.AddMemberAsync(other.FamilyId, OutsiderId, DeputyId));

            Assert.AreEqual(_familyId, (await MemberAsync(DeputyId)).NotNull().FamilyId);
        }

        [TestMethod]
        public async Task AFullFamilyTakesNobody()
        {
            Assert.AreEqual(FamilyMemberAddition.Added, await _service.AddMemberAsync(_familyId, HeadId, OutsiderId));

            Assert.AreEqual(FamilyMemberAddition.FamilyFull, await _service.AddMemberAsync(_familyId, HeadId, OutsiderId + 1));

            Assert.IsNull(await MemberAsync(OutsiderId + 1));
        }

        [TestMethod]
        public async Task NobodyJoinsAFamilyThatIsGone()
        {
            Assert.AreEqual(FamilyMemberAddition.NotAdded, await _service.AddMemberAsync(_familyId + 1, HeadId, OutsiderId));

            Assert.IsNull(await MemberAsync(OutsiderId));
        }

        [TestMethod]
        public async Task ALeaverIsOnlyRemovedFromTheFamilyTheyWereIn()
        {
            Assert.IsFalse(await _service.RemoveMemberAsync(_familyId + 1, DeputyId, DeputyId));
            Assert.IsNotNull(await MemberAsync(DeputyId));

            Assert.IsTrue(await _service.RemoveMemberAsync(_familyId, DeputyId, DeputyId));
            Assert.IsNull(await MemberAsync(DeputyId));
        }

        [TestMethod]
        public async Task ALeaverWaitsADayBeforeJoiningAgain()
        {
            Assert.IsTrue(await _service.RemoveMemberAsync(_familyId, DeputyId, DeputyId));

            World.Clock.AdvanceHours(23);
            Assert.AreEqual(FamilyMemberAddition.StillWaiting, await _service.AddMemberAsync(_familyId, HeadId, DeputyId));
            Assert.IsNull(await MemberAsync(DeputyId));

            World.Clock.AdvanceHours(1);
            Assert.AreEqual(FamilyMemberAddition.Added, await _service.AddMemberAsync(_familyId, HeadId, DeputyId));
        }

        [TestMethod]
        public async Task EveryLeaveStartsTheWaitAgain()
        {
            Assert.IsTrue(await _service.RemoveMemberAsync(_familyId, DeputyId, DeputyId));
            World.Clock.AdvanceHours(24);
            Assert.AreEqual(FamilyMemberAddition.Added, await _service.AddMemberAsync(_familyId, HeadId, DeputyId));

            Assert.IsTrue(await _service.RemoveMemberAsync(_familyId, DeputyId, DeputyId));

            Assert.AreEqual(FamilyMemberAddition.StillWaiting, await _service.AddMemberAsync(_familyId, HeadId, DeputyId));
        }

        [TestMethod]
        public async Task LeavingDoesNotShortenALongerWait()
        {
            var end = World.Clock.GetCurrentInstant() + Duration.FromDays(3);
            await _familyWaitDao.TryInsertOrUpdateAsync(new FamilyWaitDto { CharacterId = DeputyId, EndsAt = end }).OrThrowAsync();

            Assert.IsTrue(await _service.RemoveMemberAsync(_familyId, DeputyId, DeputyId));

            Assert.AreEqual(end, (await _familyWaitDao.FirstOrDefaultAsync(s => s.CharacterId == DeputyId)).NotNull().EndsAt);
        }

        [TestMethod]
        public async Task ADismissedMemberWaitsADayBeforeJoiningAgain()
        {
            Assert.IsTrue(await _service.RemoveMemberAsync(_familyId, HeadId, DeputyId));

            World.Clock.AdvanceHours(23);
            Assert.AreEqual(FamilyMemberAddition.StillWaiting, await _service.AddMemberAsync(_familyId, HeadId, DeputyId));

            World.Clock.AdvanceHours(1);
            Assert.AreEqual(FamilyMemberAddition.Added, await _service.AddMemberAsync(_familyId, HeadId, DeputyId));
        }

        [TestMethod]
        public async Task SomeoneStillWaitingFoundsNoFamily()
        {
            Assert.IsTrue(await _service.RemoveMemberAsync(_familyId, DeputyId, DeputyId));

            Assert.IsNull(await _service.CreateAsync("Founders", 50, 10, [DeputyId, 12]));

            World.Clock.AdvanceHours(24);
            Assert.IsNotNull(await _service.CreateAsync("Founders", 50, 10, [DeputyId, 12]));
        }

        [TestMethod]
        [DataRow(FamilyAuthority.Manager, FamilyAuthority.Member)]
        [DataRow(FamilyAuthority.Assistant, FamilyAuthority.Assistant)]
        public async Task ASwapNeedsADeputyAndSomeoneWhoIsNone(FamilyAuthority replaced, FamilyAuthority next)
        {
            const long replacedId = 20;
            const long nextId = 21;
            await RemoveDeputyAsync();
            foreach (var (id, authority) in new[] { (replacedId, replaced), (nextId, next) })
            {
                await _familyCharacterDao.TryInsertOrUpdateAsync(new FamilyCharacterDto
                {
                    FamilyId = _familyId, CharacterId = id, Authority = authority, DailyMessage = string.Empty
                }).OrThrowAsync();
            }

            Assert.IsFalse(await _service.ChangeAsync(_familyId, HeadId, null,
            [
                new FamilyMemberChange(replacedId) { Authority = FamilyAuthority.Member },
                new FamilyMemberChange(nextId) { Authority = FamilyAuthority.Assistant }
            ]));

            Assert.AreEqual(replaced, (await MemberAsync(replacedId)).NotNull().Authority);
            Assert.AreEqual(next, (await MemberAsync(nextId)).NotNull().Authority);
        }

        private async Task RemoveDeputyAsync() => Assert.IsTrue(await _service.RemoveMemberAsync(_familyId, HeadId, DeputyId));

        [TestMethod]
        public async Task ADeputyMakesRoomForAnotherInTheSameChange()
        {
            const long secondDeputy = 20;
            const long newDeputy = 21;
            foreach (var (id, authority) in new[] { (secondDeputy, FamilyAuthority.Assistant), (newDeputy, FamilyAuthority.Member) })
            {
                await _familyCharacterDao.TryInsertOrUpdateAsync(new FamilyCharacterDto
                {
                    FamilyId = _familyId, CharacterId = id, Authority = authority, DailyMessage = string.Empty
                }).OrThrowAsync();
            }

            Assert.IsFalse(await _service.ChangeAsync(_familyId, HeadId, null,
                [new FamilyMemberChange(newDeputy) { Authority = FamilyAuthority.Assistant }]));
            Assert.IsTrue(await _service.ChangeAsync(_familyId, HeadId, null,
            [
                new FamilyMemberChange(DeputyId) { Authority = FamilyAuthority.Member },
                new FamilyMemberChange(newDeputy) { Authority = FamilyAuthority.Assistant }
            ]));

            Assert.AreEqual(FamilyAuthority.Member, (await MemberAsync(DeputyId)).NotNull().Authority);
            Assert.AreEqual(FamilyAuthority.Assistant, (await MemberAsync(newDeputy)).NotNull().Authority);
        }

        [TestMethod]
        public async Task DisbandingMakesTheLeadersWaitThreeDaysAndTheOthersOne()
        {
            Assert.AreEqual(FamilyMemberAddition.Added, await _service.AddMemberAsync(_familyId, HeadId, OutsiderId));
            var disbandedAt = World.Clock.GetCurrentInstant();

            Assert.IsTrue(await _service.DisbandAsync(_familyId, HeadId));

            var ends = (await _familyWaitDao.LoadAllAsync()).ToDictionary(s => s.CharacterId, s => s.EndsAt - disbandedAt);
            Assert.AreEqual(Duration.FromDays(3), ends[HeadId]);
            Assert.AreEqual(Duration.FromDays(3), ends[DeputyId]);
            Assert.AreEqual(Duration.FromDays(1), ends[OutsiderId]);
        }

        [TestMethod]
        public async Task AFamilyIsFoundedWithItsHeadAndDeputies()
        {
            var familyId = await _service.CreateAsync("Founders", 50, 10, [11, 12]);

            Assert.IsNotNull(familyId);
            var members = (await _familyCharacterDao.Where(s => s.FamilyId == familyId).ToListAsync()).NotNull().ToList();
            Assert.AreEqual(3, members.Count);
            Assert.AreEqual(FamilyAuthority.Head, members.Single(s => s.CharacterId == 10).Authority);
            Assert.IsTrue(members.Where(s => s.CharacterId != 10).All(s => s.Authority == FamilyAuthority.Assistant));
        }

        [TestMethod]
        public async Task AFamilyNameIsOnlyTakenOnce()
        {
            Assert.IsNull(await _service.CreateAsync("Testers", 50, 10, [11, 12]));

            Assert.IsNull(await MemberAsync(10));
        }

        [TestMethod]
        public async Task AFounderAlreadyInAFamilyStopsTheFounding()
        {
            Assert.IsNull(await _service.CreateAsync("Founders", 50, 10, [DeputyId, 12]));

            Assert.IsNull(await _familyDao.FirstOrDefaultAsync(s => s.Name == "Founders"));
            Assert.AreEqual(_familyId, (await MemberAsync(DeputyId)).NotNull().FamilyId);
        }

        [TestMethod]
        public async Task DisbandingDeletesTheHistoryTheMissionsTheMembersTheWarehouseAndTheFamily()
        {
            await _familyLogDao.TryInsertOrUpdateAsync(new FamilyLogDto { FamilyId = _familyId, FamilyLogType = FamilyLogType.DailyMessage }).OrThrowAsync();
            await _familyQuestProgressDao.TryInsertOrUpdateAsync(new FamilyQuestProgressDto { FamilyId = _familyId, QuestId = 1 }).OrThrowAsync();
            await _familyQuestContributionDao.TryInsertOrUpdateAsync(
                new FamilyQuestContributionDto { FamilyId = _familyId, QuestId = 1, CharacterId = DeputyId }).OrThrowAsync();
            var storedItem = Guid.NewGuid();
            _warehouse.Setup(s => s.GetItemsAsync(null, _familyId, WarehouseType.FamilyWareHouse, null))
                .ReturnsAsync([new WarehouseLink { WarehouseItemId = storedItem, ItemInstance = new ItemInstanceDto() }]);
            _warehouse.Setup(s => s.WithdrawItemAsync(storedItem)).ReturnsAsync(true);

            Assert.IsTrue(await _service.DisbandAsync(_familyId, HeadId));

            Assert.IsNull(await FamilyAsync());
            Assert.IsNull(await MemberAsync(HeadId));
            Assert.IsNull(await MemberAsync(DeputyId));
            Assert.IsNull(await _familyLogDao.FirstOrDefaultAsync(s => s.FamilyId == _familyId));
            Assert.IsNull(await _familyQuestProgressDao.FirstOrDefaultAsync(s => s.FamilyId == _familyId));
            Assert.IsNull(await _familyQuestContributionDao.FirstOrDefaultAsync(s => s.FamilyId == _familyId));
            _warehouse.Verify(s => s.WithdrawItemAsync(storedItem), Times.Once);
        }

        [TestMethod]
        public async Task TheWarehouseIsEmptiedInsideTheDisbandsTransactionAndNotCommittedWhenItFails()
        {
            var steps = new List<string>();
            var transaction = new Mock<IDaoTransaction>();
            transaction.Setup(s => s.CommitAsync()).Callback(() => steps.Add("commit")).Returns(Task.CompletedTask);
            var scope = new Mock<IDaoTransactionScope>();
            scope.Setup(s => s.Begin()).Callback(() => steps.Add("begin")).Returns(transaction.Object);
            World.Inject(scope.Object);
            var storedItem = Guid.NewGuid();
            _warehouse.Setup(s => s.GetItemsAsync(null, _familyId, WarehouseType.FamilyWareHouse, null))
                .ReturnsAsync([new WarehouseLink { WarehouseItemId = storedItem, ItemInstance = new ItemInstanceDto() }]);
            _warehouse.Setup(s => s.WithdrawItemAsync(storedItem)).Callback(() => steps.Add("withdraw")).ReturnsAsync(false);

            Assert.IsFalse(await World.Create<FamilyRecordService>().DisbandAsync(_familyId, HeadId));

            CollectionAssert.AreEqual(new[] { "begin", "withdraw" }, steps);
            Assert.IsNotNull(await FamilyAsync());
        }

        [TestMethod]
        public async Task OnlyTheStoredHeadDisbandsTheFamily()
        {
            Assert.IsFalse(await _service.DisbandAsync(_familyId, DeputyId));
            Assert.IsFalse(await _service.DisbandAsync(_familyId, OutsiderId));

            Assert.IsNotNull(await FamilyAsync());
            Assert.IsNotNull(await MemberAsync(DeputyId));
            _warehouse.Verify(s => s.WithdrawItemAsync(It.IsAny<Guid>()), Times.Never);
        }

        [TestMethod]
        public async Task PassingTheHeadMovesItFromOneMemberToTheOther()
        {
            Assert.IsTrue(await _service.ChangeAsync(_familyId, HeadId, null,
            [
                new FamilyMemberChange(DeputyId) { Authority = FamilyAuthority.Head },
                new FamilyMemberChange(HeadId) { Authority = FamilyAuthority.Assistant }
            ]));

            Assert.AreEqual(FamilyAuthority.Head, (await MemberAsync(DeputyId)).NotNull().Authority);
            Assert.AreEqual(FamilyAuthority.Assistant, (await MemberAsync(HeadId)).NotNull().Authority);
        }

        [TestMethod]
        public async Task AFamilyNeverGetsASecondHead()
        {
            Assert.IsFalse(await _service.ChangeAsync(_familyId, HeadId, null,
                [new FamilyMemberChange(DeputyId) { Authority = FamilyAuthority.Head }]));

            Assert.AreEqual(FamilyAuthority.Assistant, (await MemberAsync(DeputyId)).NotNull().Authority);
        }

        [TestMethod]
        public async Task AFamilyIsNeverLeftWithoutAHead()
        {
            Assert.IsFalse(await _service.ChangeAsync(_familyId, HeadId, null,
                [new FamilyMemberChange(HeadId) { Authority = FamilyAuthority.Member }]));

            Assert.AreEqual(FamilyAuthority.Head, (await MemberAsync(HeadId)).NotNull().Authority);
        }

        [TestMethod]
        public async Task ARankChangeBelowTheHeadPasses()
        {
            Assert.IsTrue(await _service.ChangeAsync(_familyId, HeadId, null,
                [new FamilyMemberChange(DeputyId) { Authority = FamilyAuthority.Manager }]));

            Assert.AreEqual(FamilyAuthority.Manager, (await MemberAsync(DeputyId)).NotNull().Authority);
        }
    }
}
