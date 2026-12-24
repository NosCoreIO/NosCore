//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class ApplyCardHandlerTests
    {
        private TestWorld World;
        private const short AntibioticsVNum = 2178;
        private const short ImmunityCardId = 105;
        private const short InfectionCardId = 104;
        private const short MightyShieldVNum = 1071;
        private const short InvincibilityShieldCardId = 53;
        private const short RecoveryChestVNum = 1067;
        private const short ZombieGroup = 83;

        private ClientSession _session;
        private BuffService _buffs;
        private ApplyCardHandler _handler;
        private InventoryItemInstance _antibiotics;
        private CardDto _infection;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            var cards = World.Freeze<Mock<ICardCatalog>>();
            var immunity = new CardDto { CardId = ImmunityCardId, GroupId = ZombieGroup, Level = 5, Duration = 3000 };
            _infection = new CardDto { CardId = InfectionCardId, GroupId = ZombieGroup, Level = 4, Duration = 600 };
            cards.Setup(c => c.GetCard(ImmunityCardId)).Returns(immunity);
            cards.Setup(c => c.GetCard(InfectionCardId)).Returns(_infection);
            cards.Setup(c => c.GetCard(0)).Returns(new CardDto { CardId = 0, Duration = 600 });
            cards.Setup(c => c.GetItemCard(MightyShieldVNum)).Returns(new CardDto { CardId = InvincibilityShieldCardId, Duration = 300 });
            cards.Setup(c => c.GetCardBCards(It.IsAny<short>())).Returns(Array.Empty<BCardDto>());
            _buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(_buffs);
            _handler = World.Create<ApplyCardHandler>();
        }

        private Instant Now => World.Clock.GetCurrentInstant();

        [TestMethod]
        public async Task TheAntibioticsGiveFiveMinutesOfZombieImmunityAndAreUsedUp()
        {
            GiveAntibiotics(ItemEffectType.ApplyCard, 2);

            await UseAsync();

            var buff = Buff(ImmunityCardId);
            Assert.IsNotNull(buff);
            Assert.AreEqual(300, (int)(buff.ExpiresAt - Now).TotalSeconds);
            Assert.AreEqual(1, _session.Character.Inventory.CountItem(AntibioticsVNum));
        }

        [TestMethod]
        public async Task TheAntibioticsCureAZombieInfection()
        {
            await _buffs.ApplyAsync(_session.Character, _infection, Array.Empty<BCardDto>(), null);
            GiveAntibiotics(ItemEffectType.ApplyCard, 1);

            await UseAsync();

            Assert.IsNull(Buff(InfectionCardId));
            Assert.IsNotNull(Buff(ImmunityCardId));
        }

        [TestMethod]
        public async Task ADeadCharacterKeepsTheAntibiotics()
        {
            GiveAntibiotics(ItemEffectType.ApplyCard, 1);
            _session.Character.IsAlive = false;

            await UseAsync();

            Assert.IsNull(Buff(ImmunityCardId));
            Assert.AreEqual(1, _session.Character.Inventory.CountItem(AntibioticsVNum));
        }

        [TestMethod]
        public async Task AMightyShieldGivesTheCardOfItsBuffRow()
        {
            GiveItem(MightyShieldVNum, ItemEffectType.ApplyCard, 0, 2);

            await UseAsync();

            Assert.IsNotNull(Buff(InvincibilityShieldCardId));
            Assert.IsNull(Buff(0));
            Assert.AreEqual(1, _session.Character.Inventory.CountItem(MightyShieldVNum));
        }

        [TestMethod]
        public async Task AnItemThatNamesNoCardIsKept()
        {
            GiveItem(RecoveryChestVNum, ItemEffectType.ApplyCard, 0, 1);

            await UseAsync();

            Assert.IsNull(Buff(0));
            Assert.AreEqual(1, _session.Character.Inventory.CountItem(RecoveryChestVNum));
        }

        [TestMethod]
        public async Task AnotherEffectIsLeftToItsOwnHandler()
        {
            GiveAntibiotics(ItemEffectType.BuffPotions, 1);

            await UseAsync();

            Assert.IsNull(Buff(ImmunityCardId));
            Assert.AreEqual(1, _session.Character.Inventory.CountItem(AntibioticsVNum));
        }

        private BuffInstance? Buff(short cardId) =>
            _buffs.GetActiveBuffs(_session.Character).FirstOrDefault(b => b.CardId == cardId);

        private void GiveAntibiotics(ItemEffectType effect, short amount) =>
            GiveItem(AntibioticsVNum, effect, ImmunityCardId, amount);

        private void GiveItem(short vnum, ItemEffectType effect, short effectValue, short amount)
        {
            var item = new Item
            {
                VNum = vnum,
                Type = NoscorePocketType.Etc,
                ItemType = ItemType.Magical,
                Effect = effect,
                EffectValue = effectValue,
            };
            var instance = new ItemInstance(item) { Amount = amount };
            _antibiotics = _session.Character.Hold(instance, NoscorePocketType.Etc, 0);
        }

        private Task UseAsync() => _handler.HandleRoutedAsync(ItemUse.By(_session, _antibiotics, mode: 1, type: PocketType.Etc));
    }
}
