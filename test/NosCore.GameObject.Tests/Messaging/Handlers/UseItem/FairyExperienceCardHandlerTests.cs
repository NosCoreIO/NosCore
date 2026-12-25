//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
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
    public class FairyExperienceCardHandlerTests
    {
        private const short ItemVNum = 13593;
        private const short FairyLevel = 40;
        private const short LastFairyLevel = 70;
        private const int CardExperience = 1_000;

        private TestWorld World;
        private ClientSession _session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.UseReal<IExperienceProgressionService, ExperienceProgressionService>();
            _session = await World.CreateSessionAsync();
        }

        [TestMethod]
        public async Task TheWornFairyGainsTheExperienceAndTheCardIsUsedUp()
        {
            var fairy = WearFairy(FairyLevel);

            await UseAsync(ItemEffectType.FairyExperienceCard);

            Assert.AreEqual(CardExperience, fairy.Xp);
            Assert.AreEqual(0, ItemsLeft());
            PacketAssert.AreEqual(_session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.FairyExp, 4, CardExperience),
                _session.LastPackets.OfType<SayiPacket>().Single());
        }

        [TestMethod]
        public async Task WithoutAFairyTheCardIsKept()
        {
            await UseAsync(ItemEffectType.FairyExperienceCard);

            Assert.AreEqual(1, ItemsLeft());
            Assert.AreEqual(Game18NConstString.NoFairyWithYou, _session.LastPackets.OfType<MsgiPacket>().Last().Message);
        }

        [TestMethod]
        public async Task AFairyAtItsLastLevelKeepsTheCard()
        {
            WearFairy(LastFairyLevel);

            await UseAsync(ItemEffectType.FairyExperienceCard);

            AssertRefused();
        }

        [TestMethod]
        public async Task ASteamDroneCardIsKeptForAnotherFairy()
        {
            var fairy = WearFairy(FairyLevel);

            await UseAsync(ItemEffectType.SteamDroneExperienceCard);

            Assert.AreEqual(0, fairy.Xp ?? 0);
            AssertRefused();
        }

        [TestMethod]
        public async Task ASteamDroneTakesItsOwnCard()
        {
            var drone = WearFairy(FairyLevel, isHeroic: true);

            await UseAsync(ItemEffectType.SteamDroneExperienceCard);

            Assert.AreEqual(CardExperience, drone.Xp);
            Assert.AreEqual(0, ItemsLeft());
        }

        private void AssertRefused()
        {
            Assert.AreEqual(1, ItemsLeft());
            Assert.AreEqual(Game18NConstString.CantUseItem, _session.LastPackets.OfType<SayiPacket>().Last().Message);
        }

        private WearableInstance WearFairy(short level, bool isHeroic = false)
        {
            var fairy = new WearableInstance(new Item
            {
                VNum = 274, Type = NoscorePocketType.Equipment, ItemType = ItemType.Jewelery, EquipmentSlot = EquipmentType.Fairy,
                ElementRate = level, MaxElementRate = LastFairyLevel, IsHeroic = isHeroic,
            }, NullLogger<WearableInstance>.Instance, World.LogLanguageLocalizer) { Amount = 1 };
            _session.Character.Hold(fairy, NoscorePocketType.Wear, (short)EquipmentType.Fairy);
            return fairy;
        }

        private int ItemsLeft() => _session.Character.Inventory.CountItem(ItemVNum);

        private Task UseAsync(ItemEffectType effect) =>
            World.Create<FairyExperienceCardHandler>().HandleRoutedAsync(ItemUse.By(_session, _session.Character.Hold(new ItemInstance(new Item
            {
                VNum = ItemVNum, Type = NoscorePocketType.Main, ItemType = ItemType.Special, Effect = effect, EffectValue = CardExperience,
            }) { Amount = 1 }, NoscorePocketType.Main, 0)));
    }
}
