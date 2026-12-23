//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.StandingCards;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService.StandingCards
{
    [TestClass]
    public class WornPieceRuleTests
    {
        private const short ArmourVNum = 8829;
        private const short ArmourCard = 4310;
        private const short OtherCard = 4311;
        private const short UnrelatedCard = 40;

        private TestWorld World;
        private ClientSession Session;
        private IBuffService Buffs;
        private StandingCardService Service;
        private InventoryItemInstance Armour;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            var cards = World.Freeze<Mock<ICardCatalog>>();
            cards.Setup(c => c.GetItemBCards(It.IsAny<short>())).Returns([]);
            cards.Setup(c => c.GetItemBCards(ArmourVNum)).Returns([
                new BCardDto
                {
                    Type = BCardEffect.GuaranteedBuffOnOwnerOnly.Type(),
                    SubType = BCardEffect.GuaranteedBuffOnOwnerOnly.SubType(),
                    FirstData = ArmourCard,
                },
            ]);
            cards.Setup(c => c.IsGrantedWhileWorn(It.IsIn(ArmourCard, OtherCard))).Returns(true);
            cards.Setup(c => c.GetCard(It.IsAny<short>())).Returns((short id) => new CardDto { CardId = id });
            cards.Setup(c => c.GetCardBCards(It.IsAny<short>())).Returns([]);
            Buffs = World.Create<BuffService>();
            World.Inject(Buffs);
            Service = World.Create<StandingCardService>();
        }

        [TestMethod]
        public async Task WearingThePieceGivesItsCard()
        {
            await new Spec("Wearing the piece gives its card")
                .Given(TheCharacterWearsTheArmour)
                .WhenAsync(TheCardsAreRefreshed)
                .Then(CharacterShouldOnlyHaveTheCards_, new[] { ArmourCard })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TakingThePieceOffTakesItsCardAway()
        {
            await new Spec("Taking the piece off takes its card away")
                .Given(TheCharacterWearsTheArmour)
                .AndAsync(TheCardsAreRefreshed)
                .And(TheArmourIsTakenOff)
                .WhenAsync(TheCardsAreRefreshed)
                .Then(CharacterShouldOnlyHaveTheCards_, new short[0])
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACardGrantedByAPieceNoLongerWornIsTakenAway()
        {
            await new Spec("A card granted by a piece no longer worn is taken away")
                .GivenAsync(TheCharacterHasTheCard_, OtherCard)
                .And(TheCharacterWearsTheArmour)
                .WhenAsync(TheCardsAreRefreshed)
                .Then(CharacterShouldOnlyHaveTheCards_, new[] { ArmourCard })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OtherCardsAreLeftAlone()
        {
            await new Spec("Other cards are left alone")
                .GivenAsync(TheCharacterHasTheCard_, UnrelatedCard)
                .WhenAsync(TheCardsAreRefreshed)
                .Then(CharacterShouldOnlyHaveTheCards_, new[] { UnrelatedCard })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APieceInTheBagGivesNothing()
        {
            await new Spec("A piece in the bag gives nothing")
                .Given(TheCharacterWearsTheArmour)
                .And(TheArmourIsTakenOff)
                .WhenAsync(TheCardsAreRefreshed)
                .Then(CharacterShouldOnlyHaveTheCards_, new short[0])
                .ExecuteAsync();
        }

        private void TheCharacterWearsTheArmour()
        {
            var item = new Item
            {
                VNum = ArmourVNum,
                Type = NoscorePocketType.Equipment,
                ItemType = ItemType.Armor,
                EquipmentSlot = EquipmentType.Armor,
            };
            var armour = new WearableInstance(item, new Mock<ILogger<WearableInstance>>().Object, World.LogLanguageLocalizer);
            Armour = InventoryItemInstance.Create(armour, Session.Character.CharacterId);
            Armour.Slot = (short)EquipmentType.Armor;
            Armour.Type = NoscorePocketType.Wear;
            Session.Character.Inventory[Armour.ItemInstanceId] = Armour;
        }

        private void TheArmourIsTakenOff()
        {
            Armour.Type = NoscorePocketType.Equipment;
            Armour.Slot = 0;
        }

        private Task TheCharacterHasTheCard_(short cardId) =>
            Buffs.ApplyPermanentAsync(Session.Character, new CardDto { CardId = cardId }, []);

        private Task TheCardsAreRefreshed() => Service.RefreshAsync(Session.Character);

        private void CharacterShouldOnlyHaveTheCards_(short[] cards) =>
            CollectionAssert.AreEquivalent(cards, Buffs.GetActiveBuffs(Session.Character).Select(b => b.CardId).ToArray());
    }
}
