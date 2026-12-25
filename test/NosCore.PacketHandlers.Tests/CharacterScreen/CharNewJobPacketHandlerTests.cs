//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Data.Enumerations.Character;
using NodaTime;
using NosCore.Dao;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.PacketHandlers.CharacterScreen;
using NosCore.Packets.ClientPackets.CharacterSelectionScreen;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using SpecLight;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.CharacterScreen
{
    [TestClass]
    public class CharNewJobPacketHandlerTests
    {
        private TestWorld World;
        private CharNewJobPacketHandler CharNewJobPacketHandler;
        private ClientSession Session;
        private CharacterDto ExistingCharacter;
        private const string TestCharacterName = "TestCharacter";

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            ExistingCharacter = CharacterMapping.Save(Session.Character);
            Session = World.SignInAgain(Session);
            CharNewJobPacketHandler = World.Create<CharNewJobPacketHandler>();
        }

        [TestMethod]
        public async Task CreatingMartialArtistWithoutLevel80ShouldFail()
        {
            await new Spec("Creating martial artist without level 80 should fail")
                .WhenAsync(CreatingMartialArtistAsync)
                .ThenAsync(CharacterShouldNotExistAsync)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CreatingMartialArtistWithLevel80ShouldSucceed()
        {
            await new Spec("Creating martial artist with level 80 should succeed")
                .GivenAsync(CharacterIsLevel_Async, 80)
                .WhenAsync(CreatingMartialArtistAsync)
                .ThenAsync(CharacterShouldExistAsync)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CreatingMartialArtistWhenAlreadyOneShouldFail()
        {
            await new Spec("Creating martial artist when already one should fail")
                .GivenAsync(CharacterIsAlreadyMartialArtistAsync)
                .WhenAsync(CreatingMartialArtistAsync)
                .ThenAsync(CharacterShouldNotExistAsync)
                .AndAsync(OnlyOneMartialArtistShouldBeExplainedAsync)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMartialArtistOnAnotherServerShouldNotBlockCreation()
        {
            await new Spec("A martial artist on another server should not block creation")
                .GivenAsync(CharacterIsAlreadyMartialArtistAsync)
                .AndAsync(ExistingCharacterIsOnAnotherServerAsync)
                .WhenAsync(CreatingMartialArtistOnALevel80AccountAsync)
                .ThenAsync(CharacterShouldExistAsync)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMartialArtistDeletedLessThanThirtyDaysAgoKeepsAnotherFromBeingCreated()
        {
            await new Spec("A martial artist deleted less than thirty days ago keeps another from being created")
                .GivenAsync(TheMartialArtistWasDeletedDaysAgoAsync, 28)
                .WhenAsync(CreatingMartialArtistOnALevel80AccountAsync)
                .ThenAsync(CharacterShouldNotExistAsync)
                .And(TheDaysLeftAreTold)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMartialArtistCanBeCreatedAgainAfterThirtyDays()
        {
            await new Spec("A martial artist can be created again after thirty days")
                .GivenAsync(TheMartialArtistWasDeletedDaysAgoAsync, 30)
                .WhenAsync(CreatingMartialArtistOnALevel80AccountAsync)
                .ThenAsync(CharacterShouldExistAsync)
                .ExecuteAsync();
        }

        private async Task TheMartialArtistWasDeletedDaysAgoAsync(int days)
        {
            ExistingCharacter.Class = CharacterClassType.MartialArtist;
            ExistingCharacter.State = CharacterState.Inactive;
            ExistingCharacter.DeletedAt = World.Clock.GetCurrentInstant() - Duration.FromDays(days);
            await World.CharacterDao.TryInsertOrUpdateAsync(ExistingCharacter).OrThrowAsync();
        }

        private void TheDaysLeftAreTold()
        {
            PacketAssert.AreEqual(I18NPackets.Infoi(Game18NConstString.CreateMartialTimeRemaining, 4, 2),
                Session.LastPackets.OfType<InfoiPacket>().Single());
        }

        private async Task CharacterIsLevel_Async(int level)
        {
            ExistingCharacter.Level = (byte)level;
            await World.CharacterDao.TryInsertOrUpdateAsync(ExistingCharacter).OrThrowAsync();
        }

        private async Task CharacterIsAlreadyMartialArtistAsync()
        {
            ExistingCharacter.Class = CharacterClassType.MartialArtist;
            ExistingCharacter.Level = 80;
            await World.CharacterDao.TryInsertOrUpdateAsync(ExistingCharacter).OrThrowAsync();
        }

        private async Task ExistingCharacterIsOnAnotherServerAsync()
        {
            ExistingCharacter.ServerId = (byte)(World.WorldConfiguration.Value.ServerId + 1);
            await World.CharacterDao.TryInsertOrUpdateAsync(ExistingCharacter).OrThrowAsync();
        }

        private async Task CreatingMartialArtistOnALevel80AccountAsync()
        {
            World.WorldConfiguration.Value.AllClassAvailableOnCreate = true;
            await CreatingMartialArtistAsync();
        }

        private Task OnlyOneMartialArtistShouldBeExplainedAsync()
        {
            Assert.AreEqual(Game18NConstString.YouCanOnlyHaveOneMartialArtist,
                Session.LastPackets.OfType<InfoiPacket>().Single().Message);
            return Task.CompletedTask;
        }

        private async Task CreatingMartialArtistAsync()
        {
            await CharNewJobPacketHandler.ExecuteAsync(new CharNewJobPacket
            {
                Name = TestCharacterName,
                JobClass = 1
            }, Session);
        }

        private async Task CharacterShouldNotExistAsync()
        {
            Assert.IsNull(await World.CharacterDao.FirstOrDefaultAsync(s => s.Name == TestCharacterName));
        }

        private async Task CharacterShouldExistAsync()
        {
            Assert.IsNotNull(await World.CharacterDao.FirstOrDefaultAsync(s => s.Name == TestCharacterName));
        }
    }
}
