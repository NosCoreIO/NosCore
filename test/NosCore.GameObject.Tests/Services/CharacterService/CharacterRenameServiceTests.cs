//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Dao;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using System.Linq;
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
            Session.ClearPlayerEntity();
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
