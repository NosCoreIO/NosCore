//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BroadcastService
{
    [TestClass]
    public class SessionRegistryMapLookupTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Guid MapInstanceId;
        private ClientSession? Found;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            MapInstanceId = World.GetBaseMap(TestWorld.TestMapId).MapInstanceId;
            World.SessionRegistry.UpdateCharacter(Session.Channel?.Id ?? "", Session.Character.CharacterId, MapInstanceId);
        }

        [TestMethod]
        public async Task APlayerOnTheMapIsFoundByCharacterId()
        {
            await new Spec("A player on the map is found by character id")
                .When(LookingUpTheCharacterOnItsMap)
                .Then(TheSessionIsFound)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerOnAnotherMapIsNotFound()
        {
            await new Spec("A player on another map is not found")
                .When(LookingUpTheCharacterOnAnotherMap)
                .Then(NothingIsFound)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnknownCharacterIsNotFound()
        {
            await new Spec("An unknown character is not found")
                .When(LookingUpAnUnknownCharacter)
                .Then(NothingIsFound)
                .ExecuteAsync();
        }

        private void LookingUpTheCharacterOnItsMap() =>
            Found = World.SessionRegistry.GetClientSessionOnMap(MapInstanceId, Session.Character.CharacterId);

        private void LookingUpTheCharacterOnAnotherMap() =>
            Found = World.SessionRegistry.GetClientSessionOnMap(Guid.NewGuid(), Session.Character.CharacterId);

        private void LookingUpAnUnknownCharacter() =>
            Found = World.SessionRegistry.GetClientSessionOnMap(MapInstanceId, Session.Character.CharacterId + 1000);

        private void TheSessionIsFound() => Assert.AreSame(Session, Found);

        private void NothingIsFound() => Assert.IsNull(Found);
    }
}
