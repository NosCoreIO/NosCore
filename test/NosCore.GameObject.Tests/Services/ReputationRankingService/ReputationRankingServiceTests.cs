//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Dao;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core.Encryption;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ReputationRankingService
{
    [TestClass]
    public class ReputationRankingServiceTests
    {
        private TestWorld World;
        private const long SenderId = 1000;
        private const long SenderReputation = 5000;

        private GameObject.Services.ReputationRankingService.ReputationRankingService Service;
        private bool Result;
        private long NextId = 2000;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Service = World.Create<GameObject.Services.ReputationRankingService.ReputationRankingService>();
        }

        [TestMethod]
        public async Task PlayerWithTwoRivalsAheadIsTopThree()
        {
            await new Spec("Player with two rivals ahead is top three")
                .GivenAsync(TwoPlayersHaveMoreReputation)
                .WhenAsync(CheckingTheSenderAsync)
                .Then(SenderShouldBeTopThree)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PlayerWithThreeRivalsAheadIsNotTopThree()
        {
            await new Spec("Player with three rivals ahead is not top three")
                .GivenAsync(ThreePlayersHaveMoreReputation)
                .WhenAsync(CheckingTheSenderAsync)
                .Then(SenderShouldNotBeTopThree)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task StaffAheadDoNotTakePlaces()
        {
            await new Spec("Staff ahead do not take places")
                .GivenAsync(TwoPlayersHaveMoreReputation)
                .AndAsync(AGameMasterHasMoreReputation)
                .WhenAsync(CheckingTheSenderAsync)
                .Then(SenderShouldBeTopThree)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DeletedCharactersDoNotTakePlaces()
        {
            await new Spec("Deleted characters do not take places")
                .GivenAsync(TwoPlayersHaveMoreReputation)
                .AndAsync(ADeletedCharacterHasMoreReputation)
                .WhenAsync(CheckingTheSenderAsync)
                .Then(SenderShouldBeTopThree)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task StaffAreNeverRanked()
        {
            await new Spec("Staff are never ranked")
                .WhenAsync(CheckingAGameMasterAsync)
                .Then(SenderShouldNotBeTopThree)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RepeatedChecksReuseTheRanking()
        {
            await new Spec("Repeated checks reuse the ranking")
                .GivenAsync(TwoPlayersHaveMoreReputation)
                .AndAsync(CheckingTheSenderAsync)
                .AndAsync(AThirdPlayerOvertakesTheSender)
                .WhenAsync(CheckingTheSenderAsync)
                .Then(SenderShouldBeTopThree)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRankingIsRefreshedOnceItsIntervalHasPassed()
        {
            await new Spec("The ranking is refreshed once its interval has passed")
                .GivenAsync(TwoPlayersHaveMoreReputation)
                .AndAsync(CheckingTheSenderAsync)
                .AndAsync(AThirdPlayerOvertakesTheSender)
                .And(TheRefreshIntervalPasses)
                .WhenAsync(CheckingTheSenderAsync)
                .Then(SenderShouldNotBeTopThree)
                .ExecuteAsync();
        }

        private Task AThirdPlayerOvertakesTheSender() =>
            AddCharacterAsync(AuthorityType.User, SenderReputation + 3, CharacterState.Active);

        private void TheRefreshIntervalPasses() =>
            World.Clock.Advance(GameObject.Services.ReputationRankingService.ReputationRankingService.RefreshInterval);

        private async Task TwoPlayersHaveMoreReputation()
        {
            await AddCharacterAsync(AuthorityType.User, SenderReputation + 1, CharacterState.Active);
            await AddCharacterAsync(AuthorityType.User, SenderReputation + 2, CharacterState.Active);
        }

        private async Task ThreePlayersHaveMoreReputation()
        {
            await TwoPlayersHaveMoreReputation();
            await AddCharacterAsync(AuthorityType.User, SenderReputation + 3, CharacterState.Active);
        }

        private Task AGameMasterHasMoreReputation() =>
            AddCharacterAsync(AuthorityType.GameMaster, SenderReputation * 10, CharacterState.Active);

        private Task ADeletedCharacterHasMoreReputation() =>
            AddCharacterAsync(AuthorityType.User, SenderReputation * 10, CharacterState.Inactive);

        private async Task CheckingTheSenderAsync() =>
            Result = await Service.IsTopThreeAsync(SenderId, SenderReputation, AuthorityType.User);

        private async Task CheckingAGameMasterAsync() =>
            Result = await Service.IsTopThreeAsync(SenderId, SenderReputation, AuthorityType.GameMaster);

        private void SenderShouldBeTopThree() => Assert.IsTrue(Result);

        private void SenderShouldNotBeTopThree() => Assert.IsFalse(Result);

        private async Task AddCharacterAsync(AuthorityType authority, long reputation, CharacterState state)
        {
            var id = NextId++;
            await World.AccountDao.TryInsertOrUpdateAsync(new AccountDto
            {
                AccountId = id,
                Name = "RankedAccount" + id,
                Password = new Sha512Hasher().Hash("test"),
                Authority = authority
            }).OrThrowAsync();
            await World.CharacterDao.TryInsertOrUpdateAsync(new CharacterDto
            {
                CharacterId = id,
                AccountId = id,
                Name = "Ranked" + id,
                Slot = 1,
                MapId = 1,
                State = state,
                Reput = reputation,
                ServerId = World.WorldConfiguration.Value.ServerId
            }).OrThrowAsync();
        }
    }
}
