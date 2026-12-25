//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class DivineSoulstoneHandlerTests
    {
        private TestWorld World;
        private const short CardSlot = 2;
        private ClientSession _session;
        private DivineSoulstoneHandler _handler;
        private InventoryItemInstance _stone;
        private SpecialistInstance _card;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _handler = World.Create<DivineSoulstoneHandler>();
        }

        [TestMethod]
        public async Task TheStoneAsksFirst()
        {
            PlaceStone();
            PlaceCard();

            await UseAsync(mode: 0, PocketType.Equipment, CardSlot);

            var question = _session.LastPackets.OfType<QnaiPacket>().Single();
            Assert.AreEqual(Game18NConstString.SpecialistUpgradeToFifteenQuestion, question.Question);
            Assert.AreEqual(1, ((UseItemPacket)question.YesPacket.NotNull()).Mode);
            Assert.AreEqual(7, _card.Upgrade);
            Assert.AreEqual(1, StonesLeft());
        }

        [TestMethod]
        [DataRow((byte)20, (byte)51)]
        [DataRow((byte)80, (byte)80)]
        public async Task ConfirmingRaisesTheCardToFifteenAndItsJobLevelToAtLeastFiftyOne(byte jobLevel, byte expected)
        {
            PlaceStone();
            PlaceCard();
            _card.SpLevel = jobLevel;

            await UseAsync(mode: 1, PocketType.Equipment, CardSlot);

            Assert.AreEqual(15, _card.Upgrade);
            Assert.AreEqual(expected, _card.SpLevel);
            Assert.AreEqual(0, StonesLeft());
        }

        [TestMethod]
        public async Task ACardAtFifteenIsRefused()
        {
            PlaceStone();
            PlaceCard();
            _card.Upgrade = 15;

            await UseAsync(mode: 1, PocketType.Equipment, CardSlot);

            ShouldBeRefusedWith(Game18NConstString.UsableOnSpecialistUpgradeFourteenOrLess);
        }

        [TestMethod]
        public async Task ADestroyedCardIsRefused()
        {
            PlaceStone();
            PlaceCard();
            _card.Rare = SpUpgradeOperationBase.DestroyedSoulRare;

            await UseAsync(mode: 1, PocketType.Equipment, CardSlot);

            ShouldBeRefusedWith(Game18NConstString.UsableOnSpecialistUpgradeFourteenOrLess);
        }

        [TestMethod]
        public async Task ACardAboveTheOwnersJobLevelIsRefused()
        {
            PlaceStone();
            PlaceCard();
            _card.Item.LevelJobMinimum = 50;
            _session.Character.JobLevel = 49;

            await UseAsync(mode: 1, PocketType.Equipment, CardSlot);

            ShouldBeRefusedWith(Game18NConstString.JobLevelTooLowForSpecialistCard);
        }

        private void ShouldBeRefusedWith(Game18NConstString message)
        {
            Assert.AreEqual(message, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
            Assert.AreEqual(1, StonesLeft());
            Assert.AreNotEqual(51, _card.SpLevel);
        }

        private void PlaceStone()
        {
            _stone = _session.Character.Hold(new ItemInstance(new Item
            {
                VNum = 13884, Type = NoscorePocketType.Main, Effect = ItemEffectType.DivineSoulstone,
            }) { Amount = 1 }, NoscorePocketType.Main, 0);
        }

        private void PlaceCard()
        {
            _card = new SpecialistInstance(new Item
            {
                VNum = 902, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist,
                EquipmentSlot = EquipmentType.Sp, ItemSubType = 1,
            })
            {
                Amount = 1,
                Upgrade = 7,
            };
            _session.Character.Hold(_card, NoscorePocketType.Equipment, CardSlot);
        }

        private int StonesLeft() => _session.Character.Inventory.CountItem(_stone.ItemInstance.ItemVNum);

        private Task UseAsync(short mode, PocketType? targetType, short? targetSlot) =>
            _handler.HandleRoutedAsync(new ItemUsedEvent(_session, _stone, new UseItemPacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.CharacterId,
                Type = PocketType.Main,
                Slot = 0,
                Mode = mode,
                Parameter = 1,
                TargetType = targetType,
                TargetSlot = targetSlot,
            }));
    }
}
