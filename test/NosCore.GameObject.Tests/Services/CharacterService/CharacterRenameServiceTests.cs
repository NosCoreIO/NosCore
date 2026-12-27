//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.CharacterService
{
    [TestClass]
    public class CharacterRenameServiceTests
    {
        private TestWorld World;
        private CharacterRenameService Service;
        private ClientSession Session;
        private Data.Dto.CharacterDto ExistingCharacter;
        private const string NewCharacterName = "TestCharacter2";

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Service = World.Create<CharacterRenameService>();
            Session = await World.CreateSessionAsync();
            ExistingCharacter = CharacterMapping.Save(Session.Character);
            ExistingCharacter.ShouldRename = true;
            await World.CharacterDao.TryInsertOrUpdateAsync(ExistingCharacter).OrThrowAsync();
            Session = World.SignInAgain(Session);
        }

        [TestMethod]
        public async Task RenamingCharacterWhenInGameShouldFail()
        {
            await new Spec("Renaming character when in game should fail")
                .GivenAsync(CharacterIsInGame)
                .WhenAsync(RenamingCharacter)
                .ThenAsync(CharacterShouldNotBeRenamed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RenamingCharacterShouldSucceed()
        {
            await new Spec("Renaming character should succeed")
                .WhenAsync(RenamingCharacter)
                .ThenAsync(CharacterShouldBeRenamed)
                .AndAsync(ShouldRenameFlagShouldBeCleared)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RenamingUnflaggedCharacterShouldFail()
        {
            await new Spec("Renaming unflagged character should fail")
                .GivenAsync(CharacterIsNotFlaggedForRename)
                .WhenAsync(RenamingCharacter)
                .ThenAsync(CharacterShouldNotBeRenamed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RenamingNonExistentCharacterShouldFail()
        {
            await new Spec("Renaming non existent character should fail")
                .WhenAsync(RenamingCharacterInWrongSlot)
                .ThenAsync(CharacterShouldNotBeRenamed)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow("Łukasz")]
        [DataRow("Příliš")]
        [DataRow("Işığ")]
        [DataRow("Éloïse")]
        public async Task ANameMayUseTheLettersOfEveryClientLanguage(string name)
        {
            await new Spec("A name may use the letters of every client language")
                .WhenAsync(RenamingCharacterTo_, name)
                .ThenAsync(TheCharacterShouldBeNamed_, name)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RenamingToAnInvalidNameShouldFail()
        {
            await new Spec("Renaming to a name with a space is refused as invalid")
                .WhenAsync(RenamingCharacterTo_, "Test Character")
                .Then(ShouldBeToldThat_, Game18NConstString.NameIsInvalid)
                .AndAsync(ShouldStillBeFlaggedForRename)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RenamingToATakenNameShouldFail()
        {
            await new Spec("Renaming to the name of another active character is refused")
                .GivenAsync(AnotherCharacterIsActive)
                .WhenAsync(RenamingToTheOtherCharactersName)
                .Then(ShouldBeToldThat_, Game18NConstString.CharacterNameAlreadyTaken)
                .AndAsync(ShouldStillBeFlaggedForRename)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANameTakenOnAnotherServerIsFree()
        {
            await new Spec("Renaming to the name of a character on another server succeeds")
                .GivenAsync(ACharacterOnServer_IsNamedTheNewName, (byte)1)
                .WhenAsync(RenamingCharacter)
                .ThenAsync(CharacterShouldBeRenamed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANameTakenOnAnotherChannelDuringTheWriteIsReportedAsTaken()
        {
            await new Spec("A rename that loses the name to another channel says the name is taken")
                .Given(AnotherChannelTakesTheNameWhileTheRenameIsWritten)
                .WhenAsync(RenamingCharacter)
                .Then(ShouldBeToldThat_, Game18NConstString.CharacterNameAlreadyTaken)
                .AndAsync(ShouldStillBeFlaggedForRename)
                .ExecuteAsync();
        }

        private void AnotherChannelTakesTheNameWhileTheRenameIsWritten()
        {
            var store = World.CharacterDao;
            var dao = World.Freeze<Mock<IDao<CharacterDto, long>>>();
            dao.Setup(s => s.FirstOrDefaultAsync(It.IsAny<Expression<Func<CharacterDto, bool>>>()))
                .Returns((Expression<Func<CharacterDto, bool>> predicate) => store.FirstOrDefaultAsync(predicate));
            dao.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<CharacterDto>()))
                .Returns(async (CharacterDto _) =>
                {
                    var rival = CharacterMapping.Save((await World.CreateSessionAsync()).Character);
                    rival.Name = NewCharacterName;
                    await store.TryInsertOrUpdateAsync(rival).OrThrowAsync();
                    return null;
                });
            Service = World.Create<CharacterRenameService>();
        }

        [TestMethod]
        public async Task TheDaysFamilyLimitsFollowTheNewName()
        {
            await new Spec("What a member took from the family warehouse today still counts after a new name")
                .Given(TheCharacterTookFromTheFamilyWarehouse)
                .WhenAsync(RenamingCharacter)
                .Then(TheRemovalIsFiledUnderTheNewName)
                .ExecuteAsync();
        }

        private const long FamilyId = 7;
        private FamilyLogDto Removal = new();
        private readonly List<FamilyLogDto> SavedLogs = [];

        private void TheCharacterTookFromTheFamilyWarehouse()
        {
            Removal = new FamilyLogDto
            {
                FamilyLogId = 1, FamilyId = FamilyId, FamilyLogType = Data.Enumerations.Family.FamilyLogType.WareHouseRemoved,
                FirstArgument = ExistingCharacter.Name, Timestamp = World.Clock.GetCurrentInstant()
            };
            var logs = DaoMock.Create<FamilyLogDto, long>();
            logs.Setup(s => s.TryInsertOrUpdateAsync(It.IsAny<IEnumerable<FamilyLogDto>>()))
                .Callback((IEnumerable<FamilyLogDto> saved) => SavedLogs.AddRange(saved)).ReturnsAsync(true);
            logs.Setup(s => s.Where(It.IsAny<Expression<Func<FamilyLogDto, bool>>>()))
                .Returns((Expression<Func<FamilyLogDto, bool>> p) => new[] { Removal }.Where(p.Compile()).ToList().AsAsyncQueryable());
            var members = DaoMock.Create<FamilyCharacterDto, long>();
            members.Setup(s => s.FirstOrDefaultAsync(It.IsAny<Expression<Func<FamilyCharacterDto, bool>>>()))
                .ReturnsAsync(new FamilyCharacterDto { FamilyId = FamilyId, CharacterId = ExistingCharacter.CharacterId });
            World.Inject(logs.Object);
            World.Inject(members.Object);
            World.UseReal<IFamilyLogService, FamilyLogService>();
            Service = World.Create<CharacterRenameService>();
        }

        private void TheRemovalIsFiledUnderTheNewName() => Assert.AreEqual(NewCharacterName, SavedLogs.Single().FirstArgument);

        private async Task ACharacterOnServer_IsNamedTheNewName(byte serverId)
        {
            var other = CharacterMapping.Save((await World.CreateSessionAsync()).Character);
            other.ServerId = serverId;
            other.Name = NewCharacterName;
            await World.CharacterDao.TryInsertOrUpdateAsync(other).OrThrowAsync();
        }

        private string OtherCharacterName = string.Empty;

        private async Task AnotherCharacterIsActive()
        {
            OtherCharacterName = (await World.CreateSessionAsync()).Character.Name;
        }

        private Task RenamingToTheOtherCharactersName() => RenamingCharacterTo_(OtherCharacterName);

        private async Task CharacterIsInGame()
        {
            Session = await World.CreateSessionAsync();
        }

        private async Task CharacterIsNotFlaggedForRename()
        {
            ExistingCharacter.ShouldRename = false;
            await World.CharacterDao.TryInsertOrUpdateAsync(ExistingCharacter).OrThrowAsync();
        }

        private Task RenamingCharacter() => RenamingCharacterTo_(NewCharacterName);

        private Task RenamingCharacterTo_(string name) => Service.RenameAsync(Session, 1, name);

        private async Task TheCharacterShouldBeNamed_(string name) =>
            Assert.IsNotNull(await World.CharacterDao.FirstOrDefaultAsync(s => s.Name == name));

        private Task RenamingCharacterInWrongSlot() => Service.RenameAsync(Session, 2, NewCharacterName);

        private void ShouldBeToldThat_(Game18NConstString expected) =>
            Assert.AreEqual(expected, Session.LastPackets.OfType<InfoiPacket>().Single().Message);

        private async Task ShouldStillBeFlaggedForRename()
        {
            var character = (await World.CharacterDao.FirstOrDefaultAsync(s => s.CharacterId == ExistingCharacter.CharacterId)).NotNull();
            Assert.IsTrue(character.ShouldRename);
        }

        private async Task CharacterShouldNotBeRenamed()
        {
            Assert.IsNull(await World.CharacterDao.FirstOrDefaultAsync(s => s.Name == NewCharacterName));
        }

        private async Task CharacterShouldBeRenamed()
        {
            var character = await World.CharacterDao.FirstOrDefaultAsync(s => s.CharacterId == ExistingCharacter.CharacterId);
            Assert.AreEqual(NewCharacterName, character.NotNull().Name);
        }

        private async Task ShouldRenameFlagShouldBeCleared()
        {
            var character = (await World.CharacterDao.FirstOrDefaultAsync(s => s.Name == NewCharacterName)).NotNull();
            Assert.IsFalse(character.ShouldRename);
        }
    }
}
