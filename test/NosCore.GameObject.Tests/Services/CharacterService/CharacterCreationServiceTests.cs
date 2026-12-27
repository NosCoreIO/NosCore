//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core.Configuration;
using NosCore.Core.Services.IdService;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Data.Enumerations.Character;
using NodaTime;
using NosCore.GameObject.Map;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.Networking.SessionGroup;
using NosCore.GameObject.Services.CharacterService;
using NosCore.Shared.Enumerations;
using NosCore.Packets.ClientPackets.Drops;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Data.StaticEntities;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Tests.Services.CharacterService
{
    [TestClass]
    public class CharacterCreationServiceTests
    {
        private TestWorld World;
        private CharacterCreationService Service;
        private ClientSession Session;
        private const string TestCharacterName = "TestCharacter";

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.UseReal<IRespawnService, RespawnService>();
            Service = World.Create<CharacterCreationService>();
            Session = await World.CreateSessionAsync();
            Session = World.SignInAgain(Session);
        }

        [TestMethod]
        public async Task CreatingCharacterWhenInGameShouldFail()
        {
            await new Spec("Creating character when in game should fail")
                .GivenAsync(CharacterIsInGame)
                .WhenAsync(CreatingCharacterFromTheSession)
                .ThenAsync(CharacterShouldNotExist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CreatingCharacterShouldSucceed()
        {
            await new Spec("Creating character should succeed")
                .WhenAsync(CreatingCharacter)
                .ThenAsync(CharacterShouldExist)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(HairStyleType.HairStyleC, HairColorType.DarkPurple)]
        [DataRow(HairStyleType.FrenchBraid, HairColorType.DarkPurple)]
        [DataRow(HairStyleType.HairStyleA, HairColorType.LightYellow)]
        public async Task HairThatTheCreationScreenDoesNotOfferIsRefused(HairStyleType style, HairColorType color)
        {
            await new Spec("A hairstyle or a colour that is bought with an item cannot be taken for free on the creation screen")
                .WhenAsync(CreatingCharacterWithHair__, style, color)
                .ThenAsync(CharacterShouldNotExist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastHairOfTheCreationScreenIsAccepted()
        {
            await new Spec("The second hairstyle and the tenth colour are on the creation screen")
                .WhenAsync(CreatingCharacterWithHair__, HairStyleType.HairStyleB, HairColorType.PinkRed)
                .ThenAsync(CharacterShouldExist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACreatedCharacterBelongsToTheWorldsServer()
        {
            await new Spec("A character created on a world with ServerId 1 is stored on server 1, where the character list looks")
                .Given(TheWorldIsServer_, (byte)1)
                .WhenAsync(CreatingCharacter)
                .ThenAsync(CharacterShouldBeOnServer_, (byte)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANewCharacterStartsAtTheActOneDefaultRespawn()
        {
            await new Spec("A new character starts within a few cells of the Act 1 default respawn point")
                .Given(TheActOneDefaultRespawnIs_At_, (short)145, (short)50, (short)60)
                .WhenAsync(CreatingCharacter)
                .ThenAsync(CharacterShouldStartOn_Around_, (short)145, (short)50, (short)60)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANewCharactersMatesReviveAfterDeath()
        {
            await new Spec("A new character starts with mate revival, the mouse aim lock and quick get up on")
                .WhenAsync(CreatingCharacter)
                .ThenAsync(OnlyTheFourStartingOptionsShouldBeOn)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CreatingCharacterWithInvalidNameShouldFail()
        {
            await new Spec("Creating character with invalid name should fail")
                .WhenAsync(CreatingCharacterWithInvalidName)
                .ThenAsync(CharacterWithInvalidNameShouldNotExist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CreatingCharacterWithExistingNameShouldFail()
        {
            await new Spec("Creating character with existing name should fail")
                .WhenAsync(CreatingCharacterWithExistingName)
                .ThenAsync(OnlyOneCharacterWithNameShouldExistAsync)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASlotFreedLessThanSevenDaysAgoRefusesANewCharacter()
        {
            await new Spec("A slot freed less than seven days ago refuses a new character")
                .GivenAsync(ACharacterOfTheSlotWasDeletedHoursAgoAsync, 24)
                .WhenAsync(CreatingCharacter)
                .ThenAsync(CharacterShouldNotExist)
                .And(TheHoursLeftAreTold_, 144)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASlotCanBeUsedAgainAfterSevenDays()
        {
            await new Spec("A slot can be used again after seven days")
                .GivenAsync(ACharacterOfTheSlotWasDeletedHoursAgoAsync, 168)
                .WhenAsync(CreatingCharacter)
                .ThenAsync(CharacterShouldExist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterDeletedBeforeTheDateWasKeptDoesNotCloseItsSlot()
        {
            await new Spec("A character deleted before the date was kept does not close its slot")
                .GivenAsync(ACharacterOfTheSlotWasDeletedAtAnUnknownTime)
                .WhenAsync(CreatingCharacter)
                .ThenAsync(CharacterShouldExist)
                .ExecuteAsync();
        }

        private Task ACharacterOfTheSlotWasDeletedHoursAgoAsync(int hours) =>
            ACharacterOfTheSlotWasDeletedAsync(World.Clock.GetCurrentInstant() - Duration.FromHours(hours));

        private Task ACharacterOfTheSlotWasDeletedAtAnUnknownTime() => ACharacterOfTheSlotWasDeletedAsync(null);

        private async Task ACharacterOfTheSlotWasDeletedAsync(Instant? deletedAt)
        {
            var accountId = Session.Account.AccountId;
            var other = await World.CharacterDao.FirstOrDefaultAsync(s => s.AccountId == accountId)
                ?? throw new InvalidOperationException();
            await World.CharacterDao.TryInsertOrUpdateAsync(new CharacterDto
            {
                Name = "Deleted",
                AccountId = accountId,
                ServerId = other.ServerId,
                MapId = other.MapId,
                Slot = 0,
                State = CharacterState.Inactive,
                DeletedAt = deletedAt
            }).OrThrowAsync();
        }

        private void TheHoursLeftAreTold_(int hours)
        {
            PacketAssert.AreEqual(I18NPackets.Infoi(Game18NConstString.CharacterSlotLockedAfterDeletion, 4, hours),
                Session.LastPackets.OfType<InfoiPacket>().Single());
        }

        [TestMethod]
        public async Task CreatingCharacterInNonEmptySlotShouldFail()
        {
            await new Spec("Creating character in non empty slot should fail")
                .WhenAsync(CreatingCharacterInSlot_, 1)
                .ThenAsync(OnlyOneCharacterInSlot_ShouldExistAsync, 1)
                .ExecuteAsync();
        }

        private async Task CharacterIsInGame()
        {
            Session = await World.CreateSessionAsync();
        }

        private async Task CreatingCharacterFromTheSession()
        {
            await Service.CreateAsync(Session, Request(TestCharacterName));
        }

        [TestMethod]
        public async Task ACreatedCharacterStartsTheMasterArenaSeasonAlreadyReset()
        {
            await new Spec("A created character records the current time as its last Arena of Masters reset")
                .WhenAsync(CreatingCharacter)
                .ThenAsync(TheCharacterWasLastResetNow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACreatedCharacterHasItsSkillsAndQuickSlots()
        {
            await new Spec("A created character has its skills and quick slots")
                .WhenAsync(CreatingCharacter)
                .ThenAsync(TheCharacterHasItsSkillsAndQuickSlots)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterWhoseStarterItemDoesNotExistIsNotCreated()
        {
            await new Spec("A character whose starter item does not exist is not created")
                .Given(AStarterItemDoesNotExist)
                .WhenAsync(CreatingCharacter)
                .ThenAsync(CharacterShouldNotExist)
                .And(ThePlayerIsToldTheCreationFailed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterWhoseStarterItemsDoNotFitIsNotCreated()
        {
            await new Spec("A character whose starter items do not fit is not created")
                .Given(TwoStarterItemsShareAnEquipmentSlot)
                .WhenAsync(CreatingCharacter)
                .ThenAsync(CharacterShouldNotExist)
                .And(ThePlayerIsToldTheCreationFailed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePlayerIsToldWhenTheCreationIsNotCommitted()
        {
            await new Spec("The player is told when the creation is not committed")
                .Given(TheDatabaseRefusesToCommit)
                .WhenAsync(CreatingCharacter)
                .Then(ThePlayerIsToldTheCreationFailed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANameTakenOnAnotherChannelDuringTheWriteIsReportedAsTaken()
        {
            await new Spec("A creation that loses the name to another channel says the name is taken")
                .Given(AnotherChannelTakesTheNameWhileTheCharacterIsWritten)
                .WhenAsync(CreatingCharacter)
                .Then(ThePlayerIsToldThe_, Game18NConstString.CharacterNameAlreadyTaken)
                .ExecuteAsync();
        }

        private void AnotherChannelTakesTheNameWhileTheCharacterIsWritten()
        {
            var store = World.CharacterDao;
            var dao = World.Freeze<Mock<IDao<CharacterDto, long>>>();
            dao.Setup(s => s.FirstOrDefaultAsync(It.IsAny<Expression<Func<CharacterDto, bool>>>()))
                .Returns((Expression<Func<CharacterDto, bool>> predicate) => store.FirstOrDefaultAsync(predicate));
            dao.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<CharacterDto>()))
                .Returns(async (CharacterDto _) =>
                {
                    var rival = CharacterMapping.Save((await World.CreateSessionAsync()).Character);
                    rival.Name = TestCharacterName;
                    await store.TryInsertOrUpdateAsync(rival).OrThrowAsync();
                    return null;
                });
            Service = World.Create<CharacterCreationService>();
        }

        private void ThePlayerIsToldThe_(Game18NConstString expected) =>
            Assert.AreEqual(expected, Session.LastPackets.OfType<InfoiPacket>().Single().Message);

        private void TwoStarterItemsShareAnEquipmentSlot()
        {
            World.WorldConfiguration.Value.BasicEquipments["Adventurer"] = new Dictionary<StarterOrigin, List<BasicEquipment>>
            {
                [StarterOrigin.CreateAndUpgrade] =
                [
                    new BasicEquipment { VNum = 1, Amount = 1, NoscorePocketType = NoscorePocketType.Wear },
                    new BasicEquipment { VNum = 1, Amount = 1, NoscorePocketType = NoscorePocketType.Wear }
                ]
            };
        }

        private sealed class CommitRefused : DbException;

        private void TheDatabaseRefusesToCommit()
        {
            var transaction = new Mock<IDaoTransaction>();
            // The in-memory store has no rollback, so the refused commit takes the written character back itself.
            transaction.Setup(t => t.CommitAsync()).Returns(async () =>
            {
                var written = (await World.CharacterDao.FirstOrDefaultAsync(s => s.Name == TestCharacterName)).NotNull();
                await World.CharacterDao.TryDeleteAsync(written.CharacterId).OrThrowAsync();
                throw new CommitRefused();
            });
            var scope = new Mock<IDaoTransactionScope>();
            scope.Setup(s => s.Begin()).Returns(transaction.Object);
            World.Inject(scope.Object);
            Service = World.Create<CharacterCreationService>();
        }

        private void AStarterItemDoesNotExist()
        {
            World.WorldConfiguration.Value.BasicEquipments["Adventurer"] = new Dictionary<StarterOrigin, List<BasicEquipment>>
            {
                [StarterOrigin.CreateAndUpgrade] = [new BasicEquipment { VNum = 31999, Amount = 1 }]
            };
        }

        private async Task TheCharacterWasLastResetNow()
        {
            var character = (await World.CharacterDao.FirstOrDefaultAsync(s => s.Name == TestCharacterName)).NotNull();
            Assert.AreEqual(World.Clock.GetCurrentInstant(), character.MasterArenaResetAt);
        }

        private async Task TheCharacterHasItsSkillsAndQuickSlots()
        {
            var character = (await World.CharacterDao.FirstOrDefaultAsync(s => s.Name == TestCharacterName)).NotNull();
            var skills = (await World.CharacterSkillDao.Where(s => s.CharacterId == character.CharacterId).ToListAsync()).NotNull();
            CollectionAssert.AreEqual(new short[] { 200, 201, 209 }, skills.Select(s => s.SkillVNum).OrderBy(s => s).ToArray());
            Assert.IsTrue(skills.All(s => s.IsStarterSkill));
            Assert.AreEqual(4, (await World.QuicklistEntryDao.Where(s => s.CharacterId == character.CharacterId).ToListAsync()).NotNull().Count());
        }

        private void ThePlayerIsToldTheCreationFailed()
        {
            var told = Session.LastPackets.OfType<InfoiPacket>().Single();
            Assert.AreEqual(Game18NConstString.CreationFailed, told.Message);
        }

        private async Task CreatingCharacter()
        {
            await Service.CreateAsync(Session, Request(TestCharacterName));
        }

        private Task CreatingCharacterWithHair__(HairStyleType style, HairColorType color) =>
            Service.CreateAsync(Session, Request(TestCharacterName) with { HairStyle = style, HairColor = color });

        private async Task CreatingCharacterWithInvalidName()
        {
            await Service.CreateAsync(Session, Request("Test Character"));
        }

        private async Task CreatingCharacterWithExistingName()
        {
            await Service.CreateAsync(Session, Request("TestExistingCharacter"));
        }

        private async Task CreatingCharacterInSlot_(int value)
        {
            await Service.CreateAsync(Session, Request(TestCharacterName, (byte)value));
        }

        private static CharacterCreationRequest Request(string name, byte slot = 0) =>
            new(name, slot, CharacterClassType.Adventurer, default, default, default);

        private async Task CharacterShouldNotExist()
        {
            Assert.IsNull(await World.CharacterDao.FirstOrDefaultAsync(s => s.Name == TestCharacterName));
        }

        private void TheWorldIsServer_(byte serverId) => World.WorldConfiguration.Value.ServerId = serverId;

        private void TheActOneDefaultRespawnIs_At_(short mapId, short x, short y)
        {
            World.Inject(new List<RespawnMapTypeDto>
            {
                new() { RespawnMapTypeId = RespawnType.DefaultAct1, MapId = mapId, DefaultX = x, DefaultY = y },
            });
            Service = World.Create<CharacterCreationService>();
        }

        private async Task CharacterShouldStartOn_Around_(short mapId, short x, short y)
        {
            var character = (await World.CharacterDao.FirstOrDefaultAsync(s => s.Name == TestCharacterName)).NotNull();
            Assert.AreEqual(mapId, character.MapId);
            Assert.IsTrue(Math.Abs(character.MapX - x) <= 3 && Math.Abs(character.MapY - y) <= 3);
        }

        private async Task OnlyTheFourStartingOptionsShouldBeOn()
        {
            var character = (await World.CharacterDao.FirstOrDefaultAsync(s => s.Name == TestCharacterName)).NotNull();
            Assert.IsTrue(character is { PetAutoRelive: true, PartnerAutoRelive: true, MouseAimLock: true, QuickGetUp: true });
            Assert.IsFalse(character.GroupSharing || character.ExchangeBlocked || character.WhisperBlocked || character.HpBlocked);
        }

        private async Task CharacterShouldBeOnServer_(byte serverId)
        {
            var character = (await World.CharacterDao.FirstOrDefaultAsync(s => s.Name == TestCharacterName)).NotNull();
            Assert.AreEqual(serverId, character.ServerId);
        }

        private async Task CharacterShouldExist()
        {
            Assert.IsNotNull(await World.CharacterDao.FirstOrDefaultAsync(s => s.Name == TestCharacterName));
        }

        private async Task CharacterWithInvalidNameShouldNotExist()
        {
            Assert.IsNull(await World.CharacterDao.FirstOrDefaultAsync(s => s.Name == "Test Character"));
        }

        private async Task OnlyOneCharacterWithNameShouldExistAsync()
        {
            Assert.IsFalse((await World.CharacterDao.Where(s => s.Name == "TestExistingCharacter").ToListAsync()).NotNull().Skip(1).Any());
        }

        private async Task OnlyOneCharacterInSlot_ShouldExistAsync(int value)
        {
            Assert.IsFalse((await World.CharacterDao.Where(s => s.Slot == value).ToListAsync()).NotNull().Skip(1).Any());
        }
    }
}
