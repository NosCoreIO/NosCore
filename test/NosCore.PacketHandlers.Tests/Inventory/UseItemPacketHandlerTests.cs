//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Dao.Interfaces;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.PacketHandlers.Inventory;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.PacketHandlers.Tests.Inventory
{
    [TestClass]
    public class UseItemPacketHandlerTests
    {
        private TestWorld World;
        private const short BoxVNum = 1013;
        private const short RewardVNum = 1012;
        private ClientSession Session;
        private IItemGenerationService ItemProvider;
        private UseItemPacketHandler Handler;
        private InlineGameEvents<ItemUsedEvent> GameEvents;
        private Mock<IBuffService> Buffs;
        private readonly ConcurrentQueue<ItemUsedEvent> _raised = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            ItemProvider = World.GenerateItemProvider();
            var rollDao = DaoMock.Create<RollGeneratedItemDto, short>();
            rollDao.Setup(x => x.Where(It.IsAny<Expression<Func<RollGeneratedItemDto, bool>>>()))
                .Returns((new List<RollGeneratedItemDto>
                {
                    new()
                    {
                        OriginalItemVNum = BoxVNum,
                        ItemGeneratedVNum = RewardVNum,
                        ItemGeneratedAmount = 1,
                        Probability = 100,
                    },
                }).AsAsyncQueryable());
            World.Inject(rollDao.Object);
            var boxHandler = World.Create<BoxEffectHandler>();
            GameEvents = new InlineGameEvents<ItemUsedEvent>(evt =>
            {
                _raised.Enqueue(evt);
                return boxHandler.HandleRoutedAsync(evt);
            });
            Buffs = new Mock<IBuffService>();
            Handler = new UseItemPacketHandler(new NosCore.GameObject.Services.InventoryService.ItemUseService(GameEvents.Object, Buffs.Object));
        }

        [TestMethod]
        public async Task TheSameBoxUsedTwiceGrantsASingleReward()
        {
            await new Spec("The same box used twice grants a single reward")
                .Given(TheCharacterHoldsOneBox)
                .WhenAsync(TheSameUseIsSentTwiceConcurrently)
                .Then(TheCharacterHolds__, RewardVNum, 1)
                .And(TheCharacterHolds__, BoxVNum, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEffectThatForbidsItemsKeepsTheBoxClosed()
        {
            await new Spec("An effect that forbids items keeps the box closed")
                .Given(TheCharacterHoldsOneBox)
                .And(TheCharacterCarriesAnEffectThatForbidsItems)
                .WhenAsync(TheBoxIsUsed)
                .Then(TheCharacterHolds__, RewardVNum, 0)
                .And(TheCharacterHolds__, BoxVNum, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(ItemType.Potion, NoscorePocketType.Etc, ItemEffectType.NoEffect, 0, true)]
        [DataRow(ItemType.Snack, NoscorePocketType.Etc, ItemEffectType.NoEffect, 0, true)]
        [DataRow(ItemType.Event, NoscorePocketType.Etc, ItemEffectType.NoEffect, 700, true)]
        [DataRow(ItemType.Event, NoscorePocketType.Etc, ItemEffectType.NoEffect, 0, false)]
        [DataRow(ItemType.Food, NoscorePocketType.Etc, ItemEffectType.NoEffect, 700, false)]
        [DataRow(ItemType.Magical, NoscorePocketType.Etc, ItemEffectType.Teleport, 0, false)]
        [DataRow(ItemType.Magical, NoscorePocketType.Etc, ItemEffectType.ApplyHairDie, 0, false)]
        [DataRow(ItemType.Special, NoscorePocketType.Main, ItemEffectType.ChangeGender, 0, false)]
        [DataRow(ItemType.Special, NoscorePocketType.Main, ItemEffectType.Vehicle, 0, true)]
        [DataRow(ItemType.Special, NoscorePocketType.Main, ItemEffectType.SpeedBooster, 0, true)]
        [DataRow(ItemType.Special, NoscorePocketType.Mount, ItemEffectType.NoEffect, 0, true)]
        [DataRow(ItemType.Weapon, NoscorePocketType.Equipment, ItemEffectType.NoEffect, 0, true)]
        public async Task ARiderUsesPotionsAndTheMountItselfAndIsToldSoForAnythingElse(ItemType type,
            NoscorePocketType pocket, ItemEffectType effect, int hp, bool works)
        {
            Session.Character.Hold(new ItemInstance(new Item { VNum = 1, ItemType = type, Type = pocket, Effect = effect, Hp = (short)hp }) { Amount = 1 }, pocket, 0);
            Session.Character.Mount();

            await Handler.ExecuteAsync(new UseItemPacket { Type = pocket.ToPocketType(), Slot = 0 }, Session);

            Assert.AreEqual(works ? 1 : 0, _raised.Count);
            var lines = Session.LastPackets.OfType<SayiPacket>().Select(p => p.Message).ToList();
            CollectionAssert.AreEqual(works ? [] : new[] { Game18NConstString.OnlyPotionInVehicle }, lines);
        }

        [TestMethod]
        public async Task UsingAnEmptySlotRaisesNothing()
        {
            await new Spec("A use aimed at an empty slot reaches no item handler")
                .WhenAsync(TheBoxIsUsed)
                .Then(NoItemShouldHaveBeenUsed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheUseLooksInThePocketItNames()
        {
            await new Spec("A use of the equipment pocket's slot leaves the box in the main pocket closed")
                .Given(TheCharacterHoldsOneBox)
                .WhenAsync(TheEquipmentSlotZeroIsUsed)
                .Then(NoItemShouldHaveBeenUsed)
                .And(TheCharacterHolds__, BoxVNum, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheUseCarriesThePacketToTheItemHandler()
        {
            await new Spec("The item handler receives the bag entry and the packet that was sent")
                .Given(TheCharacterHoldsOneBox)
                .WhenAsync(TheBoxIsUsed)
                .Then(TheBoxShouldHaveBeenUsedWithTheSentPacket)
                .ExecuteAsync();
        }

        private void NoItemShouldHaveBeenUsed() => Assert.AreEqual(0, _raised.Count);

        private void TheBoxShouldHaveBeenUsedWithTheSentPacket()
        {
            var raised = _raised.Single();
            Assert.AreSame(Session, raised.ClientSession);
            Assert.AreEqual(BoxVNum, raised.InventoryItem.ItemInstance.ItemVNum);
            PacketAssert.AreEqual(UseOfSlotZero(), raised.Packet);
        }

        private Task TheEquipmentSlotZeroIsUsed()
        {
            var packet = UseOfSlotZero();
            packet.Type = PocketType.Equipment;
            return Handler.ExecuteAsync(packet, Session);
        }

        private void TheCharacterCarriesAnEffectThatForbidsItems() =>
            Buffs.Setup(b => b.HasEffect(It.IsAny<IAliveEntity>(), BCardEffect.TimeCircleSkillsItemCannotBeUsed)).Returns(true);

        private Task TheBoxIsUsed() => Handler.ExecuteAsync(UseOfSlotZero(), Session);

        private void TheCharacterHoldsOneBox()
        {
            var box = ItemProvider.Create(BoxVNum, 1);
            box.Item = new Item { VNum = BoxVNum, Type = NoscorePocketType.Main, Effect = ItemEffectType.BoxEffect };
            World.InventoryService.AddItemToPocket(Session.Character,
                InventoryItemInstance.Create(box, Session.Character.CharacterId), NoscorePocketType.Main, 0);
        }

        private async Task TheSameUseIsSentTwiceConcurrently()
        {
            var packet = UseOfSlotZero();
            await Task.WhenAll(Handler.ExecuteAsync(packet, Session), Handler.ExecuteAsync(packet, Session));
        }

        private UseItemPacket UseOfSlotZero() => new()
        {
            VisualType = VisualType.Player,
            VisualId = Session.Character.CharacterId,
            Type = PocketType.Main,
            Slot = 0,
            Mode = 1,
        };

        private void TheCharacterHolds__(short vnum, int amount) =>
            Assert.AreEqual(amount, Session.Character.Inventory.CountItem(vnum));
    }
}
