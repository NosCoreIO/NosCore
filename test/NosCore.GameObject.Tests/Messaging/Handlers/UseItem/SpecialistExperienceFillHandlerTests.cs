//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.SpExperienceService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class SpecialistExperienceFillHandlerTests
    {
        private const short ItemVNum = 5502;
        private const byte CardLevel = 30;
        private static readonly SpExperienceService Curve = new();
        private static readonly long Full = Curve.GetSpExperience(CardLevel, isSecondarySp: false);

        private TestWorld World;
        private ClientSession _session;
        private InventoryItemInstance _item;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _item = _session.Character.Hold(new ItemInstance(new Item
            {
                VNum = ItemVNum, Type = NoscorePocketType.Main, ItemType = ItemType.Special, Effect = ItemEffectType.SpecialistExperienceFill,
            }) { Amount = 1 }, NoscorePocketType.Main, 0);
        }

        [TestMethod]
        public async Task TheWornCardsExperienceIsFilledAndTheItemUsedUp()
        {
            var card = WearCard(CardLevel, 10);

            await UseAsync();

            Assert.AreEqual(Full, card.Xp);
            Assert.AreEqual(CardLevel, card.SpLevel);
            Assert.AreEqual(0, ItemsLeft());
            Assert.AreEqual(Game18NConstString.SetExperienceValueToMax, LastMessage());
        }

        [TestMethod]
        public async Task ACardAlreadyFullKeepsTheItem()
        {
            WearCard(CardLevel, Full);

            await UseAsync();

            Assert.AreEqual(1, ItemsLeft());
            Assert.AreEqual(Game18NConstString.MaxSpecialistCardExperienceReached, LastMessage());
        }

        [TestMethod]
        public async Task ACardAtTheLastLevelKeepsTheItem()
        {
            var card = WearCard(Curve.MaxLevel, 0);

            await UseAsync();

            Assert.AreEqual(0L, card.Xp);
            Assert.AreEqual(1, ItemsLeft());
            Assert.AreEqual(Game18NConstString.MaxSpecialistCardExperienceReached, LastMessage());
        }

        [TestMethod]
        public async Task WithoutAWornCardTheItemIsKept()
        {
            await UseAsync();

            Assert.AreEqual(1, ItemsLeft());
            Assert.AreEqual(Game18NConstString.NoSpecialistCardEquipped, LastMessage());
        }

        private SpecialistInstance WearCard(byte level, long experience)
        {
            var card = new SpecialistInstance(new Item
            {
                VNum = 902, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist, EquipmentSlot = EquipmentType.Sp,
            })
            {
                Amount = 1, SpLevel = level, Xp = experience,
            };
            _session.Character.Hold(card, NoscorePocketType.Wear, (short)EquipmentType.Sp);
            return card;
        }

        private int ItemsLeft() => _session.Character.Inventory.CountItem(ItemVNum);

        private Game18NConstString LastMessage() => _session.LastPackets.OfType<MsgiPacket>().Last().Message;

        private Task UseAsync() =>
            World.Create<SpecialistExperienceFillHandler>().HandleRoutedAsync(ItemUse.By(_session, _item));
    }
}
