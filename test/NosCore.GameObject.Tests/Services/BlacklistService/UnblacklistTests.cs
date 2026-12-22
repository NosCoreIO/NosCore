//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs;
using NosCore.Dao;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Core;
using NosCore.Shared.Enumerations;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BlackListService;
using NosCore.Packets.ClientPackets.Relations;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.BlacklistService
{
    [TestClass]
    public class UnblacklistTests
    {
        private TestWorld World;
        private NosCore.GameObject.Services.BlackListService.BlacklistService BlackListController;
        private Mock<IBlacklistHub> BlackListHttpClient;
        private NosCore.GameObject.Services.BlackListService.BlacklistRequestService BlacklistRequests;
        private Mock<IDao<CharacterDto, long>> CharacterDao;
        private IDao<CharacterRelationDto, Guid> CharacterRelationDao;
        private Mock<IPubSubHub> ConnectedAccountHttpClient;
        private Mock<IChannelHub> ChannelHub;
        private ClientSession Session;
        private Mock<IBlacklistCacheService> BlacklistCache;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            CharacterRelationDao = World.CharacterRelationDao;
            Session = await World.CreateSessionAsync();
            ConnectedAccountHttpClient = World.PubSubHub;
            ChannelHub = World.Freeze<Mock<IChannelHub>>();
            ChannelHub.Setup(s => s.GetCommunicationChannels())
                .ReturnsAsync(new List<ChannelInfo> { new() { Host = "127.0.0.1", Type = ServerType.WorldServer, Id = 1 } });
            ConnectedAccountHttpClient.Setup(s => s.GetSubscribersAsync())
                .ReturnsAsync(new List<Subscriber>(){
                    new Subscriber
                    {
                        ChannelId = 1, ConnectedCharacter = new Character { Id = Session.Character.CharacterId }
                    }
                });
            BlackListHttpClient = World.BlacklistHub;
            BlacklistCache = World.Freeze<Mock<IBlacklistCacheService>>();
            BlacklistRequests = World.Create<NosCore.GameObject.Services.BlackListService.BlacklistRequestService>();
            CharacterDao = World.Freeze<Mock<IDao<CharacterDto, long>>>();
            BlackListController = World.Create<NosCore.GameObject.Services.BlackListService.BlacklistService>();
            BlackListHttpClient.Setup(s => s.GetBlacklistedAsync(It.IsAny<long>()))
                .Returns((long id) => BlackListController.GetBlacklistedListAsync(id));
            BlackListHttpClient.Setup(s => s.DeleteAsync(It.IsAny<Guid>()))
                .Callback((Guid id) => Task.FromResult(BlackListController.UnblacklistAsync(id)));
        }

        [TestMethod]
        public async Task DeletingBlacklistedPlayerWhenDisconnectedShouldSucceed()
        {
            await new Spec("Deleting blacklisted player when disconnected should succeed")
                .Given(TargetPlayerIsDisconnected)
                .AndAsync(CharacterHasBlockedDisconnectedTarget)
                .WhenAsync(DeletingFromBlacklist)
                .Then(BlacklistShouldBeEmpty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DeletingBlacklistedPlayerShouldSucceed()
        {
            await new Spec("Deleting blacklisted player should succeed")
                .GivenAsync(TargetPlayerIsOnline)
                .AndAsync(CharacterHasBlockedTarget)
                .WhenAsync(DeletingTargetFromBlacklist)
                .Then(BlacklistShouldBeEmpty)
                .And(TheBlacklistShouldBeReloaded)
                .ExecuteAsync();
        }

        private void TheBlacklistShouldBeReloaded()
        {
            var characterId = Session.Character.CharacterId;
            BlacklistCache.Verify(s => s.RefreshAsync(It.Is<PlayerComponentBundle>(c => c.CharacterId == characterId)), Times.Once);
        }

        [TestMethod]
        public async Task DeletingNonBlacklistedPlayerShouldShowError()
        {
            await new Spec("Deleting non blacklisted player should show error")
                .GivenAsync(TargetPlayerIsOnline)
                .WhenAsync(DeletingTargetFromBlacklist)
                .Then(ShouldReceiveNotInBlacklistMessage)
                .ExecuteAsync();
        }

        private ClientSession TargetSession;
        private long TargetCharacterId = 2;

        private void TargetPlayerIsDisconnected()
        {
            var list = new List<CharacterDto>
            {
                CharacterMapping.Save(Session.Character),
                new() { CharacterId = 2, Name = "test" }
            };
            CharacterDao.Setup(s => s.FirstOrDefaultAsync(It.IsAny<Expression<Func<CharacterDto, bool>>>()))
                .Returns((Expression<Func<CharacterDto, bool>> exp) => Task.FromResult<CharacterDto?>(list.FirstOrDefault(exp.Compile())));
        }

        private async Task TargetPlayerIsOnline()
        {
            TargetSession = await World.CreateSessionAsync();
            TargetCharacterId = TargetSession.Character.CharacterId;
            var list = new List<CharacterDto>
            {
                CharacterMapping.Save(Session.Character),
                CharacterMapping.Save(TargetSession.Character)
            };
            CharacterDao.Setup(s => s.FirstOrDefaultAsync(It.IsAny<Expression<Func<CharacterDto, bool>>>()))
                .Returns((Expression<Func<CharacterDto, bool>> exp) => Task.FromResult<CharacterDto?>(list.FirstOrDefault(exp.Compile())));
        }

        private async Task CharacterHasBlockedDisconnectedTarget()
        {
            var targetGuid = Guid.NewGuid();
            await CharacterRelationDao.TryInsertOrUpdateAsync(new[]
            {
                new CharacterRelationDto
                {
                    RelatedCharacterId = 2,
                    CharacterRelationId = targetGuid,
                    CharacterId = Session.Character.CharacterId,
                    RelationType = CharacterRelationType.Blocked
                }
            }).OrThrowAsync();
        }

        private async Task CharacterHasBlockedTarget()
        {
            var targetGuid = Guid.NewGuid();
            await CharacterRelationDao.TryInsertOrUpdateAsync(new[]
            {
                new CharacterRelationDto
                {
                    RelatedCharacterId = TargetSession.Character.CharacterId,
                    CharacterRelationId = targetGuid,
                    CharacterId = Session.Character.CharacterId,
                    RelationType = CharacterRelationType.Blocked
                }
            }).OrThrowAsync();
        }

        private async Task DeletingFromBlacklist()
        {
            await BlacklistRequests.UnblacklistAsync(Session, 2);
        }

        private async Task DeletingTargetFromBlacklist()
        {
            await BlacklistRequests.UnblacklistAsync(Session, TargetCharacterId);
        }

        private void BlacklistShouldBeEmpty()
        {
            Assert.IsFalse(CharacterRelationDao.LoadAll().Any());
        }

        private void ShouldReceiveNotInBlacklistMessage()
        {
            var lastpacket = ((InfoPacket?)Session.LastPackets.FirstOrDefault(s => s is InfoPacket)).NotNull();
            Assert.AreEqual(World.GameLanguageLocalizer[LanguageKey.NOT_IN_BLACKLIST, Session.Account.Language], lastpacket.Message);
        }
    }
}
