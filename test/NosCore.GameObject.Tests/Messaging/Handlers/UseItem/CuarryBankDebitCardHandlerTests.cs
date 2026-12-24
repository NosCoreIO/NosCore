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
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Bank;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class CuarryBankDebitCardHandlerTests
    {
        private const short CardVNum = 2539;
        private TestWorld World;
        private ClientSession _session;
        private CuarryBankDebitCardHandler _handler;
        private InventoryItemInstance _item;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MapInstance = World.GetBaseMap(1);
            World.Inject<INpcDialogService>(World.NpcDialogService);
            _handler = World.Create<CuarryBankDebitCardHandler>();
            _item = _session.Character.Hold(new ItemInstance(new Item
            {
                VNum = CardVNum, Type = NoscorePocketType.Etc, ItemType = ItemType.Magical, Effect = ItemEffectType.CuarryBankDebitCard,
            }) { Amount = 1 }, NoscorePocketType.Etc, 0);
        }

        [TestMethod]
        public async Task TheCardOpensTheBankOnce()
        {
            await new Spec("On an ordinary map the card opens the whole bank and is used up")
                .WhenAsync(UsingTheCard)
                .Then(TheBankShouldBeOpen_, true)
                .And(CardsLeftShouldBe_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheCardIsKeptInsideAnInstance()
        {
            await new Spec("Inside a raid the card opens nothing and is kept")
                .Given(TheCharacterIsInARaid)
                .WhenAsync(UsingTheCard)
                .Then(TheBankShouldBeOpen_, false)
                .And(CardsLeftShouldBe_, 1)
                .ExecuteAsync();
        }

        private void TheCharacterIsInARaid() => _session.Character.MapInstance.MapInstanceType = MapInstanceType.RaidInstance;

        private Task UsingTheCard() => _handler.HandleRoutedAsync(ItemUse.By(_session, _item, mode: 1, type: PocketType.Etc));

        private void TheBankShouldBeOpen_(bool open)
        {
            Assert.AreEqual(open, World.NpcDialogService.IsOpen(_session.Character, NpcDialogWindow.Bank));
            Assert.AreEqual(open, _session.LastPackets.OfType<GbPacket>().Any(p => p.Type == BankActionType.OpenBank));
        }

        private void CardsLeftShouldBe_(int left) => Assert.AreEqual(left, _session.Character.Inventory.CountItem(CardVNum));
    }
}
