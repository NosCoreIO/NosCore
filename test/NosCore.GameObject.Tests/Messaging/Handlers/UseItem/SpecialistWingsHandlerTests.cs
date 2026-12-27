//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using System;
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
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class SpecialistWingsHandlerTests
    {
        private TestWorld World;
        private const short WingsVNum = 1686;
        private const int DevilWings = 2;
        private ClientSession _session;
        private SpecialistWingsHandler _handler;
        private InventoryItemInstance _wings;
        private InventoryItemInstance _sp;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(1);
            _handler = World.Create<SpecialistWingsHandler>();
            WingsInInventory();
        }

        [TestMethod]
        public async Task ConfirmedWingsChangeTheSpecialistDesign()
        {
            await new Spec("Confirming the question gives the worn specialist the item's wings and uses the item up")
                .Given(ASpecialistUpgradedTo_IsWorn, (byte)1)
                .And(CharacterIsTransformed)
                .WhenAsync(UsingTheWingsWithMode_, (byte)1)
                .Then(SpecialistDesignShouldBe_, (short)DevilWings)
                .And(CharacterMorphDesignShouldBe_, (short)DevilWings)
                .And(WingsCountShouldBe_, 0)
                .And(Message_ShouldBeSent, Game18NConstString.WingsChanged)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FirstUseAsksBeforeChangingTheWings()
        {
            await new Spec("The first use only asks whether to change the wings")
                .Given(ASpecialistUpgradedTo_IsWorn, (byte)1)
                .And(CharacterIsTransformed)
                .WhenAsync(UsingTheWingsWithMode_, (byte)0)
                .Then(TheChangeWingsQuestionShouldBeAsked)
                .And(SpecialistDesignShouldBe_, (short)0)
                .And(WingsCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WingsNeedATransformedCharacter()
        {
            await new Spec("Without a specialist transformation the item is kept and the player is told to transform")
                .Given(ASpecialistUpgradedTo_IsWorn, (byte)1)
                .WhenAsync(UsingTheWingsWithMode_, (byte)1)
                .Then(Message_ShouldBeSent, Game18NConstString.TransformToChangeWings)
                .And(SpecialistDesignShouldBe_, (short)0)
                .And(WingsCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WingsNeedASpecialistAtPlusOneOrMore()
        {
            await new Spec("A +0 specialist cannot take wings")
                .Given(ASpecialistUpgradedTo_IsWorn, (byte)0)
                .And(CharacterIsTransformed)
                .WhenAsync(UsingTheWingsWithMode_, (byte)1)
                .Then(Message_ShouldBeSent, Game18NConstString.WingsOnlyFromPlusOne)
                .And(SpecialistDesignShouldBe_, (short)0)
                .And(WingsCountShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(1, Game18NConstString.AngelWingsUsed)]
        [DataRow(2, Game18NConstString.DevilWingsUsed)]
        [DataRow(8, Game18NConstString.CantUseTwice)]
        public async Task WingsAlreadyWornAreRefused(int design, Game18NConstString line)
        {
            await new Spec("Wings the specialist already wears stay in the bag, without a question")
                .Given(ASpecialistUpgradedTo_IsWorn, (byte)1)
                .And(CharacterIsTransformed)
                .And(TheItemAndTheSpecialistHaveWings_, design)
                .WhenAsync(UsingTheWingsWithMode_, (byte)0)
                .Then(Message_ShouldBeSent, line)
                .And(WingsCountShouldBe_, 1)
                .ExecuteAsync();
        }

        private void TheItemAndTheSpecialistHaveWings_(int design)
        {
            _wings.ItemInstance.Item.EffectValue = design;
            _sp.ItemInstance.Design = (short)design;
        }

        private void WingsInInventory()
        {
            var item = new Item
            {
                VNum = WingsVNum,
                Type = NoscorePocketType.Main,
                ItemType = ItemType.Special,
                Effect = ItemEffectType.ChangeSpecialistWings,
                EffectValue = DevilWings,
            };
            var inst = new ItemInstance(item) { Amount = 1 };
            _wings = _session.Character.Hold(inst, NoscorePocketType.Main, 0);
        }

        private void ASpecialistUpgradedTo_IsWorn(byte upgrade)
        {
            var spInstance = World.GenerateItemProvider().Create(912, 1);
            spInstance.Upgrade = upgrade;
            _sp = _session.Character.Hold(spInstance, NoscorePocketType.Wear, (byte)EquipmentType.Sp);
        }

        private void CharacterIsTransformed() => _session.Character.Transform();

        private async Task UsingTheWingsWithMode_(byte mode)
        {
            await _handler.HandleRoutedAsync(ItemUse.By(_session, _wings, mode: mode));
        }

        private void SpecialistDesignShouldBe_(short design) => Assert.AreEqual(design, _sp.ItemInstance.Design);

        private void CharacterMorphDesignShouldBe_(short design) => Assert.AreEqual(design, _session.Character.MorphDesign);

        private void WingsCountShouldBe_(int expected) =>
            Assert.AreEqual(expected, _session.Character.Inventory.CountItem(WingsVNum));

        private void Message_ShouldBeSent(Game18NConstString message) =>
            Assert.IsTrue(_session.LastPackets.OfType<MsgiPacket>().Any(m => m.Message == message));

        private void TheChangeWingsQuestionShouldBeAsked()
        {
            var qna = _session.LastPackets.OfType<QnaiPacket>().SingleOrDefault();
            Assert.IsNotNull(qna);
            Assert.AreEqual(Game18NConstString.AskChangeWings, qna.Question);
            Assert.AreEqual((byte)1, ((UseItemPacket)qna.YesPacket.NotNull()).Mode);
        }
    }
}
