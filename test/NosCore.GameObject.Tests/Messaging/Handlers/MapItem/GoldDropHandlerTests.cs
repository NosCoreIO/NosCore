//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.MapItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ClientPackets.Drops;
using NosCore.Shared.Enumerations;
using Moq;
using NosCore.GameObject.Services.BattleService.KillRewards;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.ServerPackets.Chats;
using System.Linq;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.Data.Enumerations.Audit;

namespace NosCore.GameObject.Tests.Messaging.Handlers.MapItem
{
    [TestClass]
    public class GoldDropHandlerTests
    {
        private TestWorld World;
        private const short GoldVNum = 1046;
        private const short GoldAmount = 1000;
        private ClientSession _session;
        private GoldDropHandler _handler;
        private Mock<ILootBonusService> _lootBonus;
        private MapItemPickedUpEvent _event;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            var gold = new Item
            {
                VNum = GoldVNum,
                Type = NoscorePocketType.Main,
                Effect = ItemEffectType.Gold,
                Name = new I18NString { [RegionType.EN] = "Gold" }
            };
            World.Inject<IItemCatalog>(new ItemCatalog(new List<ItemDto> { gold }));
            _lootBonus = World.Freeze<Mock<ILootBonusService>>();
            _handler = World.Create<GoldDropHandler>();
            var mapItem = World.MapItemProvider.NotNull().Create(_session.Character.MapInstance,
                new ItemInstance(gold) { Amount = GoldAmount }, _session.Character.PositionX, _session.Character.PositionY);
            _event = new MapItemPickedUpEvent(_session, mapItem.VisualId, GoldVNum, GoldAmount, mapItem.ItemInstance,
                new GetPacket { PickerType = VisualType.Player, VisualId = mapItem.VisualId });
        }

        [TestMethod]
        public async Task TheSameGoldPickedUpTwiceIsGrantedOnce()
        {
            await new Spec("The same gold picked up twice is granted once")
                .Given(TheCharacterHasNoGold)
                .WhenAsync(TheGoldIsPickedUpTwice)
                .Then(TheCharacterHas_Gold, (long)GoldAmount)
                .And(OnePickUpOf_GoldIsRecorded, (long)GoldAmount)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGoldBonusIsAddedAndShownApart()
        {
            _session.Character.Gold = 0;
            _lootBonus.Setup(r => r.GoldBonus(It.IsAny<NosCore.GameObject.Ecs.PlayerComponentBundle>(), GoldAmount)).Returns(200);

            await _handler.Handle(_event);

            Assert.AreEqual(GoldAmount + 200, _session.Character.Gold);
            PacketAssert.AreEqual(_session.Character.GenerateGoldReceived(GoldAmount, "Gold", 200),
                _session.LastPackets.OfType<Sayi2Packet>().Single());
            OnePickUpOf_GoldIsRecorded(GoldAmount + 200);
        }

        [TestMethod]
        public async Task GoldPastTheMostAPlayerMayCarryIsSaidToBeTooMuch()
        {
            var most = World.WorldConfiguration.Value.MaxGoldAmount;
            _session.Character.Gold = most - 10;

            await _handler.Handle(_event);

            TheCharacterHas_Gold(most);
            Assert.AreEqual(Game18NConstString.MaxGoldReached, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
            Assert.IsFalse(_session.LastPackets.OfType<Sayi2Packet>().Any());
            OnePickUpOf_GoldIsRecorded(10);
        }

        private void TheCharacterHasNoGold() => _session.Character.Gold = 0;

        private async Task TheGoldIsPickedUpTwice()
        {
            await _handler.Handle(_event);
            await _handler.Handle(_event);
        }

        private void TheCharacterHas_Gold(long gold) => Assert.AreEqual(gold, _session.Character.Gold);

        private void OnePickUpOf_GoldIsRecorded(long gold) => Assert.AreEqual(gold, World.RecordedActions()
            .Single(r => r.CharacterId == _session.Character.CharacterId && r.Action.Type == PlayerActionType.GoldPickedUp).Action.Gold);
    }
}
