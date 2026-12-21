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
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using Moq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.NpcExchangeService
{
    [TestClass]
    public class NpcExchangeServiceTests
    {
        private const short LeftHalf = 5917;
        private const short RightHalf = 5918;
        private const short Seal = 5922;
        private const short Claw = 2522;
        private const short SwordsmanCard = 4500;
        private const short ArcherCard = 4501;
        private const short YellowPumpkinSweet = 2322;
        private const short HalloweenCostumeScroll = 1915;
        private const short ExchangeDialog = 464;
        private const short HappyWord = 1611;
        private const short HappyNewYearGoldenBox = 1621;
        private const short Pumpkin = 2314;
        private const short MalcolmsHalloweenBox = 1539;
        private const short EvasHalloweenBox = 1540;
        private const short MalcolmMixDialog = 6;
        private const short EvaEnergyDialog = 9;
        private const short Rice = 1233;
        private const short RaidSealOfGrasslin = 1234;
        private const short BagOfSweets = 1917;
        private const short JackOLanternRaidSeal = 1916;
        private const short HalloweenBlessing = 375;
        private const short LentSwordsmanCard = 4494;
        private const short LentArcherCard = 4495;
        private const short GlacierStone = 4504;
        private const short IcyScroll = 5518;

        private TestWorld World;
        private ClientSession _session;
        private IItemGenerationService _itemProvider;
        private GameObject.Services.NpcExchangeService.NpcExchangeService _service;
        private NpcComponentBundle _npc;
        private Mock<IBuffService> _buffs;
        private CardDto _halloweenBlessing;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            World.WorldConfiguration.Value.BackpackSize = 48;
            var items = new List<ItemDto>
            {
                new Item { VNum = LeftHalf, Type = NoscorePocketType.Main },
                new Item { VNum = RightHalf, Type = NoscorePocketType.Main },
                new Item { VNum = Seal, Type = NoscorePocketType.Main },
                new Item { VNum = Claw, Type = NoscorePocketType.Etc },
                new Item { VNum = SwordsmanCard, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist, Class = 2 },
                new Item { VNum = ArcherCard, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist, Class = 4 },
                new Item { VNum = YellowPumpkinSweet, Type = NoscorePocketType.Main },
                new Item { VNum = HalloweenCostumeScroll, Type = NoscorePocketType.Main },
                new Item { VNum = HappyWord, Type = NoscorePocketType.Main },
                new Item { VNum = HappyNewYearGoldenBox, Type = NoscorePocketType.Main },
                new Item { VNum = Pumpkin, Type = NoscorePocketType.Main },
                new Item { VNum = MalcolmsHalloweenBox, Type = NoscorePocketType.Main },
                new Item { VNum = EvasHalloweenBox, Type = NoscorePocketType.Main },
                new Item { VNum = Rice, Type = NoscorePocketType.Main },
                new Item { VNum = RaidSealOfGrasslin, Type = NoscorePocketType.Main },
                new Item { VNum = BagOfSweets, Type = NoscorePocketType.Main },
                new Item { VNum = JackOLanternRaidSeal, Type = NoscorePocketType.Main },
                new Item { VNum = LentSwordsmanCard, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist, Class = 2 },
                new Item { VNum = LentArcherCard, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist, Class = 4 },
                new Item { VNum = GlacierStone, Type = NoscorePocketType.Equipment, ItemType = ItemType.Jewelery },
                new Item { VNum = IcyScroll, Type = NoscorePocketType.Main },
            };
            World.Inject(items);
            World.Inject<IItemCatalog>(World.Create<ItemCatalog>());
            _itemProvider = World.GenerateItemProvider();
            World.Inject(_itemProvider);
            World.Inject(new List<NpcExchangeDto>
            {
                new() { NpcExchangeId = 1, Runner = NrunRunnerType.ExchangeForGrenigasRaidSeal, ItemVNum = Seal, Amount = 1 },
                new() { NpcExchangeId = 2, Runner = NrunRunnerType.ExchangeForSP5, ItemVNum = SwordsmanCard, Amount = 1 },
                new() { NpcExchangeId = 3, Runner = NrunRunnerType.ExchangeForSP5, ItemVNum = ArcherCard, Amount = 1 },
                new() { NpcExchangeId = 4, Runner = NrunRunnerType.ExchangeForSP6, ItemVNum = Seal, Amount = 1 },
                new() { NpcExchangeId = 5, Runner = NrunRunnerType.ExchangeForHalloweenCostumeScroll, ItemVNum = HalloweenCostumeScroll, Amount = 1 },
                new() { NpcExchangeId = 6, Runner = NrunRunnerType.ExchangeForHappyNewYearGoldenBox_x10, ItemVNum = HappyNewYearGoldenBox, Amount = 10 },
                new() { NpcExchangeId = 7, Runner = NrunRunnerType.ExchangeForHalloweenBox, ItemVNum = MalcolmsHalloweenBox, Amount = 1, Dialog = MalcolmMixDialog },
                new() { NpcExchangeId = 8, Runner = NrunRunnerType.ExchangeForHalloweenBox, ItemVNum = EvasHalloweenBox, Amount = 1, Dialog = EvaEnergyDialog },
                new() { NpcExchangeId = 9, Runner = NrunRunnerType.ExchangeForEasterGrasslinSeal, ItemVNum = RaidSealOfGrasslin, Amount = 1, Gold = 20000 },
                new() { NpcExchangeId = 10, Runner = NrunRunnerType.ExchangeForJackOLanternSealPlusHalloweenBlessing, ItemVNum = JackOLanternRaidSeal, Amount = 1, CardId = HalloweenBlessing },
                new() { NpcExchangeId = 11, Runner = NrunRunnerType.GetQuestReturnBorrowedPowder, ItemVNum = GlacierStone, Amount = 1, BonusItemVNum = IcyScroll, BonusAmount = 1 },
                new() { NpcExchangeId = 12, Runner = NrunRunnerType.GetQuestReturnBorrowedPowder, ItemVNum = GlacierStone, Amount = 1, BonusItemVNum = IcyScroll, BonusAmount = 1 },
            });
            World.Inject(new List<NpcExchangeMaterialDto>
            {
                new() { NpcExchangeMaterialId = 1, NpcExchangeId = 1, ItemVNum = LeftHalf, Amount = 1 },
                new() { NpcExchangeMaterialId = 2, NpcExchangeId = 1, ItemVNum = RightHalf, Amount = 1 },
                new() { NpcExchangeMaterialId = 3, NpcExchangeId = 2, ItemVNum = Claw, Amount = 50 },
                new() { NpcExchangeMaterialId = 4, NpcExchangeId = 3, ItemVNum = Claw, Amount = 50 },
                new() { NpcExchangeMaterialId = 5, NpcExchangeId = 5, ItemVNum = YellowPumpkinSweet, Amount = 10 },
                new() { NpcExchangeMaterialId = 6, NpcExchangeId = 6, ItemVNum = HappyWord, Amount = 10 },
                new() { NpcExchangeMaterialId = 7, NpcExchangeId = 7, ItemVNum = Pumpkin, Amount = 10 },
                new() { NpcExchangeMaterialId = 8, NpcExchangeId = 8, ItemVNum = Pumpkin, Amount = 10 },
                new() { NpcExchangeMaterialId = 9, NpcExchangeId = 9, ItemVNum = Rice, Amount = 3 },
                new() { NpcExchangeMaterialId = 10, NpcExchangeId = 10, ItemVNum = BagOfSweets, Amount = 1 },
                new() { NpcExchangeMaterialId = 11, NpcExchangeId = 11, ItemVNum = LentSwordsmanCard, Amount = 1 },
                new() { NpcExchangeMaterialId = 12, NpcExchangeId = 12, ItemVNum = LentArcherCard, Amount = 1 },
            });
            World.Inject(new[]
            {
                NrunRunnerType.ExchangeForGrenigasRaidSeal, NrunRunnerType.ExchangeForSP5, NrunRunnerType.ExchangeForSP6,
                NrunRunnerType.ExchangeForHalloweenCostumeScroll, NrunRunnerType.ExchangeForHappyNewYearGoldenBox_x10,
                NrunRunnerType.ExchangeForEasterGrasslinSeal, NrunRunnerType.ExchangeForJackOLanternSealPlusHalloweenBlessing,
                NrunRunnerType.GetQuestReturnBorrowedPowder,
            }.Select(runner => new NpcTalkButtonDto { NpcTalkButtonId = Guid.NewGuid(), DialogId = ExchangeDialog, Runner = runner })
                .Concat(new[] { MalcolmMixDialog, EvaEnergyDialog }.Select(dialog => new NpcTalkButtonDto
                {
                    NpcTalkButtonId = Guid.NewGuid(), DialogId = dialog, Runner = NrunRunnerType.ExchangeForHalloweenBox,
                }))
                .ToList());
            World.UseReal<INpcTalkButtonCatalog, NpcTalkButtonCatalog>();
            _npc = NpcWithDialog(1, ExchangeDialog);
            _halloweenBlessing = new CardDto { CardId = HalloweenBlessing, Duration = 18000 };
            var cards = World.Freeze<Mock<ICardCatalog>>();
            cards.Setup(c => c.GetCard(HalloweenBlessing)).Returns(_halloweenBlessing);
            cards.Setup(c => c.GetCardBCards(HalloweenBlessing)).Returns(Array.Empty<BCardDto>());
            _buffs = World.Freeze<Mock<IBuffService>>();
            _service = World.Create<GameObject.Services.NpcExchangeService.NpcExchangeService>();
        }

        [TestMethod]
        public async Task TheMaterialsAreTradedForTheItem()
        {
            await new Spec("Both halves of the seal are taken and the whole seal given")
                .Given(TheCharacterHas__, LeftHalf, (short)1)
                .And(TheCharacterHas__, RightHalf, (short)1)
                .WhenAsync(Exchanging_, NrunRunnerType.ExchangeForGrenigasRaidSeal)
                .Then(TheCharacterShouldHave__, LeftHalf, 0)
                .And(TheCharacterShouldHave__, RightHalf, 0)
                .And(TheCharacterShouldHave__, Seal, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMissingMaterialRefusesTheExchange()
        {
            await new Spec("Without the right half nothing is taken and the player is told materials are missing")
                .Given(TheCharacterHas__, LeftHalf, (short)1)
                .WhenAsync(Exchanging_, NrunRunnerType.ExchangeForGrenigasRaidSeal)
                .Then(TheCharacterShouldHave__, LeftHalf, 1)
                .And(TheCharacterShouldHave__, Seal, 0)
                .And(RawMaterialsMissingShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFullPocketKeepsTheMaterials()
        {
            await new Spec("With no room for the seal both halves are kept")
                .Given(TheBackpackHas_Slots, 2)
                .And(TheCharacterHas__, LeftHalf, (short)1)
                .And(TheCharacterHas__, RightHalf, (short)1)
                .WhenAsync(Exchanging_, NrunRunnerType.ExchangeForGrenigasRaidSeal)
                .Then(TheCharacterShouldHave__, LeftHalf, 1)
                .And(TheCharacterShouldHave__, RightHalf, 1)
                .And(TheCharacterShouldHave__, Seal, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSpecialistCardIsTheOneOfThePlayersClass()
        {
            await new Spec("An archer trading claws receives the archer's card")
                .Given(TheCharacterIsA_, CharacterClassType.Archer)
                .And(TheCharacterHas__, Claw, (short)50)
                .WhenAsync(Exchanging_, NrunRunnerType.ExchangeForSP5)
                .Then(TheCharacterShouldHave__, ArcherCard, 1)
                .And(TheCharacterShouldHave__, SwordsmanCard, 0)
                .And(TheCharacterShouldHave__, Claw, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReturningTheLentCardGivesTheStoneAndTheScroll()
        {
            await new Spec("An archer returning the lent card receives the glacier stone and the scroll")
                .Given(TheCharacterIsA_, CharacterClassType.Archer)
                .And(TheCharacterHas__, LentArcherCard, (short)1)
                .WhenAsync(Exchanging_, NrunRunnerType.GetQuestReturnBorrowedPowder)
                .Then(TheCharacterShouldHave__, LentArcherCard, 0)
                .And(TheCharacterShouldHave__, GlacierStone, 1)
                .And(TheCharacterShouldHave__, IcyScroll, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWornLentCardCannotBeReturned()
        {
            await new Spec("A lent card still worn is not taken back")
                .Given(TheCharacterHas__, LentSwordsmanCard, (short)1)
                .And(TheCharacterWearsItsCard)
                .WhenAsync(Exchanging_, NrunRunnerType.GetQuestReturnBorrowedPowder)
                .Then(TheCharacterShouldHave__, GlacierStone, 0)
                .And(TheCharacterShouldHave__, IcyScroll, 0)
                .And(RawMaterialsMissingShouldBeSent)
                .ExecuteAsync();
        }

        private void TheCharacterWearsItsCard()
        {
            var card = _session.Character.Inventory.Values.Single(i => i.ItemInstance.ItemVNum == LentSwordsmanCard);
            card.Type = NoscorePocketType.Wear;
            card.Slot = (byte)EquipmentType.Sp;
        }

        [TestMethod]
        public async Task AnExchangeWithoutItsMaterialsGivesNothing()
        {
            await new Spec("An exchange whose materials were not imported is never free")
                .WhenAsync(Exchanging_, NrunRunnerType.ExchangeForSP6)
                .Then(TheCharacterShouldHave__, Seal, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClassWithoutACardTradesNothing()
        {
            await new Spec("A martial artist has no card to receive, so the claws are kept")
                .Given(TheCharacterIsA_, CharacterClassType.MartialArtist)
                .And(TheCharacterHas__, Claw, (short)50)
                .WhenAsync(Exchanging_, NrunRunnerType.ExchangeForSP5)
                .Then(TheCharacterShouldHave__, Claw, 50)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TenYellowPumpkinSweetsBuyAHalloweenCostumeScroll()
        {
            await new Spec("Ten sweets are taken and one event costume scroll given")
                .Given(TheCharacterHas__, YellowPumpkinSweet, (short)12)
                .WhenAsync(Exchanging_, NrunRunnerType.ExchangeForHalloweenCostumeScroll)
                .Then(TheCharacterShouldHave__, YellowPumpkinSweet, 2)
                .And(TheCharacterShouldHave__, HalloweenCostumeScroll, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TooFewSweetsAreRefusedWithTheClientsMessage()
        {
            await new Spec("Nine sweets are kept and the player is told materials are missing")
                .Given(TheCharacterHas__, YellowPumpkinSweet, (short)9)
                .WhenAsync(Exchanging_, NrunRunnerType.ExchangeForHalloweenCostumeScroll)
                .Then(TheCharacterShouldHave__, YellowPumpkinSweet, 9)
                .And(TheCharacterShouldHave__, HalloweenCostumeScroll, 0)
                .And(RawMaterialsMissingShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnNpcWhoseDialogDoesNotOfferTheExchangeTradesNothing()
        {
            await new Spec("Another NPC's dialog has no sweets exchange, so the sweets are kept")
                .Given(TheCharacterHas__, YellowPumpkinSweet, (short)10)
                .WhenAsync(ExchangingWithAnotherNpc_, NrunRunnerType.ExchangeForHalloweenCostumeScroll)
                .Then(TheCharacterShouldHave__, YellowPumpkinSweet, 10)
                .And(TheCharacterShouldHave__, HalloweenCostumeScroll, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TenHappyWordsBuyTenGoldenBoxes()
        {
            await new Spec("The ten-times button takes ten words and gives ten boxes")
                .Given(TheCharacterHas__, HappyWord, (short)11)
                .WhenAsync(Exchanging_, NrunRunnerType.ExchangeForHappyNewYearGoldenBox_x10)
                .Then(TheCharacterShouldHave__, HappyWord, 1)
                .And(TheCharacterShouldHave__, HappyNewYearGoldenBox, 10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NineHappyWordsAreRefusedByTheTenTimesButton()
        {
            await new Spec("Nine words are kept and the player is told materials are missing")
                .Given(TheCharacterHas__, HappyWord, (short)9)
                .WhenAsync(Exchanging_, NrunRunnerType.ExchangeForHappyNewYearGoldenBox_x10)
                .Then(TheCharacterShouldHave__, HappyWord, 9)
                .And(TheCharacterShouldHave__, HappyNewYearGoldenBox, 0)
                .And(RawMaterialsMissingShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EachNpcGivesItsOwnHalloweenBoxForThePumpkins()
        {
            await new Spec("Malcolm Mix gives his box and Eva Energy hers for the same ten pumpkins")
                .Given(TheCharacterHas__, Pumpkin, (short)20)
                .WhenAsync(ExchangingWithTheNpcOfDialog__, NrunRunnerType.ExchangeForHalloweenBox, MalcolmMixDialog)
                .AndAsync(ExchangingWithTheNpcOfDialog__, NrunRunnerType.ExchangeForHalloweenBox, EvaEnergyDialog)
                .Then(TheCharacterShouldHave__, Pumpkin, 0)
                .And(TheCharacterShouldHave__, MalcolmsHalloweenBox, 1)
                .And(TheCharacterShouldHave__, EvasHalloweenBox, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheGrasslinSealTakesItsGoldWithTheMaterials()
        {
            await new Spec("The rice and 20000 gold are taken for the raid seal")
                .Given(TheCharacterHas__, Rice, (short)3)
                .And(TheCharacterHas_Gold, 25000L)
                .WhenAsync(Exchanging_, NrunRunnerType.ExchangeForEasterGrasslinSeal)
                .Then(TheCharacterShouldHave__, Rice, 0)
                .And(TheCharacterShouldHave_Gold, 5000L)
                .And(TheCharacterShouldHave__, RaidSealOfGrasslin, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TooLittleGoldKeepsTheMaterials()
        {
            await new Spec("With 19999 gold the rice and the gold are kept and no seal is given")
                .Given(TheCharacterHas__, Rice, (short)3)
                .And(TheCharacterHas_Gold, 19999L)
                .WhenAsync(Exchanging_, NrunRunnerType.ExchangeForEasterGrasslinSeal)
                .Then(TheCharacterShouldHave__, Rice, 3)
                .And(TheCharacterShouldHave_Gold, 19999L)
                .And(TheCharacterShouldHave__, RaidSealOfGrasslin, 0)
                .And(NotEnoughGoldShouldBeSaid)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABagOfSweetsGivesTheRaidSealAndTheHalloweenBlessing()
        {
            await new Spec("The bag is taken, the raid seal given and the Halloween Blessing cast on the player")
                .Given(TheCharacterHas__, BagOfSweets, (short)1)
                .WhenAsync(Exchanging_, NrunRunnerType.ExchangeForJackOLanternSealPlusHalloweenBlessing)
                .Then(TheCharacterShouldHave__, BagOfSweets, 0)
                .And(TheCharacterShouldHave__, JackOLanternRaidSeal, 1)
                .And(TheHalloweenBlessingShouldBeCast)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WithoutABagOfSweetsNoBlessingIsCast()
        {
            await new Spec("Without a bag nothing is given and no buff is cast")
                .WhenAsync(Exchanging_, NrunRunnerType.ExchangeForJackOLanternSealPlusHalloweenBlessing)
                .Then(TheCharacterShouldHave__, JackOLanternRaidSeal, 0)
                .And(NoBuffShouldBeCast)
                .ExecuteAsync();
        }

        private NpcComponentBundle NpcWithDialog(int npcId, short dialog)
        {
            var map = World.GetBaseMap(TestWorld.TestMapId);
            return new NpcComponentBundle(map.EcsWorld.CreateNpc(npcId, new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 10 }, map,
                1, 1, 0, 1, 1, false, false, dialog, 0, 0, null), map.EcsWorld);
        }

        private void TheBackpackHas_Slots(int slots) => World.WorldConfiguration.Value.BackpackSize = (byte)slots;

        private void TheCharacterIsA_(CharacterClassType characterClass) => _session.Character.Class = characterClass;

        private void TheCharacterHas__(short vnum, short amount) =>
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_itemProvider.Create(vnum, amount), _session.Character.CharacterId));

        private Task Exchanging_(NrunRunnerType runner) => _service.ExchangeAsync(_session, _npc, runner);

        private Task ExchangingWithTheNpcOfDialog__(NrunRunnerType runner, short dialog) =>
            _service.ExchangeAsync(_session, NpcWithDialog(dialog, dialog), runner);

        private void TheCharacterHas_Gold(long gold) => _session.Character.Gold = gold;

        private void TheCharacterShouldHave_Gold(long gold) => Assert.AreEqual(gold, _session.Character.Gold);

        private void NotEnoughGoldShouldBeSaid() =>
            Assert.AreEqual(Game18NConstString.NotEnoughGold, _session.LastPackets.OfType<SayiPacket>().Last().Message);

        private void TheHalloweenBlessingShouldBeCast()
        {
            var player = _session.Character.VisualId;
            _buffs.Verify(b => b.ApplyAsync(It.Is<IAliveEntity>(e => e.VisualId == player), _halloweenBlessing,
                It.IsAny<IReadOnlyList<BCardDto>>(), It.Is<IAliveEntity?>(e => e != null && e.VisualId == player), -1), Times.Once);
        }

        private void NoBuffShouldBeCast() =>
            _buffs.Verify(b => b.ApplyAsync(It.IsAny<IAliveEntity>(), It.IsAny<CardDto>(), It.IsAny<IReadOnlyList<BCardDto>>(),
                It.IsAny<IAliveEntity?>(), It.IsAny<int>()), Times.Never);

        private Task ExchangingWithAnotherNpc_(NrunRunnerType runner) =>
            _service.ExchangeAsync(_session, NpcWithDialog(2, 12), runner);

        private void TheCharacterShouldHave__(short vnum, int amount) =>
            Assert.AreEqual(amount, _session.Character.Inventory.CountItem(vnum));

        private void RawMaterialsMissingShouldBeSent() =>
            Assert.AreEqual(Game18NConstString.RawMaterialsMissing, _session.LastPackets.OfType<MsgiPacket>().First().Message);
    }
}
