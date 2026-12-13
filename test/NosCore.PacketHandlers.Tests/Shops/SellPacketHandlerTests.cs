//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ShopService;
using NosCore.PacketHandlers.Shops;
using NosCore.Packets.ClientPackets.Shops;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD.Steps;
using SpecLight;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Shops
{
    [TestClass]
    public class SellPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<INpcSellService> NpcSellService;
        private Mock<ISkillService> SkillService;
        private const int TeacherId = 100;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            NpcSellService = World.Freeze<Mock<INpcSellService>>();
            SkillService = World.Freeze<Mock<ISkillService>>();
        }

        [TestMethod]
        public async Task ASellWithoutSlotDeletesTheSkillAtTheOpenTeacher()
        {
            await new Spec("A sell with no slot or amount deletes the named skill at the teacher whose window is open")
                .Given(ASkillTeacherStandsNearby)
                .And(TheTeacherWindowIsOpen)
                .WhenAsync(DeletingSkill_, (short)222)
                .Then(SkillShouldBeDeleted_, (short)222)
                .And(NothingShouldBeSold)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillDeletionWithoutTheTeacherWindowIsIgnored()
        {
            await new Spec("A skill deletion is ignored when the teacher's window is not open")
                .Given(ASkillTeacherStandsNearby)
                .WhenAsync(DeletingSkill_, (short)222)
                .Then(NoSkillShouldBeDeleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillDeletionAtAnOrdinaryShopIsIgnored()
        {
            await new Spec("A skill deletion is ignored at a shop that teaches no skill")
                .Given(AnItemShopStandsNearby)
                .And(TheTeacherWindowIsOpen)
                .WhenAsync(DeletingSkill_, (short)222)
                .Then(NoSkillShouldBeDeleted)
                .ExecuteAsync();
        }

        private void ASkillTeacherStandsNearby() =>
            Session.WithNpcAt(TeacherId, 2, 2).Shop = new Shop
            {
                ShopSkills = [new ShopSkill { SkillVNum = 222, Skill = new SkillDto { SkillVNum = 222 } }]
            };

        private void AnItemShopStandsNearby() => Session.WithNpcAt(TeacherId, 2, 2).Shop = new Shop();

        private void TheTeacherWindowIsOpen() => Session.WithWindowOpenedAt(TeacherId, NpcDialogWindow.Shop);

        private Task DeletingSkill_(short skillVNum) =>
            World.Create<SellPacketHandler>().ExecuteAsync(
                new SellPacket { VisualType = VisualType.Npc, VisualId = TeacherId, Data = skillVNum }, Session);

        private void SkillShouldBeDeleted_(short skillVNum)
        {
            var character = Session.Character;
            SkillService.Verify(s => s.DeleteAsync(character, skillVNum), Times.Once);
        }

        private void NoSkillShouldBeDeleted() =>
            SkillService.Verify(s => s.DeleteAsync(It.IsAny<NosCore.GameObject.Ecs.PlayerComponentBundle>(), It.IsAny<short>()), Times.Never);

        private void NothingShouldBeSold() =>
            NpcSellService.Verify(s => s.SellAsync(It.IsAny<ClientSession>(), It.IsAny<NoscorePocketType>(), It.IsAny<short>(), It.IsAny<short>()), Times.Never);

        [TestMethod]
        public async Task SellIsHandedToTheNpcSellService()
        {
            await new Spec("A sell packet hands its pocket, slot and amount to the NPC sell service")
                .WhenAsync(SellingTwoFromTheEquipmentPocket)
                .Then(TheNpcSellServiceShouldSellThem)
                .ExecuteAsync();
        }

        private Task SellingTwoFromTheEquipmentPocket() =>
            World.Create<SellPacketHandler>().ExecuteAsync(
                new SellPacket { Slot = 3, Amount = 2, Data = (short)NoscorePocketType.Equipment }, Session);

        private void TheNpcSellServiceShouldSellThem() =>
            NpcSellService.Verify(s => s.SellAsync(Session, NoscorePocketType.Equipment, 3, 2), Times.Once);
    }
}
