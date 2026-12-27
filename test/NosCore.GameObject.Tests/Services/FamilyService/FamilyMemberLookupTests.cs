//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Dao;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.FamilyService
{
    [TestClass]
    public class FamilyMemberLookupTests
    {
        private const string Name = "Wanderer";
        private const long MemberId = 41;
        private const long StrangerId = 42;

        private TestWorld World;
        private GameObject.Services.FamilyService.Family _family;
        private CharacterDto? _found;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _family = new GameObject.Services.FamilyService.Family { FamilyId = 5, Members = [new FamilyCharacterDto { CharacterId = MemberId, FamilyId = 5 }] };
        }

        [TestMethod]
        public async Task AMemberIsFoundByNameOverACharacterOfTheSameNameOnAnotherServer()
        {
            await new Spec("A member is found by name, not another server's character with that name")
                .GivenAsync(A_NamedCharacterOnServer_, StrangerId, 2)
                .AndAsync(A_NamedCharacterOnServer_, MemberId, 1)
                .WhenAsync(TheFamilyLooksTheNameUp)
                .Then(TheCharacterFoundShouldBe_, MemberId)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterOutsideTheFamilyIsNotFound()
        {
            await new Spec("A character outside the family is not found by name")
                .GivenAsync(A_NamedCharacterOnServer_, StrangerId, 1)
                .WhenAsync(TheFamilyLooksTheNameUp)
                .Then(NobodyShouldBeFound)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberIsFoundByTheNameTheReadersClientShows()
        {
            await new Spec("A member is found by the name the reader's client shows")
                .GivenAsync(ACharacterNamed_, "Łukasz", MemberId, 1)
                .WhenAsync(TheFamilyLooks_UpFor_, "Lukasz", RegionType.FR)
                .Then(TheCharacterFoundShouldBe_, MemberId)
                .ExecuteAsync();
        }

        private Task A_NamedCharacterOnServer_(long characterId, int serverId) => ACharacterNamed_(Name, characterId, serverId);

        private async Task ACharacterNamed_(string name, long characterId, int serverId = 1)
        {
            var session = await World.CreateSessionAsync();
            await World.CharacterDao.TryInsertOrUpdateAsync(new CharacterDto
            {
                CharacterId = characterId, Name = name, Slot = 3, AccountId = session.Account.AccountId,
                ServerId = (byte)serverId, MapId = 1, State = CharacterState.Active,
            }).OrThrowAsync();
        }

        private Task TheFamilyLooksTheNameUp() => TheFamilyLooks_UpFor_(Name, RegionType.EN);

        private async Task TheFamilyLooks_UpFor_(string name, RegionType reader) =>
            _found = await World.Create<GameObject.Services.FamilyService.FamilyService>().FindMemberAsync(_family, name, reader);

        private void TheCharacterFoundShouldBe_(long characterId) => Assert.AreEqual(characterId, _found?.CharacterId);

        private void NobodyShouldBeFound() => Assert.IsNull(_found);
    }
}
