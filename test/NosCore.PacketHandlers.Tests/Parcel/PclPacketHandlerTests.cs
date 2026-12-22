//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MailService;
using NosCore.GameObject.Services.SaveService;
using NosCore.PacketHandlers.Parcel;
using NosCore.Packets.ClientPackets.Parcel;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Parcel
{
    [TestClass]
    public class PclPacketHandlerTests
    {
        private TestWorld World;
        private Mock<IParcelClaimService> Claims;
        private Mock<ISaveService> Saves;
        private PclPacketHandler Handler;
        private ClientSession Session;
        private long CharacterId;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            CharacterId = Session.Character.VisualId;
            Claims = World.Freeze<Mock<IParcelClaimService>>();
            Claims.Setup(s => s.ClaimAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<long>())).ReturnsAsync(ParcelClaim.Nothing);
            Saves = World.Freeze<Mock<ISaveService>>();
            Saves.Setup(s => s.SaveAsync(It.IsAny<ClientSession>())).ReturnsAsync(true);
            Handler = World.Create<PclPacketHandler>();
        }

        [TestMethod]
        public async Task AGiftThatIsNotThereIsNotAnsweredOnDelete()
        {
            await new Spec("A gift that is not there is not answered on delete")
                .WhenAsync(DeletingGift)
                .Then(NoParcelPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADeletedGiftIsAnswered()
        {
            await new Spec("A deleted gift is answered")
                .Given(TheGiftCanBeDeleted)
                .WhenAsync(DeletingGift)
                .Then(TheParcelShouldBe_, ParcelPacketType.Deleted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OneClickOnAParcelAnswersTheBagTheChatLineAndTheParcelOnce()
        {
            await new Spec("One click on a parcel answers the bag, the chat line and the parcel once")
                .Given(TheGiftCanBeClaimed)
                .WhenAsync(ClickingTakeOnTheParcel)
                .Then(TheBagTheChatLineAndTheParcelShouldBeSentInThatOrder)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClaimedParcelIsSavedAtOnce()
        {
            await new Spec("A claimed parcel is saved at once, so a channel that stops afterwards keeps the item")
                .Given(TheGiftCanBeClaimed)
                .WhenAsync(ReceivingGift)
                .Then(TheCharacterShouldBeSaved_Times, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AParcelThatStaysInTheBoxSavesNothing()
        {
            await new Spec("A parcel that stays in the box saves nothing")
                .Given(TheBagIsFull)
                .WhenAsync(ReceivingGift)
                .Then(TheCharacterShouldBeSaved_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFullBagShowsTheFullInventoryWindow()
        {
            await new Spec("A full bag shows the full inventory window")
                .Given(TheBagIsFull)
                .WhenAsync(ReceivingGift)
                .Then(TheParcelShouldBe_, ParcelPacketType.NotEnoughSpace)
                .And(TheFullInventoryWindowShouldBeShown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGiftThatCouldNotBeClaimedIsNotAnswered()
        {
            await new Spec("A gift that could not be claimed is not answered")
                .WhenAsync(ReceivingGift)
                .Then(NoParcelPacketShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGiftIdBelowZeroIsIgnored()
        {
            await new Spec("A gift id below zero is ignored")
                .WhenAsync(ReceivingGiftWithIdBelowZero)
                .Then(NothingShouldBeAskedOfTheParcelBox)
                .ExecuteAsync();
        }

        private void TheGiftCanBeDeleted()
        {
            var characterId = CharacterId;
            Claims.Setup(s => s.DeleteAsync(It.Is<PlayerComponentBundle>(c => c.VisualId == characterId), 1)).ReturnsAsync(true);
        }

        private void TheGiftCanBeClaimed()
        {
            var item = World.GenerateItemProvider().Create(1);
            var stack = InventoryItemInstance.Create(item, CharacterId);
            World.InventoryService.AddItemToPocket(Session.Character, stack);
            var characterId = CharacterId;
            Claims.Setup(s => s.ClaimAsync(It.Is<PlayerComponentBundle>(c => c.VisualId == characterId), 1))
                .ReturnsAsync(new ParcelClaim(ParcelClaimOutcome.Claimed, [new PlacedStack(stack, 1, 1)], 1, 1));
        }

        private void TheBagIsFull()
        {
            Claims.Setup(s => s.ClaimAsync(It.IsAny<PlayerComponentBundle>(), 1)).ReturnsAsync(ParcelClaim.NotEnoughSpace);
        }

        private Task DeletingGift() => Handler.ExecuteAsync(new PclPacket { Type = 5, GiftId = 1 }, Session);

        private Task ReceivingGift() => Handler.ExecuteAsync(new PclPacket { Type = 4, GiftId = 1 }, Session);

        private Task ReceivingGiftWithIdBelowZero() => Handler.ExecuteAsync(new PclPacket { Type = 4, GiftId = -1 }, Session);

        private async Task ClickingTakeOnTheParcel()
        {
            Session.LastPackets.Clear();
            await Handler.ExecuteAsync(new PclPacket { Type = 4, GiftId = 1 }, Session);
            await Handler.ExecuteAsync(new PclPacket { Type = 2, GiftId = 1 }, Session);
        }

        private void TheBagTheChatLineAndTheParcelShouldBeSentInThatOrder()
        {
            var sent = Session.LastPackets.ToList();
            Assert.AreEqual(3, sent.Count);
            var bag = sent[0] as IvnPacket;
            Assert.AreEqual((short)1, bag?.IvnSubPackets?.Single().VNum);
            var expectedLine = new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = CharacterId,
                Type = SayColorType.Red,
                Message = Game18NConstString.ParcelReceived,
                ArgumentType = 2,
            };
            expectedLine.Game18NArguments.Add("1");
            expectedLine.Game18NArguments.Add((short)1);
            PacketAssert.AreEqual(expectedLine, sent[1] as SayiPacket);
            PacketAssert.AreEqual(new ParcelPacket { Type = ParcelPacketType.Received, Box = MailBoxType.Received, Id = 1 },
                sent[2] as ParcelPacket);
        }

        private void TheParcelShouldBe_(ParcelPacketType type) =>
            PacketAssert.AreEqual(new ParcelPacket { Type = type, Box = MailBoxType.Received, Id = 1 },
                Session.LastPackets.OfType<ParcelPacket>().Single());

        private void NoParcelPacketShouldBeSent() => Assert.IsFalse(Session.LastPackets.OfType<ParcelPacket>().Any());

        private void TheFullInventoryWindowShouldBeShown()
        {
            PacketAssert.AreEqual(new InfoiPacket { Message = Game18NConstString.FullInventory },
                Session.LastPackets.OfType<InfoiPacket>().Single());
            Assert.IsFalse(Session.LastPackets.OfType<MsgiPacket>().Any());
        }

        private void TheCharacterShouldBeSaved_Times(int times) =>
            Saves.Verify(s => s.SaveAsync(Session), Times.Exactly(times));

        private void NothingShouldBeAskedOfTheParcelBox()
        {
            Claims.Verify(s => s.ClaimAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<long>()), Times.Never);
            Claims.Verify(s => s.DeleteAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<long>()), Times.Never);
        }
    }
}
