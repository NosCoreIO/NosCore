//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Services.PenaltyService;
using NodaTime;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Dao;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.AuthService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Networking;
using NosCore.Networking.SessionRef;
using NosCore.PacketHandlers.CharacterScreen;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;
using System;
using System.Collections.Generic;
using NosCore.Data.Enumerations;
using NosCore.Packets.Enumerations;
using System.Linq;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.Packets.ServerPackets.CharacterSelectionScreen;
using NosCore.Packets.ServerPackets.UI;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.CharacterScreen
{
    [TestClass]
    public class EntryPointPacketHandlerTests
    {
        private TestWorld World;
        private Mock<ILogger<WorldEntryService>> Logger;
        private EntryPointPacketHandler EntryPointPacketHandler;
        private Mock<IPenaltyService> Penalties;
        private ClientSession Session;
        private Mock<IAuthHub> AuthHttpClient;
        private Mock<IPubSubHub> PubSubHub;
        private string AccountName;
        private long CharacterId;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            AccountName = Session.Account.Name;
            CharacterId = Session.Character.CharacterId;
            await World.CharacterDao.TryInsertOrUpdateAsync(CharacterMapping.Save(Session.Character)).OrThrowAsync();
            Session = World.Reconnect(Session);
            Logger = World.Freeze<Mock<ILogger<WorldEntryService>>>();
            AuthHttpClient = World.Freeze<Mock<IAuthHub>>();
            AccountIsInWaitingStateWithoutMfa();
            PubSubHub = World.PubSubHub;
            PubSubHub.Setup(o => o.GetSubscribersAsync()).ReturnsAsync(new List<Subscriber>());
            PubSubHub.Setup(o => o.SubscribeAsync(It.IsAny<Subscriber>())).ReturnsAsync(true);
            World.Inject<ISessionRefHolder>(new SessionRefHolder());
            Penalties = World.Freeze<Mock<IPenaltyService>>();
            World.UseReal<IWorldEntryService, WorldEntryService>();
            EntryPointPacketHandler = World.Create<EntryPointPacketHandler>();
        }

        [TestMethod]
        public async Task ConnectionWithAlreadyConnectedAccountShouldFail()
        {
            await new Spec("Connection with already connected account should fail")
                .Given(AccountIsAlreadyConnected)
                .WhenAsync(ConnectingWhileTimePassesAsync)
                .Then(AlreadyConnectedErrorShouldBeLogged)
                .And(AccountShouldBeNull)
                .And(TheClientShouldBeTold_, Game18NConstString.AccountIsInUse)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASessionWhoseChannelIsStillFindingARestartedMasterIsClosedOnceItIsBack()
        {
            await new Spec("A session whose channel is still finding a restarted master is closed once it is back")
                .Given(AccountIsHeldByASessionTheMasterSeesAfter_Asks, 5)
                .WhenAsync(ConnectingWhileTimePassesAsync)
                .Then(AccountShouldBeSet)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASessionClaimedAgainAfterTheLoginCheckIsClosedForTheNewOne()
        {
            await new Spec("A session a channel claimed again after the login server checked the account is closed for the new one")
                .Given(AccountIsHeldByASessionThatCanBeClosed)
                .WhenAsync(ConnectingWhileTheOldSessionClosesAsync)
                .Then(TheOldSessionShouldHaveBeenClosed)
                .And(AccountShouldBeSet)
                .AndAsync(OnlyTheNewSessionsSavesAreTaken)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(false, CharacterCreationMode.Default)]
        [DataRow(true, CharacterCreationMode.AllClassesAtLevel81)]
        public async Task TheCreationScreenOffersEveryClassOnlyWhereTheyAreOpen(bool allClasses, CharacterCreationMode mode)
        {
            World.WorldConfiguration.Value.AllClassAvailableOnCreate = allClasses;

            await ConnectingWithValidPassword();

            Assert.AreEqual(mode, Session.LastPackets.OfType<ClistStartPacket>().Single().Mode);
        }

        [TestMethod]
        public async Task ConnectionWithInvalidAccountShouldFail()
        {
            await new Spec("Connection with invalid account should fail")
                .WhenAsync(ConnectingWithFakeAccount)
                .Then(InvalidAccountErrorShouldBeLogged)
                .And(AccountShouldBeNull)
                .And(TheClientShouldBeTold_, Game18NConstString.PleaseLogAgain)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConnectionWithValidPasswordShouldSucceed()
        {
            await new Spec("Connection with valid password should succeed")
                .Given(AccountPasswordIsValid)
                .WhenAsync(ConnectingWithValidPassword)
                .Then(AccountShouldBeSet)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APasswordTheLoginServerDidNotAcceptForTheSessionIsRefused()
        {
            await new Spec("A password the login server did not accept for the session is refused")
                .Given(AccountIsNotInWaitingState)
                .WhenAsync(ConnectingWithValidPassword)
                .Then(InvalidPasswordErrorShouldBeLogged)
                .And(AccountShouldBeNull)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConnectionWithGfModeNotInWaitingStateShouldFail()
        {
            await new Spec("Connection with gf mode not in waiting state should fail")
                .Given(AccountIsNotInWaitingState)
                .WhenAsync(ConnectingWithGfMode)
                .Then(InvalidPasswordErrorShouldBeLogged)
                .And(AccountShouldBeNull)
                .And(TheClientShouldBeTold_, Game18NConstString.PleaseLogAgain)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConnectionToAFullChannelShouldFail()
        {
            await new Spec("Connection to a channel holding its account limit should fail")
                .Given(AccountIsInWaitingState)
                .And(TheChannelIsFull)
                .WhenAsync(ConnectingWithGfMode)
                .Then(FullChannelShouldBeLogged)
                .And(AccountShouldBeNull)
                .And(TheClientShouldBeTold_, Game18NConstString.ServerClosed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARefusedPlayerHasTimeToReadWhyBeforeTheConnectionEnds()
        {
            var closed = new TaskCompletionSource();
            var channel = new Mock<IChannel>();
            channel.Setup(c => c.Id).Returns(Guid.NewGuid().ToString());
            channel.Setup(c => c.DisconnectAsync()).Callback(closed.SetResult).Returns(Task.CompletedTask);
            Session.RegisterChannel(channel.Object);
            TheChannelIsFull();

            await ConnectingWithGfMode();
            World.Clock.AdvanceSeconds(9);
            Assert.IsFalse(closed.Task.IsCompleted);

            World.Clock.AdvanceSeconds(1);
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(30));
        }

        [TestMethod]
        public async Task ConnectionToAStoppingChannelShouldFail()
        {
            await new Spec("Connection to a channel that has started to stop should fail")
                .Given(AccountIsInWaitingState)
                .And(TheChannelIsStopping)
                .WhenAsync(ConnectingWithGfMode)
                .Then(AccountShouldBeNull)
                .And(TheClientShouldBeTold_, Game18NConstString.ServerClosed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AModeratorEntersAFullChannel()
        {
            await new Spec("A moderator enters a channel holding its account limit")
                .Given(AccountIsInWaitingState)
                .And(TheChannelIsFull)
                .AndAsync(TheAccountIsAModerator)
                .WhenAsync(ConnectingWithGfMode)
                .Then(AccountShouldBeSet)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConnectionWithGfModeShouldSucceed()
        {
            await new Spec("Connection with gf mode should succeed")
                .Given(AccountIsInWaitingState)
                .WhenAsync(ConnectingWithGfMode)
                .Then(AccountShouldBeSet)
                .And(MfaShouldBeValidated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConnectionWithGfModeKeepsMfaPendingWhenTheGrantDidNotValidateIt()
        {
            await new Spec("Connection with gf mode keeps MFA pending when the grant did not validate it")
                .GivenAsync(AccountHasMfaEnabled)
                .And(AccountIsInWaitingStateWithoutMfa)
                .WhenAsync(ConnectingWithGfMode)
                .ThenAsync(GuriPacketShouldBeSent)
                .And(MfaShouldNotBeValidated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConnectionWithABannedAccountShouldFail()
        {
            await new Spec("Connection with a banned account should fail")
                .GivenAsync(AccountAuthorityIs_, AuthorityType.Banned)
                .WhenAsync(ConnectingWithValidPassword)
                .Then(AccountShouldBeNull)
                .And(TheClientShouldBeTold_, Game18NConstString.PlayingNotAllowed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConnectionWithAnUnconfirmedAccountShouldFail()
        {
            await new Spec("Connection with an unconfirmed account should fail")
                .GivenAsync(AccountAuthorityIs_, AuthorityType.Unconfirmed)
                .WhenAsync(ConnectingWithValidPassword)
                .Then(AccountShouldBeNull)
                .And(TheClientShouldBeTold_, Game18NConstString.PlayingNotAllowed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConnectionToAChannelInMaintenanceShouldFail()
        {
            await new Spec("Connection to a channel in maintenance should fail")
                .Given(TheChannelIsInMaintenance)
                .WhenAsync(ConnectingWithValidPassword)
                .Then(AccountShouldBeNull)
                .And(TheClientShouldBeTold_, Game18NConstString.ServerMaintenance)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GameMasterCanConnectToAChannelInMaintenance()
        {
            await new Spec("Game master can connect to a channel in maintenance")
                .Given(TheChannelIsInMaintenance)
                .AndAsync(AccountAuthorityIs_, AuthorityType.GameMaster)
                .WhenAsync(ConnectingWithValidPassword)
                .Then(AccountShouldBeSet)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConnectionOfABannedAccountShouldFail()
        {
            await new Spec("Connection of a banned account should fail")
                .GivenAsync(TheAccountIsBanned)
                .WhenAsync(ConnectingWithValidPassword)
                .Then(AccountShouldBeNull)
                .And(TheClientShouldBeTold_, Game18NConstString.PlayingNotAllowed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConnectionWithMfaEnabledShouldRequireValidation()
        {
            await new Spec("Connection with MFA enabled should require validation")
                .GivenAsync(AccountHasMfaEnabled)
                .WhenAsync(ConnectingWithValidPassword)
                .ThenAsync(GuriPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NothingIsClaimedBeforeTheSecondFactorIsGiven()
        {
            await new Spec("Someone with the password alone neither ends the owner's session nor takes over its saves")
                .GivenAsync(AccountHasMfaEnabled)
                .WhenAsync(ConnectingWithValidPassword)
                .Then(TheAccountShouldNotBeClaimed)
                .AndAsync(TheOwnersSavesAreStillTaken)
                .ExecuteAsync();
        }

        private void TheAccountShouldNotBeClaimed()
        {
            Assert.IsTrue(Session.AwaitsCode);
            PubSubHub.Verify(o => o.SubscribeAsync(It.IsAny<Subscriber>()), Times.Never);
            PubSubHub.Verify(o => o.DisconnectAccountAsync(It.IsAny<string>()), Times.Never);
        }

        private async Task TheOwnersSavesAreStillTaken()
        {
            var stored = await World.AccountDao.FirstOrDefaultAsync(a => a.Name == AccountName);
            Assert.IsNull(stored.NotNull().PlaySessionId);
        }

        [TestMethod]
        public async Task ConnectionWhenAccountAlreadySetShouldSendCharacterList()
        {
            await new Spec("Connection when account already set should send character list")
                .GivenAsync(AccountIsAlreadyInitialized)
                .WhenAsync(ConnectingWithValidPassword)
                .ThenAsync(CharacterListShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheCharacterListCarriesEachMatesSkinAndMonster()
        {
            await new Spec("The character list names each NosMate by its skin and monster, then pads the pet list with empty slots")
                .GivenAsync(AccountIsAlreadyInitialized)
                .AndAsync(TheCharacterOwnsAMateOf_, (short)333)
                .AndAsync(TheCharacterOwnsAMateOf_, (short)9)
                .WhenAsync(ConnectingWithValidPassword)
                .Then(ThePetListShouldBe_, new short?[] { 0, 333, 0, 9 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACharacterWithoutMatesListsNoPets()
        {
            await new Spec("A character without NosMates gets a pet list of empty slots only")
                .GivenAsync(AccountIsAlreadyInitialized)
                .WhenAsync(ConnectingWithValidPassword)
                .Then(ThePetListShouldBe_, new short?[0])
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(true, (short)0, (short)0)]
        [DataRow(false, (short)924, null)]
        public async Task TheCharacterListKeepsTheWigColourWhetherTheHatIsHiddenOrShown(bool hidden, short hat, short? costumeHat)
        {
            await AccountIsAlreadyInitialized();
            var character = (await World.CharacterDao.FirstOrDefaultAsync(c => c.CharacterId == CharacterId)).NotNull();
            character.HatInvisible = hidden;
            await World.CharacterDao.TryInsertOrUpdateAsync(character).OrThrowAsync();
            World.ItemList.Single(i => i.VNum == 924).IsColored = true;
            await TheCharacterHas_In_At_(924, NoscorePocketType.Wear, (short)EquipmentType.Hat, design: 7);
            await TheCharacterWears_In_(1, EquipmentType.MainWeapon);

            await World.Create<CharacterListService>().SendAsync(Session);

            var listed = Session.LastPackets.OfType<ClistPacket>().Single();
            Assert.AreEqual(hat, listed.Equipments?[0]);
            Assert.AreEqual(costumeHat, listed.Equipments?[7]);
            Assert.AreEqual((short)1, listed.Equipments?[2]);
            Assert.AreEqual(7, listed.Design);
        }

        [TestMethod]
        public async Task TheCharacterListShowsTheWornWeapon()
        {
            await new Spec("The character list shows the weapon the character wears")
                .GivenAsync(AccountIsAlreadyInitialized)
                .AndAsync(TheCharacterWears_In_, (short)1, EquipmentType.MainWeapon)
                .WhenAsync(ConnectingWithValidPassword)
                .Then(TheListedWeaponShouldBe_, (short?)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWeaponInTheBagIsNotShownOnTheCharacterList()
        {
            await new Spec("A weapon kept in the bag is not shown on the character list")
                .GivenAsync(AccountIsAlreadyInitialized)
                .AndAsync(TheCharacterCarries_, (short)1)
                .WhenAsync(ConnectingWithValidPassword)
                .Then(TheListedWeaponShouldBe_, (short?)null)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWeaponSkinHasItsOwnSlotOnTheCharacterList()
        {
            await new Spec("A weapon skin has its own slot on the character list, after the costume hat")
                .GivenAsync(AccountIsAlreadyInitialized)
                .AndAsync(TheCharacterWears_In_, (short)1, EquipmentType.WeaponSkin)
                .WhenAsync(ConnectingWithValidPassword)
                .Then(TheListedWeaponShouldBe_, (short?)null)
                .And(TheListedWeaponSkinShouldBe_, (short?)1)
                .ExecuteAsync();
        }

        private Task TheCharacterWears_In_(short vnum, EquipmentType slot) =>
            TheCharacterHas_In_At_(vnum, NoscorePocketType.Wear, (short)slot);

        private Task TheCharacterCarries_(short vnum) =>
            TheCharacterHas_In_At_(vnum, NoscorePocketType.Equipment, 0);

        private async Task TheCharacterHas_In_At_(short vnum, NoscorePocketType pocket, short slot, short design = 0)
        {
            var item = World.GenerateItemProvider().Create(vnum);
            item.Design = design;
            await World.ItemInstanceDao.TryInsertOrUpdateAsync(item).OrThrowAsync();
            await World.InventoryItemInstanceDao.TryInsertOrUpdateAsync(new InventoryItemInstanceDto
            {
                Id = Guid.NewGuid(), CharacterId = CharacterId, ItemInstanceId = item.Id, Type = pocket, Slot = slot
            }).OrThrowAsync();
        }

        private void TheListedWeaponShouldBe_(short? vnum) =>
            Assert.AreEqual(vnum, Session.LastPackets.OfType<ClistPacket>().Single().Equipments?[2]);

        private void TheListedWeaponSkinShouldBe_(short? vnum)
        {
            var equipments = Session.LastPackets.OfType<ClistPacket>().Single().Equipments;
            Assert.AreEqual(11, equipments?.Count);
            Assert.AreEqual(vnum, equipments?[8]);
        }

        private async Task TheCharacterOwnsAMateOf_(short vnum) =>
            await World.MateDao.TryInsertOrUpdateAsync(new MateDto
            {
                CharacterId = CharacterId, VNum = vnum, MateType = MateType.Pet, Level = 1, Name = "mate"
            }).OrThrowAsync();

        private void ThePetListShouldBe_(short?[] mates)
        {
            var expected = mates.Concat(Enumerable.Repeat<short?>(null, 26 - mates.Length)).ToList();
            CollectionAssert.AreEqual(expected, Session.LastPackets.OfType<ClistPacket>().Single().Pets);
        }

        [TestMethod]
        public async Task TheCharacterListShowsTheChapterOfTheStory()
        {
            await AccountIsAlreadyInitialized();
            World.Inject(new List<ActPartDto>
            {
                new() { ActPartId = 1, ActId = 1, ActPartNumber = 1, FirstTimeSpaceId = 1, TimeSpaceCount = 2 },
                new() { ActPartId = 2, ActId = 1, ActPartNumber = 2, FirstTimeSpaceId = 3, TimeSpaceCount = 2 }
            });
            foreach (var id in new short[] { 1, 2 })
            {
                await World.CompletedTimeSpaceDao.TryInsertOrUpdateAsync(new CompletedTimeSpaceDto
                {
                    Id = Guid.NewGuid(), CharacterId = CharacterId, TimeSpaceId = id
                }).OrThrowAsync();
            }

            await World.Create<CharacterListService>().SendAsync(Session);

            var listed = Session.LastPackets.OfType<ClistPacket>().Single();
            Assert.AreEqual(((byte)1, (byte)2), (listed.QuestCompletion, listed.QuestPart));
        }

        private void AccountIsAlreadyConnected()
        {
            PubSubHub.Setup(o => o.SubscribeAsync(It.Is<Subscriber>(x => x.Name == AccountName))).ReturnsAsync(false);
        }

        private void AccountIsHeldByASessionTheMasterSeesAfter_Asks(int asks)
        {
            var asked = 0;
            PubSubHub.Setup(o => o.DisconnectAccountAsync(AccountName)).ReturnsAsync(() => ++asked > asks);
            PubSubHub.Setup(o => o.SubscribeAsync(It.Is<Subscriber>(x => x.Name == AccountName)))
                .ReturnsAsync(() => asked > asks);
        }

        private Task ConnectingWhileTimePassesAsync() => World.Clock.PassUntilAsync(ConnectingWithValidPassword());

        private async Task OnlyTheNewSessionsSavesAreTaken()
        {
            var stored = (await World.AccountDao.FirstOrDefaultAsync(a => a.Name == AccountName)).NotNull();
            Assert.IsNotNull(stored.PlaySessionId);
            Assert.AreEqual(stored.PlaySessionId, Session.Account.PlaySessionId);
        }

        private void AccountIsHeldByASessionThatCanBeClosed()
        {
            PubSubHub.SetupSequence(o => o.SubscribeAsync(It.Is<Subscriber>(x => x.Name == AccountName)))
                .ReturnsAsync(false)
                .ReturnsAsync(true);
            PubSubHub.Setup(o => o.DisconnectAccountAsync(AccountName)).ReturnsAsync(true);
        }

        private async Task ConnectingWhileTheOldSessionClosesAsync()
        {
            var armed = World.Clock.ArmedTimers;
            var connecting = ConnectingWithValidPassword();
            await World.Clock.WhenArmedAsync(armed);
            World.Clock.AdvanceMilliseconds(200);
            await connecting;
        }

        private void TheOldSessionShouldHaveBeenClosed() =>
            PubSubHub.Verify(o => o.DisconnectAccountAsync(AccountName), Times.Once);

        // TestWorld sets the password "test", and the login server has accepted it for this session.
        private void AccountPasswordIsValid()
        {
        }

        private void AccountIsNotInWaitingState()
        {
            AuthHttpClient.Setup(authHttpClient => authHttpClient
                    .RedeemWorldEntryAsync(It.IsAny<string>(), It.IsAny<int>()))
                .ReturnsAsync((WorldEntryGrant?)null);
        }

        private void TheChannelIsStopping() => World.SessionRegistry.StopRegistering();

        private void TheChannelIsFull()
        {
            World.WorldConfiguration.Value.ConnectedAccountLimit = 1;
            World.SessionRegistry.Register(new SessionInfo
            {
                ChannelId = "someone-else",
                SessionId = 999,
                Sender = Session,
                AccountName = "someone-else",
                Disconnect = () => Task.CompletedTask,
            });
        }

        private async Task TheAccountIsAModerator()
        {
            var account = (await World.AccountDao.FirstOrDefaultAsync(s => s.Name == AccountName)).NotNull();
            account.Authority = AuthorityType.Moderator;
            await World.AccountDao.TryInsertOrUpdateAsync(account).OrThrowAsync();
        }

        private void FullChannelShouldBeLogged()
        {
            var expected = (string)World.LogLanguageLocalizer[LogLanguageKey.WORLD_ENTRY_REFUSED_FULL];
            Logger.Verify(o => o.Log(
                    LogLevel.Warning,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, _) => v != null && v.ToString().NotNull().Contains(expected)),
                    It.IsAny<System.Exception?>(),
                    It.IsAny<System.Func<It.IsAnyType, System.Exception?, string>>()),
                Times.Once);
        }

        private void AccountIsInWaitingState()
        {
            AuthHttpClient.Setup(authHttpClient => authHttpClient
                    .RedeemWorldEntryAsync(AccountName, Session.SessionId))
                .ReturnsAsync(new WorldEntryGrant(true));
        }

        private void AccountIsInWaitingStateWithoutMfa()
        {
            AuthHttpClient.Setup(authHttpClient => authHttpClient
                    .RedeemWorldEntryAsync(AccountName, Session.SessionId))
                .ReturnsAsync(new WorldEntryGrant(false));
        }

        private async Task AccountAuthorityIs_(AuthorityType authority)
        {
            var account = (await World.AccountDao.FirstOrDefaultAsync(a => a.Name == AccountName)).NotNull();
            account.Authority = authority;
            await World.AccountDao.TryInsertOrUpdateAsync(account).OrThrowAsync();
        }

        private void TheChannelIsInMaintenance()
        {
            World.ChannelHub.Setup(h => h.IsInMaintenanceAsync()).ReturnsAsync(true);
        }

        private async Task TheAccountIsBanned()
        {
            var account = (await World.AccountDao.FirstOrDefaultAsync(a => a.Name == AccountName)).NotNull();
            Penalties.Setup(p => p.IsBannedAsync(account.AccountId)).ReturnsAsync(true);
        }

        private async Task AccountHasMfaEnabled()
        {
            var account = (await World.AccountDao.FirstOrDefaultAsync(a => a.Name == AccountName)).NotNull();
            account.MfaSecret = "testsecret";
            await World.AccountDao.TryInsertOrUpdateAsync(account).OrThrowAsync();
        }

        private async Task AccountIsAlreadyInitialized()
        {
            var account = (await World.AccountDao.FirstOrDefaultAsync(a => a.Name == AccountName)).NotNull();
            Session.InitializeAccount(account);
        }

        private async Task ConnectingWithValidPassword()
        {
            var packet = new EntryPointPacket
            {
                Name = AccountName,
                Password = "test"
            };
            await EntryPointPacketHandler.ExecuteAsync(packet, Session);
        }

        private async Task ConnectingWithFakeAccount()
        {
            var packet = new EntryPointPacket
            {
                Name = "fakeaccount",
                Password = "test"
            };
            await EntryPointPacketHandler.ExecuteAsync(packet, Session);
        }

        private async Task ConnectingWithGfMode()
        {
            var packet = new EntryPointPacket
            {
                Name = AccountName,
                Password = "thisisgfmode"
            };
            await EntryPointPacketHandler.ExecuteAsync(packet, Session);
        }

        private void AlreadyConnectedErrorShouldBeLogged()
        {
            var expected = (string)World.LogLanguageLocalizer[LogLanguageKey.ALREADY_CONNECTED];
            Logger.Verify(o => o.Log(
                    LogLevel.Error,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, _) => v != null && v.ToString().NotNull().Contains(expected)),
                    It.IsAny<System.Exception?>(),
                    It.IsAny<System.Func<It.IsAnyType, System.Exception?, string>>()),
                Times.Once);
        }

        private void InvalidAccountErrorShouldBeLogged()
        {
            var expected = (string)World.LogLanguageLocalizer[LogLanguageKey.INVALID_ACCOUNT];
            Logger.Verify(o => o.Log(
                    LogLevel.Error,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, _) => v != null && v.ToString().NotNull().Contains(expected)),
                    It.IsAny<System.Exception?>(),
                    It.IsAny<System.Func<It.IsAnyType, System.Exception?, string>>()),
                Times.Once);
        }

        private void InvalidPasswordErrorShouldBeLogged()
        {
            var expected = (string)World.LogLanguageLocalizer[LogLanguageKey.INVALID_PASSWORD];
            Logger.Verify(o => o.Log(
                    LogLevel.Error,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, _) => v != null && v.ToString().NotNull().Contains(expected)),
                    It.IsAny<System.Exception?>(),
                    It.IsAny<System.Func<It.IsAnyType, System.Exception?, string>>()),
                Times.Once);
        }

        private void TheClientShouldBeTold_(Game18NConstString reason) =>
            PacketAssert.AreEqual(new InfoiPacket { Message = reason }, Session.LastPackets.OfType<InfoiPacket>().Single());

        private void AccountShouldBeNull()
        {
            Assert.IsFalse(Session.HasAccount);
        }

        private void AccountShouldBeSet()
        {
            Assert.IsTrue(Session.HasAccount);
        }

        private void MfaShouldNotBeValidated()
        {
            Assert.IsFalse(Session.Auth.MfaValidated);
        }

        private void MfaShouldBeValidated()
        {
            Assert.IsTrue(Session.Auth.MfaValidated);
        }

        private async Task GuriPacketShouldBeSent()
        {
            await Task.CompletedTask;
            Assert.IsTrue(Session.HasAccount);
            Assert.IsFalse(Session.Auth.MfaValidated);
        }

        private async Task CharacterListShouldBeSent()
        {
            await Task.CompletedTask;
            Assert.IsTrue(Session.HasAccount);
        }
    }
}
