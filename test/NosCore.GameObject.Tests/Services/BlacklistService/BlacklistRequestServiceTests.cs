//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Ecs;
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

namespace NosCore.GameObject.Tests.Services.BlacklistService
{
    [TestClass]
    public class BlacklistRequestServiceTests
    {
        private TestWorld World;
        private NosCore.GameObject.Services.BlackListService.BlacklistRequestService BlacklistRequests;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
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
            BlacklistCache = World.Freeze<Mock<IBlacklistCacheService>>();
            BlacklistRequests = World.Create<NosCore.GameObject.Services.BlackListService.BlacklistRequestService>();
            World.PubSubHub.Setup(s => s.GetSubscribersAsync())
                .ReturnsAsync(new List<Subscriber>(){
                    new Subscriber
                    {
                        ChannelId = 1, ConnectedCharacter = new Character { Id = Session.Character.CharacterId }
                    }
                });
        }

        [TestMethod]
        public async Task BlacklistingDisconnectedPlayerShouldNotCreateRelation()
        {
            await new Spec("Blacklisting disconnected player should not create relation")
                .WhenAsync(BlacklistingDisconnectedCharacter)
                .ThenAsync(NoBlockedRelationShouldExist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BlacklistingConnectedPlayerShouldCreateRelation()
        {
            await new Spec("Blacklisting connected player should create relation")
                .GivenAsync(TargetIsOnline)
                .WhenAsync(BlacklistingTargetCharacter)
                .ThenAsync(BlockedRelationShouldExist)
                .And(TheBlacklistShouldBeReloaded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BlockingAPlayerCancelsInvitationsBeforeConfirmingTheBlock()
        {
            await TargetIsOnline();
            var player = Session.Character;
            var target = TargetSession.Character;
            player.GroupRequestCharacterIds[target.CharacterId] = new(player, target);
            target.GroupRequestCharacterIds[player.CharacterId] = new(target, player);
            BlacklistCache.Setup(s => s.RefreshAsync(It.IsAny<PlayerComponentBundle>()))
                .Callback(() =>
                {
                    Assert.IsEmpty(player.GroupRequestCharacterIds);
                    Assert.IsEmpty(target.GroupRequestCharacterIds);
                    Assert.IsFalse(Session.LastPackets.OfType<InfoiPacket>().Any(p => p.Message == Game18NConstString.CharacterBlacklisted));
                })
                .ReturnsAsync([new CharacterRelationStatus { CharacterId = target.CharacterId }]);

            await BlacklistingTargetCharacter();

            TheBlacklistShouldBeReloaded();
            TheCharacterIsTold_(Game18NConstString.CharacterBlacklisted);
        }

        [TestMethod]
        public async Task BlacklistingAFriendIsRefused()
        {
            await new Spec("Blacklisting a friend is refused")
                .Given(TheBlacklistAnswers_, LanguageKey.CANT_BLOCK_FRIEND)
                .WhenAsync(BlacklistingDisconnectedCharacter)
                .Then(TheCharacterIsTold_, Game18NConstString.CannotBlackListFriend)
                .And(TheBlacklistShouldNotBeReloaded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BlacklistingAFamilyMemberIsRefused()
        {
            await new Spec("Blacklisting a family member is refused")
                .Given(TheBlacklistAnswers_, LanguageKey.CANT_BLOCK_FAMILY_MEMBER)
                .WhenAsync(BlacklistingDisconnectedCharacter)
                .Then(TheCharacterIsTold_, Game18NConstString.CannotBlackListFamily)
                .And(TheBlacklistShouldNotBeReloaded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BlacklistingTwiceIsRefused()
        {
            await new Spec("Blacklisting twice is refused")
                .Given(TheBlacklistAnswers_, LanguageKey.ALREADY_BLACKLISTED)
                .WhenAsync(BlacklistingDisconnectedCharacter)
                .Then(TheCharacterIsTold_, Game18NConstString.CharacterAlreadyBlacklisted)
                .And(TheBlacklistShouldNotBeReloaded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFullBlacklistIsExplained()
        {
            await new Spec("A full blacklist is explained")
                .Given(TheBlacklistAnswers_, LanguageKey.BLACKLIST_FULL)
                .WhenAsync(BlacklistingDisconnectedCharacter)
                .Then(TheCharacterIsTold_, Game18NConstString.MaximumBlacklistReached)
                .And(TheBlacklistShouldNotBeReloaded)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task BlacklistingSomeoneWithdrawsEveryOpenInvite(bool theOneWhoAskedBlacklists)
        {
            await TargetIsOnline();
            var (inviter, invited) = theOneWhoAskedBlacklists
                ? (Session.Character, TargetSession.Character)
                : (TargetSession.Character, Session.Character);
            const long somebodyElse = 99;
            foreach (var id in new[] { invited.CharacterId, somebodyElse })
            {
                inviter.GroupRequestCharacterIds[id] = new(inviter, invited);
                inviter.FamilyRequestCharacterIds[id] = 1;
                inviter.MinilandInviteCharacterIds[id] = id;
                inviter.TimeSpaceInviteRooms[id] = Guid.NewGuid();
                inviter.ExchangeRequestCharacterIds[id] = World.Clock.GetCurrentInstant();
                inviter.ReturnPointShareCharacterIds[id] = id;
                inviter.Group.Invited[id] = 0;
            }

            await BlacklistingTargetCharacter();

            foreach (var open in new IEnumerable<long>[]
                     {
                         inviter.GroupRequestCharacterIds.Keys, inviter.FamilyRequestCharacterIds.Keys, inviter.MinilandInviteCharacterIds.Keys,
                         inviter.TimeSpaceInviteRooms.Keys, inviter.ExchangeRequestCharacterIds.Keys, inviter.ReturnPointShareCharacterIds.Keys,
                         inviter.Group.Invited.Keys
                     })
            {
                CollectionAssert.AreEqual(new[] { somebodyElse }, open.ToArray());
            }
        }

        [TestMethod]
        public async Task BlacklistingSomeoneWhoChangedChannelWithdrawsTheirInvite()
        {
            await TargetIsOnline();
            Session.Character.FamilyRequestCharacterIds[TargetSession.Character.CharacterId] = 1;
            World.SessionRegistry.Unregister(TargetSession.ConnectedChannel.Id);

            await BlacklistingTargetCharacter();

            Assert.IsTrue(Session.Character.FamilyRequestCharacterIds.IsEmpty);
        }

        [TestMethod]
        [DataRow(GroupType.Group, Game18NConstString.CannotBlackListGroup)]
        [DataRow(GroupType.Team, Game18NConstString.CannotBlackListTeam)]
        public async Task AMemberOfTheSameGroupCannotBeBlacklisted(GroupType type, Game18NConstString message)
        {
            await new Spec("A party or raid team member cannot be blacklisted")
                .GivenAsync(TargetIsOnline)
                .And(TheTargetIsInTheSessionsGroupOf_, type)
                .WhenAsync(BlacklistingTargetCharacter)
                .Then(TheCharacterIsTold_, message)
                .And(TheBlacklistShouldNotBeAsked)
                .ExecuteAsync();
        }

        private void TheTargetIsInTheSessionsGroupOf_(GroupType type)
        {
            Session.Character.Group = new NosCore.GameObject.Services.GroupService.Group(type, World.SessionGroupFactory);
            Session.Character.Group.JoinGroup(Session.Character);
            Session.Character.Group.JoinGroup(TargetSession.Character);
        }

        private void TheBlacklistShouldNotBeAsked() =>
            World.BlacklistHub.Verify(s => s.AddBlacklistAsync(It.IsAny<BlacklistRequest>()), Times.Never);

        private void TheBlacklistAnswers_(LanguageKey answer) =>
            World.BlacklistHub.Setup(s => s.AddBlacklistAsync(It.IsAny<BlacklistRequest>())).ReturnsAsync(answer);

        private void TheCharacterIsTold_(Game18NConstString message) =>
            Assert.AreEqual(message, Session.LastPackets.OfType<InfoiPacket>().Single().Message);

        private void TheBlacklistShouldNotBeReloaded() =>
            BlacklistCache.Verify(s => s.RefreshAsync(It.IsAny<PlayerComponentBundle>()), Times.Never);

        private ClientSession TargetSession;
        private Mock<IBlacklistCacheService> BlacklistCache;

        private void TheBlacklistShouldBeReloaded()
        {
            var characterId = Session.Character.CharacterId;
            BlacklistCache.Verify(s => s.RefreshAsync(It.Is<PlayerComponentBundle>(c => c.CharacterId == characterId)), Times.Once);
        }

        private async Task TargetIsOnline()
        {
            TargetSession = await World.CreateSessionAsync();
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
            var blacklist = World.Create<NosCore.GameObject.Services.BlackListService.BlacklistService>();
            World.BlacklistHub.Setup(s => s.AddBlacklistAsync(It.IsAny<BlacklistRequest>()))
                .Returns(blacklist.BlacklistPlayerAsync(Session.Character.CharacterId, TargetSession.Character.VisualId));
        }

        private async Task BlacklistingDisconnectedCharacter()
        {
            await BlacklistRequests.BlacklistAsync(Session, new BlInsPacket { CharacterId = 2 });
        }

        private async Task BlacklistingTargetCharacter()
        {
            await BlacklistRequests.BlacklistAsync(Session, new BlInsPacket { CharacterId = TargetSession.Character.CharacterId });
        }

        private async Task NoBlockedRelationShouldExist()
        {
            var characterId = Session.Character.CharacterId;
            var result = await World.CharacterRelationDao.FirstOrDefaultAsync(s =>
                characterId == s.CharacterId &&
                s.RelationType == CharacterRelationType.Blocked);
            Assert.IsNull(result);
        }

        private async Task BlockedRelationShouldExist()
        {
            var characterId = Session.Character.CharacterId;
            var targetCharacterId = TargetSession.Character.CharacterId;
            var result = await World.CharacterRelationDao.FirstOrDefaultAsync(s =>
                characterId == s.CharacterId &&
                targetCharacterId == s.RelatedCharacterId &&
                s.RelationType == CharacterRelationType.Blocked);
            Assert.IsNotNull(result);
        }
    }
}
