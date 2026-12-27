//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.InterChannelCommunication.Hubs.FriendHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.PacketHandlers.Miniland;
using NosCore.Packets.ClientPackets.Miniland;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Data.Enumerations.Map;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using Microsoft.Extensions.Logging;
using SpecLight;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Character = NosCore.Data.WebApi.Character;

namespace NosCore.PacketHandlers.Tests.Miniland
{
    [TestClass]
    public class MJoinPacketHandlerTests
    {
        private TestWorld World;
        private static readonly ILogger<MJoinPacketHandlerTests> Logger = new Mock<ILogger<MJoinPacketHandlerTests>>().Object;
        private Mock<IPubSubHub> ConnectedAccountHttpClient => World.PubSubHub;
        private Mock<IFriendHub> FriendHttpClient => World.FriendHub;
        private Mock<IMinilandService> MinilandProvider;
        private Mock<IMinilandRegistry> Minilands;
        private MJoinPacketHandler MjoinPacketHandler;
        private ClientSession Session;
        private ClientSession TargetSession;
        private Mock<IMapChangeService> MapChangeService;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            TargetSession = await World.CreateSessionAsync();
            MinilandProvider = World.Freeze<Mock<IMinilandService>>();
            Minilands = World.Freeze<Mock<IMinilandRegistry>>();
            MapChangeService = World.Freeze<Mock<IMapChangeService>>();
            World.UseReal<IMinilandVisitService, MinilandVisitService>();
            MjoinPacketHandler = World.Create<MJoinPacketHandler>();
        }

