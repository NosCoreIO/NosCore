//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.Data.Dto;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.PacketHandlers.Family;
using NosCore.Packets.ClientPackets.Commands;
using NosCore.Packets.ClientPackets.Families;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using System.Threading.Tasks;
using FamilyAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;
using FamilyMemberRank = NosCore.Data.Enumerations.Family.FamilyMemberRank;

namespace NosCore.PacketHandlers.Tests.Family
{
    // The rules are tested on FamilyManagementService and FamilyFoundationService; these check that each packet reaches it.
    [TestClass]
    public class FamilyManagementHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IFamilyManagementService> Management;
        private Mock<IFamilyFoundationService> Foundation;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Session.Character.Family = new GameObject.Services.FamilyService.Family
            {
                Name = "Testers",
                Members = [new FamilyCharacterDto { CharacterId = Session.Character.CharacterId, Authority = FamilyAuthority.Head }]
            };
            Management = World.Freeze<Mock<IFamilyManagementService>>();
            Foundation = World.Freeze<Mock<IFamilyFoundationService>>();
        }

        [TestMethod]
        public async Task TheNpcOffersToFoundAFamily()
        {
            await World.Create<FamilyStartOrDisbandHandler>()
                .HandleAsync(Session, null, new NrunPacket { Runner = NrunRunnerType.FamilyStartOrDisband, Type = 0 });

            Foundation.Verify(s => s.OfferCreationAsync(Session), Times.Once);
            Foundation.Verify(s => s.OfferDisbandAsync(Session), Times.Never);
        }

        [TestMethod]
        public async Task TheNpcOffersToDisbandTheFamily()
        {
            await World.Create<FamilyStartOrDisbandHandler>()
                .HandleAsync(Session, null, new NrunPacket { Runner = NrunRunnerType.FamilyStartOrDisband, Type = 1 });

            Foundation.Verify(s => s.OfferDisbandAsync(Session), Times.Once);
            Foundation.Verify(s => s.OfferCreationAsync(Session), Times.Never);
        }

        [TestMethod]
        public async Task TheNameGivenFoundsTheFamily()
        {
            await World.Create<CreateFamilyPacketHandler>()
                .ExecuteAsync(new CreateFamilyPacket { FamilyName = "Testers" }, Session);

            Foundation.Verify(s => s.CreateAsync(Session, "Testers"), Times.Once);
        }

        [TestMethod]
        public async Task ConfirmingTheDisbandDisbands()
        {
            await World.Create<FamilyDisbandPacketHandler>().ExecuteAsync(new Packets.ClientPackets.Families.FamilyDismissPacket(), Session);

            Foundation.Verify(s => s.DisbandAsync(Session), Times.Once);
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow("Former")]
        public async Task NamingADeputyPassesTheOneItReplaces(string? replacedName)
        {
            await World.Create<FamilyDeputyPacketHandler>()
                .ExecuteAsync(new FamilyDeputyPacket { CharacterName = "Buddy", ReplacedCharacterName = replacedName }, Session);

            Management.Verify(s => s.ChangeDeputyAsync(Session, "Buddy", replacedName), Times.Once);
        }

        [TestMethod]
        public async Task NamingAKeeperAsksForTheKeeperAuthority()
        {
            await World.Create<FamilyKeeperPacketHandler>()
                .ExecuteAsync(new FamilyKeeperPacket { ActionWord = "Appointment", CharacterName = "Buddy" }, Session);

            Management.Verify(s => s.ChangeAuthorityAsync(Session, "Buddy", FamilyAuthority.Manager), Times.Once);
        }

        [TestMethod]
        public async Task DismissingAKeeperTakesTheRankBack()
        {
            await World.Create<FamilyKeeperPacketHandler>()
                .ExecuteAsync(new FamilyKeeperPacket { ActionWord = "Dismiss", CharacterName = "Buddy" }, Session);

            Management.Verify(s => s.DismissKeeperAsync(Session, "Buddy"), Times.Once);
        }

        [TestMethod]
        public async Task AnUnknownKeeperWordChangesNothing()
        {
            await World.Create<FamilyKeeperPacketHandler>()
                .ExecuteAsync(new FamilyKeeperPacket { ActionWord = "Buddy" }, Session);

            Management.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task TheManagementWindowChangesTheAuthorityOfTheMemberItNames()
        {
            await World.Create<FamilyManagementPacketHandler>()
                .ExecuteAsync(new FamilyManagementPacket { TargetId = 7, FamilyAuthorityType = Packets.Enumerations.FamilyAuthority.Manager }, Session);

            Management.Verify(s => s.ChangeAuthorityAsync(Session, 7, FamilyAuthority.Manager), Times.Once);
        }

        [TestMethod]
        public async Task TheNoticeIsPassedOn()
        {
            await World.Create<FamilyNoticePacketHandler>()
                .ExecuteAsync(new FamilyNoticePacket { Message = "meet at the bank" }, Session);

            Management.Verify(s => s.SetNoticeAsync(Session, "meet at the bank"), Times.Once);
        }

        [TestMethod]
        public async Task TheDailyMessageIsPassedOn()
        {
            await World.Create<FamilyTodayPacketHandler>()
                .ExecuteAsync(new FamilyTodayPacket { Message = "good morning" }, Session);

            Management.Verify(s => s.SetDailyMessageAsync(Session, "good morning"), Times.Once);
        }

        [TestMethod]
        public async Task ATitleIsGivenToTheMemberItNames()
        {
            await World.Create<FamilyTitlePacketHandler>()
                .ExecuteAsync(new FamilyTitlePacket { CharacterName = "Buddy", Rank = Packets.Enumerations.FamilyMemberRank.Uncle }, Session);

            Management.Verify(s => s.SetTitleAsync(Session, "Buddy", FamilyMemberRank.Uncle), Times.Once);
        }

        [TestMethod]
        public async Task TheHeadGenderIsPassedOn()
        {
            await World.Create<FamilyGenderPacketHandler>()
                .ExecuteAsync(new FamilyGenderPacket { Gender = GenderType.Female }, Session);

            Management.Verify(s => s.SetHeadGenderAsync(Session, GenderType.Female), Times.Once);
        }
    }
}
