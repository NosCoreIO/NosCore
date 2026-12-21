//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using AutoFixture;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.FamilyHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.PacketHandlers.Family;
using NosCore.Packets.ClientPackets.Commands;
using NosCore.Packets.ClientPackets.Families;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.AutoFixture;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FamilyAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;
using FamilyQuestObjective = NosCore.Data.Enumerations.Family.FamilyQuestObjective;
using FamilyLogType = NosCore.Data.Enumerations.Family.FamilyLogType;
using FamilyRight = NosCore.Data.Enumerations.Family.FamilyRight;

namespace NosCore.PacketHandlers.Tests.Family
{
    [TestClass]
    public class FAuthPacketHandlerTests
    {
        private TestWorld World;
        private const long FamilyId = 42;
        private ClientSession _head;
        private long _headId;
        private Mock<IFamilyService> _familyService;
        private Mock<IPubSubHub> _pubSubHub;
        private readonly List<IMessage> _published = new();
        private GameObject.Services.FamilyService.Family _family;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.UseReal<IFamilyMembershipService, FamilyMembershipService>();
            _familyService = World.Freeze<Mock<IFamilyService>>();
            _pubSubHub = World.PubSubHub;
            _head = await World.CreateSessionAsync();
            _headId = _head.Character.CharacterId;
            _family = new GameObject.Services.FamilyService.Family
            {
                FamilyId = FamilyId,
                Name = "Testers",
                MaxSize = 50,
                Members = new List<FamilyCharacterDto>
                {
                    new() { FamilyId = FamilyId, CharacterId = _headId, Authority = FamilyAuthority.Head },
                    new() { FamilyId = FamilyId, CharacterId = 7, Authority = FamilyAuthority.Member }
                }
            };
            _head.Character.Family = _family;
            _pubSubHub.Setup(s => s.SendMessageAsync(It.IsAny<IMessage>())).Callback<IMessage>(_published.Add).ReturnsAsync(true);
            _familyService.Setup(s => s.UpdateAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<FamilyChange?>(), It.IsAny<IReadOnlyList<FamilyMemberChange>>())).ReturnsAsync(true);
        }

        [TestMethod]
        public async Task TheHeadLetsKeepersInvite()
        {
            await World.Create<FAuthPacketHandler>()
                .ExecuteAsync(new FAuthPacket { MemberType = Packets.Enumerations.FamilyAuthority.Manager, AuthorityId = 0, Value = 1 }, _head);

            Assert.IsTrue(_family.ManagerCanInvite);
            _familyService.Verify(s => s.UpdateAsync(FamilyId, _headId, new FamilyChange { ManagerCanInvite = true },
                It.Is<IReadOnlyList<FamilyMemberChange>>(members => members.Count == 0)), Times.Once);
            Assert.AreEqual(FamilyId, ((FamilyChangedData)_published.Single()).FamilyId);
        }

        [TestMethod]
        public async Task OnlyTheHeadChangesPermissions()
        {
            _family.Members = new List<FamilyCharacterDto>
            {
                new() { FamilyId = FamilyId, CharacterId = _headId, Authority = FamilyAuthority.Assistant }
            };

            await World.Create<FAuthPacketHandler>()
                .ExecuteAsync(new FAuthPacket { MemberType = Packets.Enumerations.FamilyAuthority.Manager, AuthorityId = 0, Value = 1 }, _head);

            Assert.IsFalse(_family.ManagerCanInvite);
            _familyService.Verify(s => s.UpdateAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<FamilyChange?>(), It.IsAny<IReadOnlyList<FamilyMemberChange>>()), Times.Never);
        }

        private Task SetRight(Packets.Enumerations.FamilyAuthority memberType, byte authorityId, byte value) =>
            World.Create<FAuthPacketHandler>()
                .ExecuteAsync(new FAuthPacket { MemberType = memberType, AuthorityId = authorityId, Value = value }, _head);

        [TestMethod]
        public async Task TheHeadSetsEveryKeeperRight()
        {
            await SetRight(Packets.Enumerations.FamilyAuthority.Manager, 1, 1);
            await SetRight(Packets.Enumerations.FamilyAuthority.Manager, 2, 1);
            await SetRight(Packets.Enumerations.FamilyAuthority.Manager, 3, 1);
            await SetRight(Packets.Enumerations.FamilyAuthority.Manager, 4, 2);

            Assert.IsTrue(_family.ManagerCanNotice);
            Assert.IsTrue(_family.ManagerCanShout);
            Assert.IsTrue(_family.ManagerCanGetHistory);
            Assert.AreEqual(FamilyAuthorityType.ALL, _family.ManagerAuthorityType);
            Assert.AreEqual(4, _published.Count);
        }

        [TestMethod]
        public async Task TheHeadSetsEveryMemberRight()
        {
            await SetRight(Packets.Enumerations.FamilyAuthority.Member, 0, 1);
            await SetRight(Packets.Enumerations.FamilyAuthority.Member, 1, 1);

            Assert.IsTrue(_family.MemberCanGetHistory);
            Assert.AreEqual(FamilyAuthorityType.PUT, _family.MemberAuthorityType);
            _familyService.Verify(s => s.UpdateAsync(FamilyId, _headId, new FamilyChange { MemberAuthorityType = FamilyAuthorityType.PUT },
                It.IsAny<IReadOnlyList<FamilyMemberChange>>()), Times.Once);
        }

        [TestMethod]
        public async Task AZeroValueTakesARightAway()
        {
            _family.ManagerCanShout = true;

            await SetRight(Packets.Enumerations.FamilyAuthority.Manager, 2, 0);

            Assert.IsFalse(_family.ManagerCanShout);
        }

        [TestMethod]
        public async Task AnUnknownRightChangesNothing()
        {
            await SetRight(Packets.Enumerations.FamilyAuthority.Member, 5, 1);
            await SetRight(Packets.Enumerations.FamilyAuthority.Head, 0, 1);

            _familyService.Verify(s => s.UpdateAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<FamilyChange?>(), It.IsAny<IReadOnlyList<FamilyMemberChange>>()), Times.Never);
            Assert.AreEqual(0, _published.Count);
        }

        [TestMethod]
        public async Task ARightChangeIsLoggedInTheFamilyHistory()
        {
            var log = World.Freeze<Mock<IFamilyLogService>>();

            var name = _head.Character.Name;

            await SetRight(Packets.Enumerations.FamilyAuthority.Manager, 1, 1);

            log.Verify(s => s.AddAsync(FamilyId, FamilyLogType.RightChanged, name,
                (byte)Packets.Enumerations.FamilyAuthority.Manager, (byte)FamilyRight.Notice, (byte)1), Times.Once);
        }

        [TestMethod]
        public async Task AMemberRightIsLoggedUnderTheHistorysOwnNumber()
        {
            var log = World.Freeze<Mock<IFamilyLogService>>();

            var name = _head.Character.Name;

            await SetRight(Packets.Enumerations.FamilyAuthority.Member, 0, 1);
            await SetRight(Packets.Enumerations.FamilyAuthority.Member, 1, 2);

            log.Verify(s => s.AddAsync(FamilyId, FamilyLogType.RightChanged, name,
                (byte)Packets.Enumerations.FamilyAuthority.Member, (byte)FamilyRight.History, (byte)1), Times.Once);
            log.Verify(s => s.AddAsync(FamilyId, FamilyLogType.RightChanged, name,
                (byte)Packets.Enumerations.FamilyAuthority.Member, (byte)FamilyRight.Warehouse, (byte)2), Times.Once);
        }

        [TestMethod]
        public async Task ARightTheMasterRefusesOnlyRefreshesTheHead()
        {
            var log = World.Freeze<Mock<IFamilyLogService>>();
            _familyService.Setup(s => s.UpdateAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<FamilyChange?>(), It.IsAny<IReadOnlyList<FamilyMemberChange>>())).ReturnsAsync(false);

            await SetRight(Packets.Enumerations.FamilyAuthority.Manager, 1, 1);

            Assert.IsFalse(_family.ManagerCanNotice);
            var refresh = (FamilyChangedData)_published.Single();
            Assert.AreEqual(FamilyId, refresh.FamilyId);
            CollectionAssert.AreEqual(new List<long> { _headId }, refresh.CharacterIds);
            log.Verify(s => s.AddAsync(It.IsAny<long>(), It.IsAny<FamilyLogType>(), It.IsAny<object[]>()), Times.Never);
        }
    }
}
