//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class HairStyleDyeHandlerTests
    {
        private const short DyesVNum = 2533;
        private TestWorld World;
        private ClientSession _session;
        private HairStyleDyeHandler _handler;
        private InventoryItemInstance _dyes;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.Inject(new List<HairStyleDyeDto>
            {
                new() { HairStyleDyeId = 1, ItemVNum = DyesVNum, HairStyle = HairStyleType.FauxHawkUndercut, DyedHairStyle = HairStyleType.SavageFauxHawkUndercut },
                new() { HairStyleDyeId = 2, ItemVNum = DyesVNum, HairStyle = HairStyleType.ChoppyBangs, DyedHairStyle = HairStyleType.SavageChoppyBangs },
            });
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(1);
            _handler = World.Create<HairStyleDyeHandler>();
            var dyes = new Item { VNum = DyesVNum, Type = NoscorePocketType.Etc, ItemType = ItemType.Magical, Effect = ItemEffectType.HairStyleDye };
            var instance = _session.Character.Hold(new ItemInstance(dyes) { Amount = 1 }, NoscorePocketType.Etc, 0);
            _dyes = instance;
        }

        [TestMethod]
        public async Task AFauxHawkUndercutIsDyed()
        {
            await new Spec("The dyes turn a Faux Hawk Undercut into its dyed look and are used up")
                .Given(WearingHairStyle_, HairStyleType.FauxHawkUndercut)
                .WhenAsync(UsingTheDyes)
                .Then(TheMapShouldSeeHairStyle_, HairStyleType.SavageFauxHawkUndercut)
                .And(DyesLeftShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChoppyBangsAreDyed()
        {
            await new Spec("The dyes turn Choppy Bangs into their dyed look")
                .Given(WearingHairStyle_, HairStyleType.ChoppyBangs)
                .WhenAsync(UsingTheDyes)
                .Then(TheMapShouldSeeHairStyle_, HairStyleType.SavageChoppyBangs)
                .And(DyesLeftShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherHairStyleKeepsTheDyes()
        {
            await new Spec("Another hairstyle is refused with the client's line and keeps the dyes")
                .Given(WearingHairStyle_, HairStyleType.JellyRolls)
                .WhenAsync(UsingTheDyes)
                .Then(TheMapShouldSeeHairStyle_, HairStyleType.JellyRolls)
                .And(TheOnlyPunkAndBombMessageShouldBeSent)
                .And(DyesLeftShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAlreadyDyedHairStyleCannotBeDyedAgain()
        {
            await new Spec("A dyed hairstyle cannot be dyed again")
                .Given(WearingHairStyle_, HairStyleType.SavageFauxHawkUndercut)
                .WhenAsync(UsingTheDyes)
                .Then(TheMapShouldSeeHairStyle_, HairStyleType.SavageFauxHawkUndercut)
                .And(TheOnlyPunkAndBombMessageShouldBeSent)
                .And(DyesLeftShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARiderCannotDye()
        {
            await new Spec("A rider is told only potions can be used and keeps the dyes")
                .Given(WearingHairStyle_, HairStyleType.FauxHawkUndercut)
                .And(Riding)
                .WhenAsync(UsingTheDyes)
                .Then(TheMapShouldSeeHairStyle_, HairStyleType.FauxHawkUndercut)
                .And(TheMountedMessageShouldBeSent)
                .And(DyesLeftShouldBe_, 1)
                .ExecuteAsync();
        }

        private void Riding() => _session.Character.IsVehicled = true;

        private void TheMountedMessageShouldBeSent() =>
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.OnlyPotionInVehicle },
                _session.LastPackets.OfType<MsgiPacket>().Single());

        private void WearingHairStyle_(HairStyleType style) => _session.Character.HairStyle = style;

        private Task UsingTheDyes() => _handler.HandleRoutedAsync(ItemUse.By(_session, _dyes, mode: 1, type: PocketType.Etc));

        private void TheMapShouldSeeHairStyle_(HairStyleType style) =>
            Assert.AreEqual(style, _session.Character.GenerateEq().HairStyle);

        private void DyesLeftShouldBe_(int amount) =>
            Assert.AreEqual(amount, _session.Character.Inventory.CountItem(DyesVNum));

        private void TheOnlyPunkAndBombMessageShouldBeSent() =>
            Assert.AreEqual(Game18NConstString.OnlyWithPunkAndBomb,
                _session.LastPackets.OfType<MsgiPacket>().Single().Message);
    }
}
