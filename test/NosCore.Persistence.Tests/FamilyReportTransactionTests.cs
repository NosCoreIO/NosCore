//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.FamilyExperienceService;
using NosCore.Dao;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.StaticEntities;
using NosCore.Database.Mapping;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Tests.Shared;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Entities = NosCore.Database.Entities;

namespace NosCore.Persistence.Tests
{
    [TestClass]
    public class FamilyReportTransactionTests
    {
        private const int Earned = 600;

        private PostgresDatabase _database;
        private TestWorld World;
        private FamilyProgressionService _service;
        private long _familyId;
        private long _memberId;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _database = await PostgresDatabase.CreateAsync();
            World = await TestWorld.CreateAsync(_database);
            _memberId = (await World.CreateSessionAsync()).Character.CharacterId;
            await using var context = World.DbContextBuilder();
            var family = new Entities.Family { Name = "Testers", FamilyLevel = 1, MaxSize = 50, FamilyMessage = string.Empty };
            context.Add(family);
            await context.SaveChangesAsync();
            _familyId = family.FamilyId;

            _service = new FamilyProgressionService(
                new Dao<Entities.Family, FamilyDto, long>(NullLogger<Dao<Entities.Family, FamilyDto, long>>.Instance,
                    TestLocalizers.DaoLog, World.DbContextBuilder, EntityMapper.Instance),
                new Dao<Entities.FamilyCharacter, FamilyCharacterDto, long>(NullLogger<Dao<Entities.FamilyCharacter, FamilyCharacterDto, long>>.Instance,
                    TestLocalizers.DaoLog, World.DbContextBuilder, EntityMapper.Instance),
                new Dao<Entities.FamilyQuestProgress, FamilyQuestProgressDto, long>(NullLogger<Dao<Entities.FamilyQuestProgress, FamilyQuestProgressDto, long>>.Instance,
                    TestLocalizers.DaoLog, World.DbContextBuilder, EntityMapper.Instance),
                new Dao<Entities.FamilyQuestContribution, FamilyQuestContributionDto, long>(NullLogger<Dao<Entities.FamilyQuestContribution, FamilyQuestContributionDto, long>>.Instance,
                    TestLocalizers.DaoLog, World.DbContextBuilder, EntityMapper.Instance),
                new List<FamilyQuestDto>(), new FamilyExperienceService(), new DaoTransactionScope(World.DbContextBuilder),
                World.Create<IFamilyLogService>(), World.PubSubHub.Object,
                new HandledReportService(new Dao<Entities.HandledReport, HandledReportDto, Guid>(NullLogger<Dao<Entities.HandledReport, HandledReportDto, Guid>>.Instance,
                    TestLocalizers.DaoLog, World.DbContextBuilder, EntityMapper.Instance), World.Clock));
        }

        [TestCleanup]
        public async Task CleanupAsync()
        {
            if (_database is { } database)
            {
                await database.DisposeAsync();
            }
        }

        [TestMethod]
        public async Task AReportThatStoredNothingCountsWhenItIsReadAgain()
        {
            var occurrence = Occurrence.Now(World.Clock);
            Assert.IsNull(await EarnAsync(occurrence));
            await TheCharacterJoinsAsync();

            Assert.IsNotNull(await EarnAsync(occurrence));
            Assert.IsNull(await EarnAsync(occurrence));

            await using var context = World.DbContextBuilder();
            Assert.AreEqual(Earned, (await context.Set<Entities.Family>().SingleAsync(s => s.FamilyId == _familyId)).FamilyExperience);
            Assert.AreEqual(1, await context.Set<Entities.HandledReport>().CountAsync());
        }

        private Task<FamilyExperienceGain?> EarnAsync(Occurrence occurrence) =>
            _service.AddExperienceAsync(_familyId, _memberId, "Tester", Earned, occurrence);

        private async Task TheCharacterJoinsAsync()
        {
            await using var context = World.DbContextBuilder();
            context.Add(new Entities.FamilyCharacter
            {
                FamilyId = _familyId, CharacterId = _memberId, Authority = FamilyAuthority.Head, DailyMessage = string.Empty
            });
            await context.SaveChangesAsync();
        }
    }
}
