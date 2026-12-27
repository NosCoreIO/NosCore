//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core;
using NosCore.Core.Configuration;
using NosCore.Dao;
using NosCore.Core.Encryption;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.AuthService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Networking;
using NosCore.Networking.SessionRef;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Login;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.LoginService
{
    [TestClass]
    public class LoginServiceTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IAuthHub> AuthHub;
        private Mock<IPenaltyService> Penalties;
        private List<ChannelInfo> Channels;
        private List<Subscriber> Subscribers;
        private GameObject.Services.LoginService.LoginService Service;
        private string Password;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Password = new Sha512Hasher().Hash("test").ToUpperInvariant();
            Channels = [];
            Subscribers = [];

            var sessionRefs = new SessionRefHolder();
            sessionRefs[Session.Channel.NotNull().Id] = new RegionTypeMapping(Session.SessionId, RegionType.EN);
            World.Inject<ISessionRefHolder>(sessionRefs);
            World.Inject(Options.Create(new LoginConfiguration { Database = new() }));
            AuthHub = World.Freeze<Mock<IAuthHub>>().WithoutGuessLimit();
            Penalties = World.Freeze<Mock<IPenaltyService>>();
            World.ChannelHub.Setup(s => s.GetCommunicationChannels()).ReturnsAsync(() => Channels);
            World.PubSubHub.Setup(s => s.GetSubscribersAsync()).ReturnsAsync(() => Subscribers);
            World.UseReal<IPasswordSignInService, PasswordSignInService>();
            Service = World.Create<GameObject.Services.LoginService.LoginService>();
        }

        [TestMethod]
        public async Task AClosedAccountCannotConnect()
        {
            await new Spec("A closed account cannot connect")
                .Given(AWorldChannel_On_, 1, (byte)1)
                .AndAsync(TheAccountIs_Async, AuthorityType.Closed)
                .WhenAsync(LoggingInAsync)
                .Then(TheLoginShouldFailWith_, LoginFailType.CantConnect)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnconfirmedAccountCannotConnect()
        {
            await new Spec("An unconfirmed account cannot connect")
                .Given(AWorldChannel_On_, 1, (byte)1)
                .AndAsync(TheAccountIs_Async, AuthorityType.Unconfirmed)
                .WhenAsync(LoggingInAsync)
                .Then(TheLoginShouldFailWith_, LoginFailType.CantConnect)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABannedAccountIsToldItIsBanned()
        {
            await new Spec("A banned account is told it is banned")
                .Given(AWorldChannel_On_, 1, (byte)1)
                .And(TheAccountIsBanned)
                .WhenAsync(LoggingInAsync)
                .Then(TheLoginShouldFailWith_, LoginFailType.Banned)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheServerListHidesGlacernonAndNonWorldChannels()
        {
            await new Spec("The server list hides Glacernon and non-world channels")
                .Given(AWorldChannel_On_, 1, (byte)1)
                .And(TheGlacernonChannel)
                .And(ALoginChannel)
                .WhenAsync(LoggingInAsync)
                .Then(TheListedChannelsShouldBe_, new[] { 1L })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChannelsAreNumberedFromOneOnEachServer()
        {
            await new Spec("Channels are numbered from one on each server")
                .Given(AWorldChannel_On_, 4, (byte)2)
                .And(AWorldChannel_On_, 2, (byte)1)
                .And(AWorldChannel_On_, 1, (byte)1)
                .WhenAsync(LoggingInAsync)
                .Then(TheListedChannelsShouldBe_, new[] { 1L, 2L, 4L })
                .And(ChannelsShouldBeNumbered)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(0, 0)]
        [DataRow(9, 18)]
        [DataRow(10, 20)]
        [DataRow(11, 20)]
        public async Task AChannelIsShownAsFullOnceItsLastPlaceIsTaken(int players, int color)
        {
            await new Spec("A channel is shown as full once its last place is taken")
                .Given(AWorldChannel_On_, 1, (byte)1)
                .And(_PlayersAreOnChannel_, players, 1)
                .WhenAsync(LoggingInAsync)
                .Then(TheFirstChannelShouldBeColored_, color)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChannelInMaintenanceIsLeftOutAndTheOthersKeepTheirNumber()
        {
            await new Spec("A channel in maintenance is left out and the others keep their number")
                .Given(AWorldChannel_On_, 1, (byte)1)
                .And(AWorldChannel_On_, 2, (byte)1)
                .And(Channel_IsInMaintenance, 1)
                .WhenAsync(LoggingInAsync)
                .Then(TheListedChannelsShouldBe_, new[] { 2L })
                .And(TheFirstChannelShouldBeNumber_, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGameMasterSeesAChannelInMaintenance()
        {
            await new Spec("A game master sees a channel in maintenance")
                .Given(AWorldChannel_On_, 1, (byte)1)
                .And(AWorldChannel_On_, 2, (byte)1)
                .And(Channel_IsInMaintenance, 1)
                .AndAsync(TheAccountIs_Async, AuthorityType.GameMaster)
                .WhenAsync(LoggingInAsync)
                .Then(TheListedChannelsShouldBe_, new[] { 1L, 2L })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheDisplayAddressIsListedInsteadOfTheBoundOne()
        {
            await new Spec("The display address is listed instead of the bound one")
                .Given(AChannelBehindAProxy)
                .WhenAsync(LoggingInAsync)
                .Then(TheListedAddressShouldBeTheProxy)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EachServerShowsHowManyActiveCharactersTheAccountHasThere()
        {
            await new Spec("Each server shows how many active characters the account has there")
                .Given(AWorldChannel_On_, 1, (byte)1)
                .And(AWorldChannel_On_, 2, (byte)2)
                .AndAsync(TheAccountHasCharactersOnBothServersAsync)
                .WhenAsync(LoggingInAsync)
                .Then(Server_ShouldCount_Characters, (byte)1, (byte)2)
                .And(Server_ShouldCount_Characters, (byte)2, (byte)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AServerWithoutCharactersIsLeftOutOfTheCounts()
        {
            await new Spec("A server without characters is left out of the counts")
                .Given(AWorldChannel_On_, 1, (byte)1)
                .And(AWorldChannel_On_, 2, (byte)2)
                .AndAsync(TheAccountHasCharactersOnlyOnServer2Async)
                .WhenAsync(LoggingInAsync)
                .Then(Server_ShouldCount_Characters, (byte)2, (byte)1)
                .And(Server_ShouldNotBeCounted, (byte)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheChosenLanguageIsStoredOnTheAccount()
        {
            await new Spec("The chosen language is stored on the account")
                .Given(AWorldChannel_On_, 1, (byte)1)
                .WhenAsync(LoggingInIn_Async, RegionType.FR)
                .ThenAsync(TheStoredLanguageShouldBe_Async, RegionType.FR)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLauncherNamesTheAccount()
        {
            await new Spec("The launcher names the account")
                .Given(AWorldChannel_On_, 1, (byte)1)
                .And(TheLauncherIsWaitingForTheAccount)
                .WhenAsync(LoggingInThroughTheLauncherAsync)
                .Then(TheServerListShouldBeSentFor_, Session.Account.Name)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALauncherTokenNobodyWaitsForIsRefused()
        {
            await new Spec("A launcher token nobody waits for is refused")
                .Given(AWorldChannel_On_, 1, (byte)1)
                .WhenAsync(LoggingInThroughTheLauncherAsync)
                .Then(TheLoginShouldFailWith_, LoginFailType.AccountOrPasswordWrong)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnErrorIsReportedToTheClientBeforeItIsRethrown()
        {
            await new Spec("An error is reported to the client before it is rethrown")
                .Given(TheChannelListCannotBeRead)
                .WhenAsync(LoggingInFailsAsync)
                .Then(TheLoginShouldFailWith_, LoginFailType.UnhandledError)
                .ExecuteAsync();
        }

        private void AWorldChannel_On_(int id, byte serverId) => Channels.Add(new ChannelInfo
        {
            Id = id,
            ServerId = serverId,
            Host = "127.0.0.1",
            Port = (ushort)(1336 + id),
            Name = "Channel" + id,
            Type = ServerType.WorldServer,
            ConnectedAccountLimit = 10,
        });

        private void TheGlacernonChannel() => Channels.Add(new ChannelInfo
        {
            Id = 50, ServerId = 1, Host = "127.0.0.1", Type = ServerType.WorldServer, IsAct4 = true,
        });

        private void ALoginChannel() => Channels.Add(new ChannelInfo
        {
            Id = 60, ServerId = 1, Host = "127.0.0.1", Type = ServerType.LoginServer,
        });

        private void AChannelBehindAProxy() => Channels.Add(new ChannelInfo
        {
            Id = 1, ServerId = 1, Host = "10.0.0.5", Port = 1337, DisplayHost = "203.0.113.7", DisplayPort = 4000,
            Type = ServerType.WorldServer, ConnectedAccountLimit = 10,
        });

        private void TheChannelListCannotBeRead() =>
            World.ChannelHub.Setup(s => s.GetCommunicationChannels()).ThrowsAsync(new InvalidOperationException());

        private void TheAccountIsBanned() =>
            Penalties.Setup(s => s.IsBannedAsync(Session.Account.AccountId)).ReturnsAsync(true);

        private void TheLauncherIsWaitingForTheAccount() =>
            AuthHub.Setup(s => s.GetAwaitingConnectionAsync(null, "launcher-token", Session.SessionId))
                .ReturnsAsync(Session.Account.Name);

        private async Task TheAccountIs_Async(AuthorityType authority)
        {
            Session.Account.Authority = authority;
            await World.AccountDao.TryInsertOrUpdateAsync(Session.Account).OrThrowAsync();
        }

        private async Task TheAccountHasCharactersOnBothServersAsync()
        {
            await AddCharacterAsync(101, 1, CharacterState.Active);
            await AddCharacterAsync(102, 1, CharacterState.Active);
            await AddCharacterAsync(103, 1, CharacterState.Inactive);
            await AddCharacterAsync(104, 2, CharacterState.Active);
        }

        private async Task AddCharacterAsync(long id, byte serverId, CharacterState state)
        {
            var row = await World.CharacterDao.TryInsertOrUpdateAsync(new CharacterDto
            {
                CharacterId = id,
                AccountId = Session.Account.AccountId,
                Name = "Other" + id,
                Slot = (byte)(id % 4),
                ServerId = serverId,
                State = state,
                Level = 1,
                JobLevel = 1,
                MapId = 1,
            });
            Assert.IsNotNull(row);
        }

        private Task LoggingInAsync() => LoggingInIn_Async(RegionType.EN);

        private Task LoggingInIn_Async(RegionType language) =>
            Service.LoginAsync(Session.Account.Name, null, null, Session, Password, false, language);

        private Task LoggingInThroughTheLauncherAsync() =>
            Service.LoginAsync(null, null, null, Session, "launcher-token", true, RegionType.EN);

        private async Task LoggingInFailsAsync() =>
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(LoggingInAsync);

        private NsTestPacket TheServerList() => Session.LastPackets.OfType<NsTestPacket>().Single();

        private List<NsTeStSubPacket> ListedChannels() =>
            TheServerList().SubPacket.NotNull().OfType<NsTeStSubPacket>().Take(Channels.Count(c => c.IsListed())).ToList();

        private void TheLoginShouldFailWith_(LoginFailType type)
        {
            Assert.AreEqual(type, Session.LastPackets.OfType<FailcPacket>().Single().Type);
            Assert.IsFalse(Session.LastPackets.OfType<NsTestPacket>().Any());
        }

        private void TheListedChannelsShouldBe_(long[] ids) =>
            CollectionAssert.AreEqual(ids.Select(id => "Channel" + id).ToList(), ListedChannels().Select(s => s.Name).ToList());

        private void Channel_IsInMaintenance(int id) => Channels.Single(c => c.Id == id).IsMaintenance = true;

        private void _PlayersAreOnChannel_(int players, int channel) =>
            Subscribers.AddRange(Enumerable.Range(0, players).Select(i => new Subscriber { Name = "player" + i, ChannelId = channel }));

        private void TheFirstChannelShouldBeColored_(int color) => Assert.AreEqual(color, ListedChannels()[0].Color);

        private void TheFirstChannelShouldBeNumber_(int number) => Assert.AreEqual(number, ListedChannels()[0].WorldId);

        private void ChannelsShouldBeNumbered()
        {
            var channels = ListedChannels();
            CollectionAssert.AreEqual(new[] { 1, 1, 2 }, channels.Select(s => s.WorldCount).ToArray());
            CollectionAssert.AreEqual(new[] { 1, 2, 1 }, channels.Select(s => s.WorldId).ToArray());
        }

        private void TheListedAddressShouldBeTheProxy()
        {
            var channel = TheServerList().SubPacket.NotNull().First().NotNull();
            Assert.AreEqual("203.0.113.7", channel.Host);
            Assert.AreEqual(4000, channel.Port);
        }

        private void Server_ShouldCount_Characters(byte serverId, byte count) =>
            Assert.AreEqual(count, TheServerList().ServerCharacters.Single(s => s.WorldId == serverId).CharacterCount);

        private void Server_ShouldNotBeCounted(byte serverId) =>
            Assert.IsFalse(TheServerList().ServerCharacters.Any(s => s.WorldId == serverId));

        private async Task TheAccountHasCharactersOnlyOnServer2Async() => await AddCharacterAsync(104, 2, CharacterState.Active);

        private async Task TheStoredLanguageShouldBe_Async(RegionType language)
        {
            var accountId = Session.Account.AccountId;
            var stored = await World.AccountDao.FirstOrDefaultAsync(a => a.AccountId == accountId);
            Assert.AreEqual(language, stored.NotNull().Language);
        }

        private void TheServerListShouldBeSentFor_(string accountName) =>
            Assert.AreEqual(accountName, TheServerList().AccountName);
    }
}