        [TestMethod]
        public async Task JoinNonConnectedPlayerShouldFail()
        {
            await new Spec("Join non connected player should fail")
                .WhenAsync(JoiningNonConnectedPlayer)
                .Then(TheMinilandShouldNotBeAccessible)
                .And(MapShouldNotChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task JoinNonFriendShouldFail()
        {
            await new Spec("Join non friend should fail")
                .WhenAsync(JoiningNonFriend)
                .Then(MapShouldNotChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task JoinClosedMinilandShouldFail()
        {
            await new Spec("Join closed miniland should fail")
                .Given(TargetIsFriend)
                .And(MinilandIsLocked)
                .WhenAsync(JoiningTargetMiniland)
                .Then(ShouldReceiveMinilandLockedMessage)
                .And(MapShouldNotChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task JoinOpenMinilandShouldSucceed()
        {
            await new Spec("Join open miniland should succeed")
                .Given(TargetIsFriend)
                .And(MinilandIsOpen)
                .WhenAsync(JoiningTargetMiniland)
                .Then(MapShouldChangeToMiniland)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task AVisitorArrivingAsTheMinilandIsLockedGoesBack(bool invited)
        {
            await new Spec("A visitor still on the way when the owner locks the miniland is sent back and told why")
                .Given(TargetIsFriend)
                .And(TheVisitorIsInvited_, invited)
                .And(MinilandIsOpen)
                .And(TheOwnerLocksItWhileTheVisitorIsOnTheWay)
                .WhenAsync(JoiningTargetMiniland)
                .Then(TheVisitorShouldBeSentBack)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task JoiningAnOwnerWhoIsLeavingTheGameIsRefused(bool invited)
        {
            await new Spec("Joining the miniland of an owner who is just leaving the game is refused")
                .Given(TargetIsFriend)
                .And(TheVisitorIsInvited_, invited)
                .WhenAsync(JoiningTargetMiniland)
                .Then(TheMinilandShouldNotBeAccessible)
                .And(MapShouldNotChange)
                .ExecuteAsync();
        }

        private void TheVisitorIsInvited_(bool invited)
        {
            if (invited)
            {
                TargetSession.Character.MinilandInviteCharacterIds.TryAdd(Session.Character.CharacterId, Session.Character.CharacterId);
            }
        }

        private void TheOwnerLocksItWhileTheVisitorIsOnTheWay() =>
            MapChangeService.Setup(m => m.ChangeMapInstanceAsync(Session, World.MinilandId, It.IsAny<int?>(), It.IsAny<int?>()))
                .Callback(() =>
                {
                    Session.Character.MapInstanceId = World.MinilandId;
                    MinilandIs_(MinilandState.Lock);
                })
                .Returns(Task.CompletedTask);

        private void TheVisitorShouldBeSentBack() =>
            MapChangeService.Verify(m => m.ChangeMapAsync(Session, It.IsAny<short>(), It.IsAny<short>(), It.IsAny<short>(),
                It.Is<InfoiPacket>(p => p.Message == Game18NConstString.KickOwnerClosedTheMiniland)), Times.Once);

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task JoiningAFullMinilandIsRefused(bool invited)
        {
            await new Spec("Nobody more is let into a miniland that already holds all the visitors it can")
                .Given(TargetIsFriend)
                .And(TheVisitorIsInvited_, invited)
                .And(MinilandIsOpen)
                .And(TheMinilandIsFull)
                .WhenAsync(JoiningTargetMiniland)
                .Then(TheVisitorShouldReadItIsFull)
                .And(MapShouldNotChange)
                .ExecuteAsync();
        }

        private void TheMinilandIsFull() => _miniland.MaxVisitors = 0;

        private void TheVisitorShouldReadItIsFull() =>
            Assert.AreEqual(Game18NConstString.MinilandFull, Session.LastPackets.OfType<InfoiPacket>().Single().Message);

        [TestMethod]
        public async Task JoinPrivateMinilandAsFriendShouldSucceed()
        {
            await new Spec("Join private miniland as friend should succeed")
                .Given(TargetIsFriend)
                .And(MinilandIsPrivate)
                .WhenAsync(JoiningTargetMiniland)
                .Then(MapShouldChangeToMiniland)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task JoinPrivateMinilandWhenBlockedShouldFail()
        {
            await new Spec("Join private miniland when blocked should fail")
                .Given(TargetHasBlockedSession)
                .And(MinilandIsPrivate)
                .WhenAsync(JoiningTargetMiniland)
                .Then(ShouldReceiveMinilandLockedMessage)
                .And(MapShouldNotChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task JoinFromATimeSpaceShouldFail()
        {
            await new Spec("Joining a friend's miniland from inside a time-space is refused")
                .Given(TargetIsFriend)
                .And(MinilandIsOpen)
                .And(CharacterIsInAn_, MapInstanceType.TimeSpaceInstance)
                .WhenAsync(JoiningTargetMiniland)
                .Then(MapShouldNotChange)
                .And(ShouldBeToldItCannotBeUsedHere)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task JoinFromAnArenaShouldFail()
        {
            await new Spec("Joining a friend's miniland from inside an arena is refused")
                .Given(TargetIsFriend)
                .And(MinilandIsOpen)
                .And(CharacterIsInAn_, MapInstanceType.ArenaInstance)
                .WhenAsync(JoiningTargetMiniland)
                .Then(MapShouldNotChange)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task JoinFromAnotherMinilandShouldSucceed()
        {
            await new Spec("Joining a friend's miniland from another miniland still works")
                .Given(TargetIsFriend)
                .And(MinilandIsOpen)
                .And(CharacterIsInAn_, MapInstanceType.NormalInstance)
                .And(CharacterIsInAMiniland)
                .WhenAsync(JoiningTargetMiniland)
                .Then(MapShouldChangeToMiniland)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AShopkeeperIsToldToCloseTheShopFirst()
        {
            await new Spec("Joining a miniland while keeping a private shop is refused with a line saying so")
                .Given(TargetIsFriend)
                .And(MinilandIsOpen)
                .And(CharacterIs_, OccupationState.KeepingShop)
                .WhenAsync(JoiningTargetMiniland)
                .Then(MapShouldNotChange)
                .And(ShouldBeToldToCloseTheShop)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATradingPlayerStaysInTheTrade()
        {
            await new Spec("Joining a miniland while trading changes nothing")
                .Given(TargetIsFriend)
                .And(MinilandIsOpen)
                .And(CharacterIs_, OccupationState.Trading)
                .WhenAsync(JoiningTargetMiniland)
                .Then(MapShouldNotChange)
                .ExecuteAsync();
        }

        private void CharacterIs_(OccupationState occupation) => Session.Character.Occupation = occupation;

        private void ShouldBeToldToCloseTheShop() =>
            Assert.AreEqual(Game18NConstString.CannotMinilandInShop, Session.LastPackets.OfType<InfoiPacket>().Single().Message);

        private void CharacterIsInAn_(MapInstanceType type)
        {
            Session.Character.MapInstance.MapInstanceType = type;
        }

        private void CharacterIsInAMiniland()
        {
            var mapInstanceId = Session.Character.MapInstance.MapInstanceId;
            MinilandProvider.Setup(s => s.GetMinilandFromMapInstanceId(mapInstanceId))
                .Returns(new GameObject.Services.MinilandService.Miniland { MapInstanceId = mapInstanceId });
        }

        private void ShouldBeToldItCannotBeUsedHere()
        {
            var sayi = Session.LastPackets.OfType<SayiPacket>().LastOrDefault();
            Assert.AreEqual(Game18NConstString.CanNotBeUsedHere, sayi?.Message);
        }

        private void TargetIsFriend()
        {
            ConnectedAccountHttpClient.Setup(s => s.GetSubscribersAsync())
                .ReturnsAsync(new List<Subscriber>()
                {
                    new Subscriber
                    {
                        ChannelId = 1, ConnectedCharacter = new Character { Id = TargetSession.Character.CharacterId }
                    },
                    new Subscriber
                    {
                        ChannelId = 1, ConnectedCharacter = new Character { Id = Session.Character.CharacterId }
                    }
                });
            FriendHttpClient.Setup(s => s.GetFriendsAsync(It.IsAny<long>())).ReturnsAsync(new List<CharacterRelationStatus>
            {
                new()
                {
                    CharacterId = TargetSession.Character.CharacterId,
                    IsConnected = true,
                    CharacterName = TargetSession.Character.Name,
                    RelationType = CharacterRelationType.Friend
                }
            });
        }

        private void TargetHasBlockedSession()
        {
            ConnectedAccountHttpClient.Setup(s => s.GetSubscribersAsync())
                .ReturnsAsync(new List<Subscriber>()
                {
                    new Subscriber
                    {
                        ChannelId = 1, ConnectedCharacter = new Character { Id = TargetSession.Character.CharacterId }
                    },
                    new Subscriber
                    {
                        ChannelId = 1, ConnectedCharacter = new Character { Id = Session.Character.CharacterId }
                    }
                });
            FriendHttpClient.Setup(s => s.GetFriendsAsync(It.IsAny<long>())).ReturnsAsync(new List<CharacterRelationStatus>
            {
                new()
                {
                    CharacterId = TargetSession.Character.CharacterId,
                    IsConnected = true,
                    CharacterName = TargetSession.Character.Name,
                    RelationType = CharacterRelationType.Blocked
                }
            });
        }

        private void MinilandIsLocked()
        {
            MinilandIs_(MinilandState.Lock);
        }

        private GameObject.Services.MinilandService.Miniland _miniland;

        private void MinilandIs_(MinilandState state)
        {
            _miniland ??= new GameObject.Services.MinilandService.Miniland { MapInstanceId = World.MinilandId };
            _miniland.State = state;
            Minilands.Setup(s => s.GetByCharacterId(It.IsAny<long>())).Returns(_miniland);
        }

        private void MinilandIsOpen()
        {
            MinilandIs_(MinilandState.Open);
        }

        private void MinilandIsPrivate()
        {
            MinilandIs_(MinilandState.Private);
        }

        private async Task JoiningNonConnectedPlayer()
        {
            var mjoinPacket = new MJoinPacket
            {
                VisualId = 50,
                Type = VisualType.Player
            };
            await MjoinPacketHandler.ExecuteAsync(mjoinPacket, Session);
        }

        private async Task JoiningNonFriend()
        {
            var mjoinPacket = new MJoinPacket
            {
                VisualId = TargetSession.Character.CharacterId,
                Type = VisualType.Player
            };
            await MjoinPacketHandler.ExecuteAsync(mjoinPacket, Session);
        }

        private async Task JoiningTargetMiniland()
        {
            var mjoinPacket = new MJoinPacket
            {
                VisualId = TargetSession.Character.CharacterId,
                Type = VisualType.Player
            };
            await MjoinPacketHandler.ExecuteAsync(mjoinPacket, Session);
        }

        private void MapShouldNotChange()
        {
            MapChangeService.Verify(x => x.ChangeMapInstanceAsync(Session, World.MinilandId, 5, 8), Times.Never);
        }

        private void MapShouldChangeToMiniland()
        {
            MapChangeService.Verify(x => x.ChangeMapInstanceAsync(Session, World.MinilandId, 5, 8), Times.Once);
        }

        private void TheMinilandShouldNotBeAccessible() =>
            Assert.AreEqual(Game18NConstString.CannotFindOppositeNumber, Session.LastPackets.OfType<InfoiPacket>().Single().Message);

        private void ShouldReceiveMinilandLockedMessage()
        {
            var lastpacket = (InfoiPacket?)Session.LastPackets.FirstOrDefault(s => s is InfoiPacket);
            Assert.AreEqual(Game18NConstString.MinilandLocked, lastpacket?.Message);
        }
    }
}
