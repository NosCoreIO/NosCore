//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.PacketHandlers.Family;
using NosCore.Packets.ClientPackets.Commands;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using StoredAuthority = NosCore.Data.Enumerations.Family.FamilyAuthority;

namespace NosCore.PacketHandlers.Tests.Family
{
    [TestClass]
    public class FamilyRequestHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IFamilyManagementService> Management;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Management = World.Freeze<Mock<IFamilyManagementService>>();
        }

        [TestMethod]
        public async Task SomeoneWithoutAFamilyIsToldWhoMayUseIt()
        {
            await World.Create<FamilyNoticePacketHandler>().ExecuteAsync(new FamilyNoticePacket { Message = "raid at nine" }, Session);

            IsRefusedWith(Game18NConstString.OnlyFamilyMemberCanUse);
            Management.Verify(s => s.SetNoticeAsync(It.IsAny<ClientSession>(), It.IsAny<string?>()), Times.Never);
        }

        [TestMethod]
        public async Task AMemberIsToldThatOnlyTheHeadMayDoIt()
        {
            BelongsToAFamilyAs(StoredAuthority.Assistant);

            await World.Create<FamilyGenderPacketHandler>().ExecuteAsync(new FamilyGenderPacket { Gender = GenderType.Male }, Session);

            IsRefusedWith(Game18NConstString.NotAuthorized);
            Management.Verify(s => s.SetHeadGenderAsync(It.IsAny<ClientSession>(), It.IsAny<GenderType>()), Times.Never);
        }

        [TestMethod]
        public async Task TheHeadIsNotRefused()
        {
            BelongsToAFamilyAs(StoredAuthority.Head);

            await World.Create<FamilyGenderPacketHandler>().ExecuteAsync(new FamilyGenderPacket { Gender = GenderType.Male }, Session);

            Management.Verify(s => s.SetHeadGenderAsync(Session, GenderType.Male), Times.Once);
        }

        private void BelongsToAFamilyAs(StoredAuthority authority) =>
            Session.Character.Family = new GameObject.Services.FamilyService.Family
            {
                Name = "Testers",
                Members = [new FamilyCharacterDto { CharacterId = Session.Character.CharacterId, Authority = authority }]
            };

        private void IsRefusedWith(Game18NConstString line) =>
            Assert.AreEqual(line, Session.LastPackets.OfType<InfoiPacket>().Single().Message);
    }
}
