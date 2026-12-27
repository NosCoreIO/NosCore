//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class HairDieHandlerTests
    {
        private TestWorld World;
        private const short DieVNum = 2060;
        private ClientSession _session;
        private HairDieHandler _handler;
        private InventoryItemInstance _item;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(1);
            _handler = World.Create<HairDieHandler>();
        }

        [TestMethod]
        public async Task WrongEffectIsIgnored()
        {
            await new Spec("Item with an unrelated Effect is a no-op (no color change, item preserved)")
                .Given(ItemInInventoryWithEffect_Value_, ItemEffectType.Teleport, 0)
                .And(CharacterHairColorIs_, HairColorType.Black)
                .WhenAsync(UsingTheItem)
                .Then(HairColorShouldBe_, HairColorType.Black)
                .And(ItemStackCountShouldBe_, (short)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ApplyHairDieSetsHairColorFromEffectValue()
        {
            await new Spec("Valid ApplyHairDie sets HairColor to EffectValue and consumes the item")
                .Given(ItemInInventoryWithEffect_Value_, ItemEffectType.ApplyHairDie, 3)
                .And(CharacterHairColorIs_, HairColorType.Black)
                .WhenAsync(UsingTheItem)
                .Then(HairColorShouldBe_, (HairColorType)3)
                .And(ItemStackCountShouldBe_, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ApplyHairStyleSetsHairStyleFromEffectValue()
        {
            await new Spec("Valid ApplyHairStyle sets HairStyle to EffectValue and consumes the item")
                .Given(ItemInInventoryWithEffect_Value_, ItemEffectType.ApplyHairStyle, 2)
                .And(CharacterHairStyleIs_, HairStyleType.HairStyleA)
                .WhenAsync(UsingTheItem)
                .Then(HairStyleShouldBe_, (HairStyleType)2)
                .And(ItemStackCountShouldBe_, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(CharacterClassType.Adventurer, GenderType.Male, Game18NConstString.CantUseItem)]
        [DataRow(CharacterClassType.Swordsman, GenderType.Female, Game18NConstString.NotCorrectGenderForItem)]
        public async Task AWaxTheCharacterCannotWearIsRefused(CharacterClassType characterClass, GenderType gender, Game18NConstString line)
        {
            await new Spec("A male wax no adventurer may use tells an adventurer or a woman why and stays in the bag")
                .Given(AMaleWaxForEveryClassButAdventurer)
                .And(TheCharacterIsA_, characterClass, gender)
                .And(CharacterHairStyleIs_, HairStyleType.HairStyleB)
                .WhenAsync(UsingTheItem)
                .Then(HairStyleShouldBe_, HairStyleType.HairStyleB)
                .And(ItemStackCountShouldBe_, (short)1)
                .And(TheyAreTold_, line)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWaxTheCharacterFitsIsApplied()
        {
            await new Spec("A male swordsman uses a male wax no adventurer may use")
                .Given(AMaleWaxForEveryClassButAdventurer)
                .And(TheCharacterIsA_, CharacterClassType.Swordsman, GenderType.Male)
                .WhenAsync(UsingTheItem)
                .Then(HairStyleShouldBe_, (HairStyleType)2)
                .And(ItemStackCountShouldBe_, (short)0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheColourAlreadyWornIsRefused()
        {
            await new Spec("Dyeing the hair the colour it already has keeps the dye and says so")
                .Given(ItemInInventoryWithEffect_Value_, ItemEffectType.ApplyHairDie, 3)
                .And(CharacterHairColorIs_, (HairColorType)3)
                .WhenAsync(UsingTheItem)
                .Then(ItemStackCountShouldBe_, (short)1)
                .And(TheyAreTold_, Game18NConstString.ColourUsed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheStyleAlreadyWornIsRefused()
        {
            await new Spec("Waxing the hair into the style it already has keeps the wax and says so")
                .Given(ItemInInventoryWithEffect_Value_, ItemEffectType.ApplyHairStyle, 2)
                .And(CharacterHairStyleIs_, (HairStyleType)2)
                .WhenAsync(UsingTheItem)
                .Then(ItemStackCountShouldBe_, (short)1)
                .And(TheyAreTold_, Game18NConstString.WaxUsed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PetFoodSharingTheEffectNumberLeavesTheHairAlone()
        {
            await new Spec("A pet item whose effect number matches the hair style keeps the hair and the item")
                .Given(ItemOfType_InInventoryWithEffect_Value_, ItemType.Teacher, ItemEffectType.ApplyHairStyle, 0)
                .And(CharacterHairStyleIs_, HairStyleType.HairStyleB)
                .WhenAsync(UsingTheItem)
                .Then(HairStyleShouldBe_, HairStyleType.HairStyleB)
                .And(ItemStackCountShouldBe_, (short)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UndefinedColorFallsBackToDarkPurple()
        {
            await new Spec("EffectValue outside defined HairColorType falls back to DarkPurple")
                .Given(ItemInInventoryWithEffect_Value_, ItemEffectType.ApplyHairDie, 200)
                .And(CharacterHairColorIs_, HairColorType.Black)
                .WhenAsync(UsingTheItem)
                .Then(HairColorShouldBe_, HairColorType.DarkPurple)
                .And(ItemStackCountShouldBe_, (short)0)
                .ExecuteAsync();
        }

        private void ItemInInventoryWithEffect_Value_(ItemEffectType effect, int value) =>
            ItemOfType_InInventoryWithEffect_Value_(ItemType.Magical, effect, value);

        private void AMaleWaxForEveryClassButAdventurer()
        {
            ItemInInventoryWithEffect_Value_(ItemEffectType.ApplyHairStyle, 2);
            _item.ItemInstance.Item.Class = 0b11110;
            _item.ItemInstance.Item.Sex = 1;
        }

        private void TheCharacterIsA_(CharacterClassType characterClass, GenderType gender)
        {
            _session.Character.Class = characterClass;
            _session.Character.Gender = gender;
        }

        private void TheyAreTold_(Game18NConstString line) =>
            Assert.AreEqual(line, _session.LastPackets.OfType<MsgiPacket>().Single().Message);

        private void ItemOfType_InInventoryWithEffect_Value_(ItemType type, ItemEffectType effect, int value)
        {
            var item = new Item
            {
                VNum = DieVNum,
                Type = NoscorePocketType.Main,
                ItemType = type,
                Effect = effect,
                EffectValue = value,
            };
            var inst = new ItemInstance(item) { Amount = 1 };
            _item = _session.Character.Hold(inst, NoscorePocketType.Main, 0);
        }

        private void CharacterHairColorIs_(HairColorType color) => _session.Character.HairColor = color;
        private void CharacterHairStyleIs_(HairStyleType style) => _session.Character.HairStyle = style;
        private async Task UsingTheItem()
        {
            await _handler.HandleRoutedAsync(ItemUse.By(_session, _item, mode: 1));
        }

        private void HairColorShouldBe_(HairColorType expected) =>
            Assert.AreEqual(expected, _session.Character.HairColor);

        private void HairStyleShouldBe_(HairStyleType expected) =>
            Assert.AreEqual(expected, _session.Character.HairStyle);

        private void ItemStackCountShouldBe_(short expected) =>
            Assert.AreEqual(expected, _session.Character.Inventory.CountItem(DieVNum));
    }
}
