//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.HeroExperienceService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class ChampionExperienceCardHandlerTests
    {
        private const short ItemVNum = 13886;
        private const int CardExperience = 1_000;
        private const byte CardLevel = 60;
        private static readonly HeroExperienceService Curve = new();

        private TestWorld World;
        private ClientSession _session;
        private InventoryItemInstance _item;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.UseReal<IExperienceProgressionService, ExperienceProgressionService>();
            _session = await World.CreateSessionAsync();
            _item = _session.Character.Hold(new ItemInstance(new Item
            {
                VNum = ItemVNum, Type = NoscorePocketType.Main, ItemType = ItemType.Special, Effect = ItemEffectType.ChampionExperienceCard,
                EffectValue = CardExperience, LevelMinimum = CardLevel,
            }) { Amount = 1 }, NoscorePocketType.Main, 0);
        }

        [TestMethod]
        public async Task TheExperienceIsGainedAndTheCardUsedUp()
        {
            _session.Character.HeroLevel = CardLevel;

            await UseAsync();

            Assert.AreEqual(CardExperience, _session.Character.HeroLevelXp);
            Assert.AreEqual(0, ItemsLeft());
            Assert.AreEqual(Game18NConstString.ReceivedChampionXpFromItem, _session.LastPackets.OfType<MsgiPacket>().Last().Message);
        }

        [TestMethod]
        public async Task ALowerChampionLevelKeepsTheCard()
        {
            _session.Character.HeroLevel = CardLevel - 1;

            await UseAsync();

            Assert.AreEqual(0, _session.Character.HeroLevelXp);
            Assert.AreEqual(1, ItemsLeft());
            Assert.AreEqual(Game18NConstString.ChampionLevelTooLowForItem, _session.LastPackets.OfType<MsgiPacket>().Last().Message);
        }

        [TestMethod]
        public async Task TheLastChampionLevelKeepsTheCard()
        {
            _session.Character.HeroLevel = Curve.MaxLevel;

            await UseAsync();

            Assert.AreEqual(1, ItemsLeft());
            Assert.AreEqual(Game18NConstString.CantUseItem, _session.LastPackets.OfType<SayiPacket>().Last().Message);
        }

        private int ItemsLeft() => _session.Character.Inventory.CountItem(ItemVNum);

        private Task UseAsync() =>
            World.Create<ChampionExperienceCardHandler>().HandleRoutedAsync(ItemUse.By(_session, _item));
    }
}
