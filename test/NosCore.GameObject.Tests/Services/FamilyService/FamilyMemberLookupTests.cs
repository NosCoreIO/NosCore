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

        private async Task A_NamedCharacterOnServer_(long characterId, int serverId)
        {
            var session = await World.CreateSessionAsync();
            await World.CharacterDao.TryInsertOrUpdateAsync(new CharacterDto
            {
                CharacterId = characterId, Name = Name, Slot = 3, AccountId = session.Account.AccountId,
                ServerId = (byte)serverId, MapId = 1, State = CharacterState.Active,
            }).OrThrowAsync();
        }

        private async Task TheFamilyLooksTheNameUp() =>
            _found = await World.Create<GameObject.Services.FamilyService.FamilyService>().FindMemberAsync(_family, Name);

        private void TheCharacterFoundShouldBe_(long characterId) => Assert.AreEqual(characterId, _found?.CharacterId);

        private void NobodyShouldBeFound() => Assert.IsNull(_found);
    }
}
