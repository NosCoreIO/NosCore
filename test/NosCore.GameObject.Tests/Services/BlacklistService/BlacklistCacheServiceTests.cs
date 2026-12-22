//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.WebApi;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BlackListService;
using NosCore.Tests.Shared;
using SpecLight;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.BlacklistService
{
    [TestClass]
    public class BlacklistCacheServiceTests
    {
        private const long BlockedId = 4242;
        private const long AbsentId = 9999;

        private TestWorld World;
        private ClientSession Session;
        private BlacklistCacheService BlacklistCache;
        private IReadOnlyList<CharacterRelationStatus> Answer = [];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            World.BlacklistHub.Setup(s => s.GetBlacklistedAsync(It.IsAny<long>()))
                .ReturnsAsync(new List<CharacterRelationStatus> { new() { CharacterId = BlockedId, CharacterName = "Blocked" } });
            BlacklistCache = World.Create<BlacklistCacheService>();
        }

        [TestMethod]
        public async Task AnOnlineCharactersBlacklistIsReadFromTheCharacter()
        {
            await new Spec("An online character's blacklist is read from the character")
                .GivenAsync(TheCharactersBlacklistWasLoaded)
                .WhenAsync(AskingForTheCharactersBlacklist)
                .Then(TheBlockedCharacterIsListed)
                .And(TheMasterWasAsked_Times, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterNotOnlineHereIsAskedFromTheMaster()
        {
            await new Spec("A character not online here is asked from the master")
                .WhenAsync(AskingForAnAbsentCharactersBlacklist)
                .Then(TheBlockedCharacterIsListed)
                .And(TheMasterWasAsked_Times, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOnlineCharacterWhoseBlacklistWasNotLoadedIsAskedFromTheMaster()
        {
            await new Spec("An online character whose blacklist was not loaded is asked from the master")
                .WhenAsync(AskingForTheCharactersBlacklist)
                .Then(TheBlockedCharacterIsListed)
                .And(TheMasterWasAsked_Times, 1)
                .ExecuteAsync();
        }

        private async Task TheCharactersBlacklistWasLoaded() => await BlacklistCache.RefreshAsync(Session.Character);

        private async Task AskingForTheCharactersBlacklist() =>
            Answer = await BlacklistCache.GetBlacklistedAsync(Session.Character.CharacterId);

        private async Task AskingForAnAbsentCharactersBlacklist() => Answer = await BlacklistCache.GetBlacklistedAsync(AbsentId);

        private void TheBlockedCharacterIsListed() => Assert.AreEqual(BlockedId, Answer.Single().CharacterId);

        private void TheMasterWasAsked_Times(int times) =>
            World.BlacklistHub.Verify(s => s.GetBlacklistedAsync(It.IsAny<long>()), Times.Exactly(times));
    }
}
