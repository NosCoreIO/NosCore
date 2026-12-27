//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core;
using NosCore.Dao.Interfaces;
using NosCore.Data.CommandPackets;
using NosCore.Data.Dto;
using NosCore.Data.WebApi;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FriendService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging.Abstractions;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Character = NosCore.Data.WebApi.Character;

namespace NosCore.GameObject.Tests.Services.FriendService
{
    [TestClass]
    public class FriendInviteByNameTests
    {
        private TestWorld World;
        private IDao<CharacterRelationDto, Guid> CharacterRelationDao;
        private NosCore.GameObject.Services.FriendService.FriendRequestService FriendRequests;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            CharacterRelationDao = World.CharacterRelationDao;
            World.ChannelHub.Setup(s => s.GetCommunicationChannels())
                .ReturnsAsync(new List<ChannelInfo>(){
                    new ChannelInfo
                    {
                        Host = "127.0.0.1",
                        Type = ServerType.WorldServer,
                        Id = 1
                    }
                });
            Session = await World.CreateSessionAsync();
            FriendRequests = World.Create<NosCore.GameObject.Services.FriendService.FriendRequestService>();
        }

        [TestMethod]
        public async Task AddingDistantFriendShouldCreateRelation()
        {
            await new Spec("Adding distant friend should create relation")
                .GivenAsync(TargetPlayerIsOnlineAndFriendRequestExists)
                .WhenAsync(AddingFriendByName)
                .ThenAsync(FriendRelationShouldExist)
                .ExecuteAsync();
        }

        private ClientSession TargetSession;

        private async Task TargetPlayerIsOnlineAndFriendRequestExists()
        {
            TargetSession = await World.CreateSessionAsync();
            var friendRequestHolder = World.Create<FriendRequestRegistry>();
            friendRequestHolder.RegisterRequest(Guid.NewGuid(),
                new FriendRequest(new(TargetSession.Character.CharacterId, 0), new(Session.Character.CharacterId, 0)));
            World.PubSubHub.Setup(s => s.GetSubscribersAsync())
                .ReturnsAsync(new List<Subscriber>(){
                    new Subscriber
                    {
                        ChannelId = 1, ConnectedCharacter = new Character { Id = TargetSession.Character.CharacterId }
                    },
                    new Subscriber
                    {
                        ChannelId = 1, ConnectedCharacter = new Character { Id = Session.Character.CharacterId }
                    }
                });
            var friend = new NosCore.GameObject.Services.FriendService.FriendService(NullLogger<NosCore.GameObject.Services.FriendService.FriendService>.Instance, CharacterRelationDao, World.CharacterDao,
                friendRequestHolder, World.PubSubHub.Object, World.ChannelHub.Object, World.LogLanguageLocalizer);
            World.FriendHub.Setup(s => s.AddFriendAsync(It.IsAny<FriendShipRequest>()))
                .Returns(friend.AddFriendAsync(Session.Character.CharacterId,
                    TargetSession.Character.VisualId,
                    FinsPacketType.Requested));
        }

        private async Task AddingFriendByName()
        {
            await FriendRequests.InviteAsync(Session, TargetSession.Character.Name);
        }

        private async Task FriendRelationShouldExist()
        {
            var characterId = Session.Character.CharacterId;
            var targetCharacterId = TargetSession.Character.CharacterId;
            var result = await CharacterRelationDao.FirstOrDefaultAsync(s =>
                s.CharacterId == characterId &&
                s.RelatedCharacterId == targetCharacterId &&
                s.RelationType == CharacterRelationType.Friend);
            Assert.IsNotNull(result);
        }
    }
}
