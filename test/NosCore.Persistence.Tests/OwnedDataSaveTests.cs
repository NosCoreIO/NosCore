//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.SaveService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Tests.Shared;
using SpecLight;
using Entities = NosCore.Database.Entities;

namespace NosCore.Persistence.Tests
{
    [TestClass]
    public class OwnedDataSaveTests
    {
        private const short PetVNum = 333;
        private const short ForgottenPetVNum = 334;
        private const long Gold = 1000;
        private const long Price = 400;

        private static readonly NpcMonsterDto PetKind = new() { NpcMonsterVNum = PetVNum, Level = 1, MaxHp = 100, MaxMp = 100 };
        private static readonly SkillDto Passive = new() { SkillVNum = 20, SkillType = 0, MinimumAdventurerLevel = 1 };

        private PostgresDatabase _database;
        private TestWorld World;
        private ClientSession Session;
        private long CharacterId;
        private MateService Mates;
        private Mate Pet;
        private bool _refuses;

        [TestInitialize]
        public async Task SetupAsync()
        {
            _database = await PostgresDatabase.CreateAsync();
            World = await TestWorld.CreateAsync(_database);
            Session = await World.CreateSessionAsync();
            CharacterId = Session.Character.CharacterId;
            Session.Character.Gold = Gold;
            await using (var context = _database.CreateContext())
            {
                context.Add(new Entities.NpcMonster { NpcMonsterVNum = PetVNum, Name = "pet" });
                context.Add(new Entities.NpcMonster { NpcMonsterVNum = ForgottenPetVNum, Name = "forgotten" });
                context.Add(new Entities.Skill { SkillVNum = Passive.SkillVNum, Name = "passive" });
                await context.SaveChangesAsync();
            }

            World.Inject<INpcMonsterCatalog>(new NpcMonsterCatalog([PetKind]));
            World.Inject(new List<SkillDto> { Passive });
            World.Inject<ISkillCatalog>(new SkillCatalog([Passive]));
            Mates = World.Create<MateService>();
            var last = new Mock<ICharacterPart>();
            last.Setup(p => p.Order).Returns(int.MaxValue);
            last.Setup(p => p.SaveAsync(It.IsAny<PlayerComponentBundle>()))
                .Returns(() => _refuses ? Task.FromException(new CharacterSaveException("Last write")) : Task.CompletedTask);
            World.Inject<IEnumerable<ICharacterPart>>([new SkillPart(World.Create<SkillService>()), new MatePart(Mates), last.Object]);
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
        public async Task ANewPetIsStoredOnce()
        {
            await new Spec("A new pet is stored by the save, and later saves update the same row")
                .Given(TheCharacterGetsAPet)
                .AndAsync(TheCharacterIsSaved)
                .WhenAsync(TheCharacterIsSaved)
                .ThenAsync(ThePetIsStored)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APetWhoseFirstSaveIsRefusedIsStoredByTheNext()
        {
            await new Spec("A new pet whose save is refused is stored by the next one")
                .Given(TheCharacterGetsAPet)
                .AndAsync(TheSaveIsRefused)
                .WhenAsync(TheCharacterIsSaved)
                .ThenAsync(ThePetIsStored)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AReleasedPetStaysStoredUntilASaveGoesThrough()
        {
            await new Spec("A pet that left is still stored when the save is refused, so what it was traded for never exists beside it")
                .Given(TheCharacterGetsAPet)
                .AndAsync(TheCharacterIsSaved)
                .AndAsync(ThePetIsReleased)
                .WhenAsync(TheSaveIsRefused)
                .ThenAsync(ThePetIsStored)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AReleasedPetIsDroppedByTheSave()
        {
            await new Spec("The save drops a pet that left")
                .Given(TheCharacterGetsAPet)
                .AndAsync(TheCharacterIsSaved)
                .AndAsync(ThePetIsReleased)
                .WhenAsync(TheCharacterIsSaved)
                .ThenAsync(NoPetIsStored)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APetOfAnUnknownMonsterIsKept()
        {
            await new Spec("A stored pet whose monster the server does not know is not loaded, and the save keeps it")
                .GivenAsync(APetOfAnUnknownMonsterIsStored)
                .WhenAsync(TheCharacterIsSaved)
                .ThenAsync(TheUnknownPetIsStillStored)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PetsStoredTogetherKeepTheirPlaces()
        {
            await new Spec("Pets that joined since the last save are stored in the order of their places, which loading gives out again")
                .Given(TheCharacterGetsPetsUntilTheirIdsAreOutOfOrder)
                .WhenAsync(TheCharacterIsSaved)
                .ThenAsync(ThePetsAreLoadedInTheirPlaces)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillIsStoredWithTheGoldItCost()
        {
            await new Spec("A learnt skill and its price are stored by the same save")
                .GivenAsync(TheCharacterIsSaved)
                .And(TheCharacterBuysASkill)
                .WhenAsync(TheCharacterIsSaved)
                .ThenAsync(TheStoredGoldIs_, Gold - Price)
                .AndAsync(TheSkillIsStored_Times, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillOfARefusedSaveIsNotStored()
        {
            await new Spec("When the save is refused, neither the skill nor its price is stored")
                .GivenAsync(TheCharacterIsSaved)
                .And(TheCharacterBuysASkill)
                .WhenAsync(TheSaveIsRefused)
                .ThenAsync(TheStoredGoldIs_, Gold)
                .AndAsync(TheSkillIsStored_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AForgottenSkillIsDroppedByTheSave()
        {
            await new Spec("The save drops a skill the character forgot")
                .Given(TheCharacterBuysASkill)
                .AndAsync(TheCharacterIsSaved)
                .And(TheSkillIsForgotten)
                .WhenAsync(TheCharacterIsSaved)
                .ThenAsync(TheSkillIsStored_Times, 0)
                .ExecuteAsync();
        }

        private void TheCharacterGetsAPet()
        {
            Pet = Mates.Adopt(new MateDto { CharacterId = CharacterId, VNum = PetVNum, MateType = MateType.Pet, Level = 1 }, PetKind, [], Session.Character.Inventory);
            Session.Character.Mates[Pet.MateTransportId] = Pet;
        }

        private void TheCharacterGetsPetsUntilTheirIdsAreOutOfOrder()
        {
            for (byte level = 20; level > 0; level--)
            {
                var pet = Mates.Adopt(new MateDto { CharacterId = CharacterId, VNum = PetVNum, MateType = MateType.Pet, Level = level }, PetKind,
                    Session.Character.Mates.Values, Session.Character.Inventory);
                pet.MateTransportId = level;
                Session.Character.Mates[level] = pet;
            }
        }

        private async Task ThePetsAreLoadedInTheirPlaces() =>
            CollectionAssert.AreEqual(Session.Character.Mates.Values.OrderBy(m => m.PetSlot).Select(m => m.Level).ToList(),
                (await Mates.LoadAsync(CharacterId, Session.Character.Inventory)).OrderBy(m => m.PetSlot).Select(m => m.Level).ToList());

        private async Task ThePetIsReleased() => Assert.IsTrue(await Mates.ReleaseAsync(Session.Character, Pet));

        private async Task APetOfAnUnknownMonsterIsStored() =>
            Assert.IsNotNull(await World.MateDao.TryInsertOrUpdateAsync(
                new MateDto { CharacterId = CharacterId, VNum = ForgottenPetVNum, MateType = MateType.Pet, Level = 1 }));

        private void TheCharacterBuysASkill()
        {
            Session.Character.Gold -= Price;
            Session.Character.Skills[Passive.SkillVNum] = new CharacterSkill
            {
                Id = Guid.NewGuid(), CharacterId = CharacterId, SkillVNum = Passive.SkillVNum, Skill = Passive
            };
        }

        private void TheSkillIsForgotten() => Session.Character.Skills.TryRemove(Passive.SkillVNum, out _);

        private async Task TheCharacterIsSaved()
        {
            _refuses = false;
            Assert.IsTrue(await World.Create<SaveService>().SaveAsync(Session));
        }

        private async Task TheSaveIsRefused()
        {
            _refuses = true;
            Assert.IsFalse(await World.Create<SaveService>().SaveAsync(Session));
        }

        private async Task ThePetIsStored()
        {
            await using var context = _database.CreateContext();
            Assert.AreEqual(Pet.MateId, (await context.Set<Entities.Mate>().SingleAsync(m => m.CharacterId == CharacterId)).MateId);
        }

        private async Task NoPetIsStored()
        {
            await using var context = _database.CreateContext();
            Assert.IsFalse(await context.Set<Entities.Mate>().AnyAsync(m => m.CharacterId == CharacterId));
        }

        private async Task TheUnknownPetIsStillStored()
        {
            await using var context = _database.CreateContext();
            Assert.AreEqual(ForgottenPetVNum, (await context.Set<Entities.Mate>().SingleAsync(m => m.CharacterId == CharacterId)).VNum);
        }

        private async Task TheStoredGoldIs_(long gold)
        {
            await using var context = _database.CreateContext();
            Assert.AreEqual(gold, (await context.Set<Entities.Character>().SingleAsync(c => c.CharacterId == CharacterId)).Gold);
        }

        private async Task TheSkillIsStored_Times(int times)
        {
            await using var context = _database.CreateContext();
            Assert.AreEqual(times, await context.Set<Entities.CharacterSkill>().CountAsync(s => s.CharacterId == CharacterId));
        }
    }
}
