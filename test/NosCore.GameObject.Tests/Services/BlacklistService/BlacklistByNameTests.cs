//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.WebApi;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BlackListService;
using NosCore.Packets.ClientPackets.Relations;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Character = NosCore.Data.WebApi.Character;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Tests.Services.BlacklistService
{
    [TestClass]
    public class BlacklistByNameTests
    {
        private TestWorld World;
        private static readonly ILogger<NosCore.GameObject.Services.BroadcastService.SessionRegistry> Logger = new Mock<ILogger<NosCore.GameObject.Services.BroadcastService.SessionRegistry>>().Object;
        private NosCore.GameObject.Services.BlackListService.BlacklistRequestService BlacklistRequests;
        private IDao<CharacterRelationDto, Guid> CharacterRelationDao;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            CharacterRelationDao = World.CharacterRelationDao;
            Session = await World.CreateSessionAsync();

            World.ChannelHub.Setup(s => s.GetCommunicationChannels())
                .ReturnsAsync(new List<ChannelInfo>(){
                    new ChannelInfo
                    {
                        Host = "127.0.0.1",
                        Type = ServerType.WorldServer,
                        Id = 1
                    }
                });
            World.PubSubHub.Setup(s => s.GetSubscribersAsync())
                .ReturnsAsync(new List<Subscriber>(){
                    new Subscriber
                    {
                        ChannelId = 1, ConnectedCharacter = new Character { Id = Session.Character.CharacterId }
                    }
                });
            World.UseReal<GameObject.Services.SubscriberCacheService.ISubscriberCacheService, GameObject.Services.SubscriberCacheService.SubscriberCacheService>();
            BlacklistRequests = World.Create<NosCore.GameObject.Services.BlackListService.BlacklistRequestService>();
        }

        [TestMethod]
        public async Task BlacklistingDistantPlayerByNameShouldSucceed()
        {
            await new Spec("Blacklisting distant player by name should succeed")
                .GivenAsync(TargetPlayerIsOnline)
                .WhenAsync(BlacklistingTargetByName)
                .ThenAsync(BlockedRelationShouldExist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneOnAnotherChannelCanBeBlacklistedByName()
        {
            await new Spec("Someone on another channel can be blacklisted by name")
                .Given(SomeonePlaysOnAnotherChannel)
                .WhenAsync(BlacklistingByName_, "Elsewhere")
                .Then(TheBlacklistShouldBeAskedToAdd_, 4242L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANameNobodyPlaysUnderIsUnknown()
        {
            await new Spec("A name nobody plays under is unknown")
                .Given(SomeonePlaysOnAnotherChannel)
                .WhenAsync(BlacklistingByName_, "Nobody")
                .Then(TheNameShouldBeUnknown)
                .ExecuteAsync();
        }

        private void SomeonePlaysOnAnotherChannel() =>
            World.PubSubHub.Setup(s => s.GetSubscribersAsync())
                .ReturnsAsync(new List<Subscriber>
                {
                    new Subscriber { ChannelId = 2, ConnectedCharacter = new Character { Id = 4242, Name = "Elsewhere" } }
                });

        private Task BlacklistingByName_(string name) => BlacklistRequests.BlacklistAsync(Session, name);

        private void TheBlacklistShouldBeAskedToAdd_(long characterId)
        {
            var asker = Session.Character.CharacterId;
            World.BlacklistHub.Verify(s => s.AddBlacklistAsync(It.Is<BlacklistRequest>(r =>
                r.CharacterId == asker && r.BlInsPacket.CharacterId == characterId)), Times.Once);
        }

        private void TheNameShouldBeUnknown()
        {
            PacketAssert.AreEqual(new InfoiPacket { Message = Game18NConstString.UnknownCharacter }, Session.LastPackets.OfType<InfoiPacket>().Single());
            World.BlacklistHub.Verify(s => s.AddBlacklistAsync(It.IsAny<BlacklistRequest>()), Times.Never);
        }

        private ClientSession TargetSession;

        private async Task TargetPlayerIsOnline()
        {
            TargetSession = await World.CreateSessionAsync();
            World.PubSubHub.Setup(s => s.GetSubscribersAsync())
                .ReturnsAsync(new List<Subscriber>(){
                    new Subscriber
                    {
                        ChannelId = 1, ConnectedCharacter = new Character { Id = TargetSession.Character.CharacterId, Name = TargetSession.Character.Name }
                    },
                    new Subscriber
                    {
                        ChannelId = 1, ConnectedCharacter = new Character { Id = Session.Character.CharacterId }
                    }
                });
            var blacklist = new NosCore.GameObject.Services.BlackListService.BlacklistService(World.PubSubHub.Object, World.ChannelHub.Object,
                CharacterRelationDao, World.CharacterDao, DaoMock.Create<FamilyCharacterDto, long>().Object);
            World.BlacklistHub.Setup(s => s.AddBlacklistAsync(It.IsAny<BlacklistRequest>()))
                .Returns(blacklist.BlacklistPlayerAsync(Session.Character.CharacterId, TargetSession.Character.VisualId));
        }

        private async Task BlacklistingTargetByName()
        {
            await BlacklistRequests.BlacklistAsync(Session, TargetSession.Character.Name);
        }

        private async Task BlockedRelationShouldExist()
        {
            var characterId = Session.Character.CharacterId;
            var targetCharacterId = TargetSession.Character.CharacterId;
            var result = await CharacterRelationDao.FirstOrDefaultAsync(s =>
                s.CharacterId == characterId &&
                s.RelatedCharacterId == targetCharacterId &&
                s.RelationType == CharacterRelationType.Blocked);
            Assert.IsNotNull(result);
        }
    }
}
