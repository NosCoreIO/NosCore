//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Dto;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.ProductionService;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Production;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.ProductionService
{
    [TestClass]
    public class ProductionServiceTests
    {
        private TestWorld World;
        private const int NpcId = 100;
        private const short Material = 1012;
        private const short Product = 1013;
        private const short Scroll = 1014;
        private const byte ScrollSlot = 9;
        private const short OtherScroll = 1016;
        private const short ScrollProduct = 1015;
        private const short Filler = 1258;
        private const short Sword = 1;
        private const short BronzeSword = 22;
        private const short Tools = 1039;
        private const short Weapon = 4913;
        private const short Armour = 4919;
        private const short Shell = 565;
        private const short AnyShell = 8761;

        private ClientSession _session;
        private IItemGenerationService _itemProvider;
        private GameObject.Services.ProductionService.ProductionService _service;
        private InventoryItemInstance _materialStack;
        private Mock<IGameEventDispatcher> _gameEvents;
        private Mock<IQuestService> _quests;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            World.ItemList.Add(new GameObject.Services.ItemGenerationService.Item.Item { VNum = Shell, Type = NoscorePocketType.Equipment, ItemType = ItemType.Shell });
            World.ItemList.Add(new GameObject.Services.ItemGenerationService.Item.Item
            {
                VNum = AnyShell, Type = NoscorePocketType.Equipment, ItemType = ItemType.Shell, AnyShellMinimumRarity = 4, AnyShellMaximumRarity = 5
            });
            World.ItemList.AddRange([
                new ItemDto { VNum = Weapon, Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon, EquipmentSlot = EquipmentType.SecondaryWeapon },
                new ItemDto { VNum = Armour, Type = NoscorePocketType.Equipment, ItemType = ItemType.Armor, EquipmentSlot = EquipmentType.Armor },
                new ItemDto { VNum = BronzeSword, Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon },
                new ItemDto { VNum = Tools, Type = NoscorePocketType.Main, ItemType = ItemType.Production, Effect = ItemEffectType.OpenProduction },
                new ItemDto { VNum = OtherScroll, Type = NoscorePocketType.Main, ItemType = ItemType.Production, Effect = ItemEffectType.OpenProduction }
            ]);
            _itemProvider = World.GenerateItemProvider();
            World.Inject(new List<RecipeDto>
            {
                new() { RecipeId = 1, ScrollVNum = Scroll, ItemVNum = ScrollProduct, Amount = 1 },
                new() { RecipeId = 2, ScrollVNum = Scroll, ItemVNum = 1, Amount = 0 },
                new() { RecipeId = 3, MapNpcId = NpcId, ItemVNum = Product, Amount = 2 },
                new() { RecipeId = 4, ScrollVNum = Tools, ItemVNum = BronzeSword, Amount = 1 },
                new() { RecipeId = 5, ScrollVNum = OtherScroll, ItemVNum = ScrollProduct, Amount = 1 }
            });
            World.Inject(new List<RecipeItemDto>
            {
                new() { RecipeId = 1, ItemVNum = Material, Amount = 3 },
                new() { RecipeId = 3, ItemVNum = Material, Amount = 5 },
                new() { RecipeId = 4, ItemVNum = Tools, Amount = 1 },
                new() { RecipeId = 4, ItemVNum = Material, Amount = 1 },
                new() { RecipeId = 5, ItemVNum = Material, Amount = 1 }
            });
            _gameEvents = World.Freeze<Mock<IGameEventDispatcher>>();
            _quests = World.Freeze<Mock<IQuestService>>();
            World.UseReal<IChampionProductionService, ChampionProductionService>();
            World.UseReal<INpcDialogService, GameObject.Services.NpcDialogService.NpcDialogService>();
            _service = World.Create<GameObject.Services.ProductionService.ProductionService>();
        }

        [TestMethod]
        public async Task UsingAScrollListsItsRecipesInTheScrollWindow()
        {
            await new Spec("Using a production scroll lists what it makes, then opens the scroll's production window")
                .WhenAsync(TheScrollIsUsed)
                .Then(TheScrollRecipeListShouldBeSentBeforeTheWindow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AScrollRecipeShowsItsMaterialsWhileTheScrollIsHeld()
        {
            await new Spec("Asking about a scroll recipe is answered when the character holds the scroll")
                .Given(TheCharacterHoldsTheScroll)
                .WhenAsync(TheScrollRecipeIsShown)
                .Then(TheScrollMaterialsShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ProducingFromAScrollNeedsNoNpc()
        {
            await new Spec("A scroll recipe is produced anywhere, taking the materials and keeping the scroll")
                .Given(TheCharacterHoldsTheScroll)
                .And(TheCharacterHas_Materials, (short)4)
                .WhenAsync(TheScrollItemIsProduced)
                .Then(TheCharacterShouldHave_Materials, 1)
                .And(TheCharacterShouldHave_ScrollProducts, 1)
                .And(TheCharacterShouldStillHoldTheScroll)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(Weapon, 99, 1)]
        [DataRow(Weapon, 30, 4)]
        [DataRow(Weapon, 50, 3)]
        [DataRow(Weapon, 15, 5)]
        [DataRow(Armour, 0, 7)]
        [DataRow(Shell, 0, 0)]
        public async Task OnlyWeaponsAndArmourMadeByAnNpcRollARarity(short vnum, int roll, int rarity)
        {
            await new Spec("An NPC rolls the rarity of a weapon or armour and reports it in the bag and the production notice")
                .Given(TheNpcMakes_From_, vnum, Material)
                .And(TheCharacterHas_Materials, (short)1)
                .And(TheRarityRollIs_, roll)
                .WhenAsync(Producing_, vnum)
                .Then(Item_ShouldHaveRarity_, vnum, rarity)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReworkingAWeaponSkipsTheOrdinaryProductionRoll()
        {
            await new Spec("Reworking an existing weapon skips the roll for ordinary NPC production")
                .Given(TheNpcMakes_From_, Weapon, Sword)
                .And(TheCharacterHas_InSlot_OfRarity_, Sword, (short)0, (sbyte)3)
                .WhenAsync(Producing_, Weapon)
                .Then(TheProductionRarityShouldNotBeRolled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ExchangingForAWeaponDoesNotRollARarity()
        {
            await new Spec("Exchanging materials for a weapon keeps rarity zero")
                .Given(TheNpcMakes_From_, Weapon, Material)
                .And(TheNpcsRecipesAreExchanges)
                .And(TheCharacterHas_Materials, (short)1)
                .WhenAsync(Producing_, Weapon)
                .Then(Item_ShouldHaveRarity_, Weapon, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SwordsmenToolsMakeABronzeSwordOfRarityZero()
        {
            await new Spec("A Bronze Sword made with Production Tools for Swordsmen has rarity 0 and upgrade +0")
                .Given(TheCharacterHasTheTools)
                .And(TheCharacterHas_Materials, (short)1)
                .WhenAsync(Producing_, BronzeSword)
                .Then(Item_ShouldHaveRarity_, BronzeSword, 0)
                .ExecuteAsync();
        }

        private void TheNpcMakes_From_(short vnum, short material)
        {
            ARecipeTakesOne_(material);
            var recipe = _session.Character.MapInstance.GetNpcById(NpcId).NotNull().Recipes.NotNull().Single(s => s.ItemVNum == Product);
            recipe.ItemVNum = vnum;
            recipe.Amount = 1;
        }

        private void TheProductionRarityShouldNotBeRolled()
        {
            Assert.AreEqual(1, _session.Character.Inventory.CountItem(Weapon));
            World.Random.Verify(r => r.Next(0, 100), Times.Never);
        }

        private void TheCharacterHasTheTools() =>
            _session.Character.Hold(_itemProvider.Create(Tools), NoscorePocketType.Main, ScrollSlot);

        private void TheRarityRollIs_(int roll) => World.Random.Setup(r => r.Next(0, 100)).Returns(roll);

        private Task Producing_(short vnum) => _service.ProduceAsync(_session, vnum);

        private void Item_ShouldHaveRarity_(short vnum, int rarity)
        {
            var made = _session.Character.Inventory.Values.Single(s => s.ItemInstance.ItemVNum == vnum);
            Assert.AreEqual(((sbyte)rarity, (byte)0), (made.ItemInstance.Rare, made.ItemInstance.Upgrade));
            PacketAssert.AreEqual(new IvnPacket
            {
                Type = PocketType.Equipment,
                IvnSubPackets = [new IvnSubPacket { Slot = made.Slot, VNum = vnum, RareAmount = (short)rarity, UpgradeDesign = 0 }]
            }, _session.LastPackets.OfType<IvnPacket>().Single(p => p.Type == PocketType.Equipment));
            PacketAssert.AreEqual(new PdtiPacket
            {
                Type = PdtiPacketType.Produced, Vnum = vnum, RecipeAmount = 1, Slot = made.Slot, ItemUpgrade = 0, Rare = (short)rarity
            }, _session.LastPackets.OfType<PdtiPacket>().Single());
        }

        [TestMethod]
        public async Task AScrollRecipeIsRefusedWithoutTheScroll()
        {
            await new Spec("Without the scroll in the inventory its recipes cannot be produced")
                .Given(TheCharacterHas_Materials, (short)4)
                .WhenAsync(TheScrollItemIsProduced)
                .Then(TheCharacterShouldHave_Materials, 4)
                .And(TheCharacterShouldHave_ScrollProducts, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(Scroll, 1)]
        [DataRow(OtherScroll, 3)]
        public async Task TheScrollWhoseWindowIsOpenGivesTheRecipe(int used, int materialsLeft)
        {
            await new Spec("Two scrolls that make the same item each take the materials their own window shows")
                .Given(TheCharacterHoldsTheScroll)
                .And(TheCharacterHoldsTheOtherScroll)
                .And(TheCharacterHas_Materials, (short)4)
                .AndAsync(Scroll_IsUsed, (short)used)
                .WhenAsync(TheScrollItemIsProduced)
                .Then(TheCharacterShouldHave_Materials, materialsLeft)
                .And(TheCharacterShouldHave_ScrollProducts, 1)
                .ExecuteAsync();
        }

        private void TheCharacterHoldsTheOtherScroll() => _session.Character.Hold(_itemProvider.Create(OtherScroll), NoscorePocketType.Main, 10);

        private Task Scroll_IsUsed(short scroll) => _service.OpenScrollAsync(_session, ScrollSlot, scroll);

        [TestMethod]
        public async Task ProducingAnnouncesWhatWasMade()
        {
            await new Spec("A finished production raises the item and the amount made")
                .Given(AnNpcAt_CellsMakes_From_Materials, 0, (short)5)
                .And(TheCharacterHas_Materials, (short)5)
                .WhenAsync(TheItemIsProduced)
                .Then(TheProductionShouldBeRaisedWith_Items, (short)2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedProductionAnnouncesNothing()
        {
            await new Spec("A production missing materials raises nothing")
                .Given(AnNpcAt_CellsMakes_From_Materials, 0, (short)5)
                .And(TheCharacterHas_Materials, (short)4)
                .WhenAsync(TheItemIsProduced)
                .Then(NoProductionShouldBeRaised)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnItemAProductionQuestAsksForGoesToTheQuest()
        {
            await new Spec("An item a production quest asks for (quest 3317) is counted for the quest, "
                    + "the materials leave the bag after it, and neither the item nor pdti reaches the player")
                .Given(AnNpcAt_CellsMakes_From_Materials, 0, (short)5)
                .And(TheCharacterHas_Materials, (short)7)
                .And(AProductionQuestAsksForTheItem)
                .WhenAsync(TheItemIsProduced)
                .Then(TheQuestShouldCount_Items, (short)2)
                .And(TheCharacterShouldHave_Materials, 2)
                .And(TheCharacterShouldHave_Products, 0)
                .And(NoProductionShouldBeConfirmed)
                .And(NoProductionShouldBeRaised)
                .ExecuteAsync();
        }

        private void AProductionQuestAsksForTheItem() =>
            _quests.Setup(q => q.TakesQuestItem(It.IsAny<GameObject.Ecs.PlayerComponentBundle>(), Product, QuestItemSource.Production, null))
                .Returns(true);

        private void TheQuestShouldCount_Items(short amount) =>
            _quests.Verify(q => q.CountQuestItemAsync(It.IsAny<GameObject.Ecs.PlayerComponentBundle>(), Product, amount,
                QuestItemSource.Production, null), Times.Once);

        private void NoProductionShouldBeConfirmed() =>
            Assert.IsFalse(_session.LastPackets.OfType<PdtiPacket>().Any());

        private void TheProductionShouldBeRaisedWith_Items(short amount) =>
            _gameEvents.Verify(b => b.RaiseAsync(
                It.Is<GameObject.Messaging.Events.ItemProducedEvent>(e => e.VNum == Product && e.Amount == amount)), Times.Once);

        private void NoProductionShouldBeRaised() =>
            _gameEvents.Verify(b => b.RaiseAsync(
                It.IsAny<GameObject.Messaging.Events.ItemProducedEvent>()), Times.Never);

        [TestMethod]
        public async Task OpeningListsTheRecipesThenOpensTheWindow()
        {
            await new Spec("Opening production lists what the NPC makes, then opens the production window")
                .Given(AnNpcAt_CellsMakes_From_Materials, 0, (short)5)
                .WhenAsync(TheProductionWindowIsOpened)
                .Then(TheRecipeListShouldBeSentBeforeTheWindow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnNpcThatOnlyExchangesOpensTheExchangeWindow()
        {
            await new Spec("An NPC whose recipes are all exchanges lists them for the exchange window, then opens it")
                .Given(AnNpcAt_CellsMakes_From_Materials, 0, (short)5)
                .And(TheNpcsRecipesAreExchanges)
                .WhenAsync(TheProductionWindowIsOpened)
                .Then(TheExchangeListShouldBeSentBeforeTheExchangeWindow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ShowingAnExchangeSendsWhatItTakes()
        {
            await new Spec("Asking about an exchange is answered with the amount given and the items it takes")
                .Given(AnNpcAt_CellsMakes_From_Materials, 0, (short)5)
                .And(TheNpcsRecipesAreExchanges)
                .WhenAsync(TheExchangeIsShown)
                .Then(TheExchangeCostShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnExchangeIsNotShownAsARecipe()
        {
            await new Spec("An exchange is not answered as a production recipe")
                .Given(AnNpcAt_CellsMakes_From_Materials, 0, (short)5)
                .And(TheNpcsRecipesAreExchanges)
                .WhenAsync(TheRecipeIsShown)
                .Then(NothingShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ExchangingTakesTheItemsAndGivesTheProduct()
        {
            await new Spec("Confirming an exchange takes its items and gives what it trades for")
                .Given(AnNpcAt_CellsMakes_From_Materials, 0, (short)5)
                .And(TheNpcsRecipesAreExchanges)
                .And(TheCharacterHas_Materials, (short)7)
                .WhenAsync(TheItemIsProduced)
                .Then(TheCharacterShouldHave_Materials, 2)
                .And(TheCharacterShouldHave_Products, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ShowingARecipeSendsItsMaterials()
        {
            await new Spec("Asking about a recipe is answered with the amount made and the materials needed")
                .Given(AnNpcAt_CellsMakes_From_Materials, 0, (short)5)
                .WhenAsync(TheRecipeIsShown)
                .Then(TheMaterialsShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ProducingConsumesTheMaterialsAndGivesTheItem()
        {
            await new Spec("Starting with every material, then filling the bar, takes them and gives the product")
                .Given(AnNpcAt_CellsMakes_From_Materials, 0, (short)5)
                .And(TheCharacterHas_Materials, (short)7)
                .WhenAsync(TheItemIsProduced)
                .Then(TheCharacterShouldHave_Materials, 2)
                .And(TheCharacterShouldHave_Products, 2)
                .And(TheProductionShouldBeConfirmed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LimitedMaterialsMakeALimitedProductAndAreTakenFirst()
        {
            await new Spec("Choosing the limited materials takes them before the normal ones and gives a limited product")
                .Given(AnNpcAt_CellsMakes_From_Materials, 0, (short)5)
                .And(TheCharacterHas_Materials, (short)5)
                .And(TheCharacterHas_LimitedMaterials, (short)3)
                .WhenAsync(TheItemIsProducedWithLimitedMaterials_, (bool?)true)
                .Then(TheCharacterShouldHave_NormalAnd_LimitedMaterials, 3, 0)
                .And(TheProductShouldBeLimited_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NormalMaterialsMakeANormalProduct()
        {
            await new Spec("Choosing the normal materials leaves the limited ones alone")
                .Given(AnNpcAt_CellsMakes_From_Materials, 0, (short)5)
                .And(TheCharacterHas_LimitedMaterials, (short)5)
                .And(TheCharacterHas_Materials, (short)5)
                .WhenAsync(TheItemIsProducedWithLimitedMaterials_, (bool?)false)
                .Then(TheCharacterShouldHave_NormalAnd_LimitedMaterials, 0, 5)
                .And(TheProductShouldBeLimited_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LimitedMaterialsAreNotTakenForTheNormalOnesMissing()
        {
            await new Spec("Choosing the normal materials without enough of them is refused, whatever limited ones there are")
                .Given(AnNpcAt_CellsMakes_From_Materials, 0, (short)5)
                .And(TheCharacterHas_Materials, (short)4)
                .And(TheCharacterHas_LimitedMaterials, (short)5)
                .WhenAsync(TheItemIsProducedWithLimitedMaterials_, (bool?)false)
                .Then(TheCharacterShouldHave_NormalAnd_LimitedMaterials, 4, 5)
                .And(TheCharacterShouldHave_Products, 0)
                .And(TheProductionShouldBeRefused)
                .ExecuteAsync();
        }

        private void TheCharacterHas_LimitedMaterials(short amount)
        {
            var materials = _itemProvider.Create(Material, amount);
            materials.IsLimited = true;
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(materials, _session.Character.CharacterId));
        }

        private Task TheItemIsProducedWithLimitedMaterials_(bool? limited) =>
            _service.ProduceAsync(_session, Product, useLimitedMaterials: limited);

        private void TheCharacterShouldHave_NormalAnd_LimitedMaterials(int normal, int limited)
        {
            var materials = _session.Character.Inventory.Values.Where(s => s.ItemInstance.ItemVNum == Material).ToList();
            Assert.AreEqual(normal, materials.Where(s => !s.ItemInstance.IsLimited).Sum(s => s.ItemInstance.Amount));
            Assert.AreEqual(limited, materials.Where(s => s.ItemInstance.IsLimited).Sum(s => s.ItemInstance.Amount));
        }

        private void TheProductShouldBeLimited_(bool limited) =>
            Assert.AreEqual(limited, _session.Character.Inventory.Values.Single(s => s.ItemInstance.ItemVNum == Product).ItemInstance.IsLimited);

        [TestMethod]
        public async Task UsingUpAStackEmptiesItsSlot()
        {
            await new Spec("A material stack used up entirely shows as an empty slot")
                .Given(AnNpcAt_CellsMakes_From_Materials, 0, (short)5)
                .And(TheCharacterHas_Materials, (short)5)
                .WhenAsync(TheItemIsProduced)
                .Then(TheCharacterShouldHave_Materials, 0)
                .And(TheMaterialSlotShouldBeSentEmpty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheProductTakesTheSlotItsMaterialsFreed()
        {
            await new Spec("With a full pocket, the product goes into the slot its used-up materials leave")
                .Given(AnNpcAt_CellsMakes_From_Materials, 0, (short)5)
                .And(TheCharacterHas_Materials, (short)5)
                .And(EveryOtherSlotOfThePocketIsTaken)
                .WhenAsync(TheItemIsProduced)
                .Then(TheCharacterShouldHave_Materials, 0)
                .And(TheProductShouldBeInTheMaterialsSlot)
                .And(TheProductionShouldBeConfirmed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AProductWithNoRoomKeepsTheMaterials()
        {
            await new Spec("With a full pocket and materials left over, nothing is made and nothing is taken")
                .Given(AnNpcAt_CellsMakes_From_Materials, 0, (short)5)
                .And(TheCharacterHas_Materials, (short)7)
                .And(EveryOtherSlotOfThePocketIsTaken)
                .WhenAsync(TheItemIsProduced)
                .Then(TheCharacterShouldHave_Materials, 7)
                .And(TheCharacterShouldHave_Products, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WhatAPartnerWearsIsNoMaterial()
        {
            await new Spec("Gear a partner wears does not count towards a recipe and is not taken")
                .Given(AnNpcAt_CellsMakes_From_Materials, 0, (short)5)
                .And(TheCharacterHas_Materials, (short)3)
                .And(APartnerWears_Materials, (short)5)
                .WhenAsync(TheItemIsProduced)
                .Then(TheCharacterShouldHave_Products, 0)
                .And(ThePartnerShouldStillWear_Materials, 5)
                .And(TheProductionShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ProducingTakesTheMaterialsFromTheBagNotFromAPartner()
        {
            await new Spec("With enough in the bag, producing leaves what a partner wears alone")
                .Given(AnNpcAt_CellsMakes_From_Materials, 0, (short)5)
                .And(APartnerWears_Materials, (short)5)
                .And(TheCharacterHas_Materials, (short)5)
                .WhenAsync(TheItemIsProduced)
                .Then(TheCharacterShouldHave_Products, 2)
                .And(ThePartnerShouldStillWear_Materials, 5)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePieceOfEquipmentPutInTheWindowIsTheOneUsedUp()
        {
            await new Spec("With two copies of a piece of equipment, the one the player put in the window is taken")
                .Given(ARecipeTakesOne_, Sword)
                .And(TheCharacterHas_InSlot_OfRarity_, Sword, (short)0, (sbyte)7)
                .And(TheCharacterHas_InSlot_OfRarity_, Sword, (short)1, (sbyte)0)
                .WhenAsync(TheItemIsProducedWithSlot_, (short)1)
                .Then(TheCharacterShouldHave_Products, 2)
                .And(TheEquipmentLeftShouldBeInSlots_, new short[] { 0 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ProducingWithAPieceOfEquipmentThatIsNoMaterialIsRefused()
        {
            await new Spec("When the slot put in the window no longer holds a material, no other copy is taken for it")
                .Given(ARecipeTakesOne_, Sword)
                .And(TheCharacterHas_InSlot_OfRarity_, Sword, (short)0, (sbyte)7)
                .WhenAsync(TheItemIsProducedWithSlot_, (short)1)
                .Then(TheCharacterShouldHave_Products, 0)
                .And(TheEquipmentLeftShouldBeInSlots_, new short[] { 0 })
                .And(TheProductionShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMaterialThatStandsForAnyShellTakesAShellOfItsRarities()
        {
            await new Spec("A recipe for any shell of rarity 4 to 5 takes the shell the player put in the window")
                .Given(ARecipeTakesOne_, AnyShell)
                .And(TheCharacterHas_InSlot_OfRarity_, Shell, (short)0, (sbyte)4)
                .And(TheCharacterHas_InSlot_OfRarity_, Shell, (short)1, (sbyte)5)
                .WhenAsync(TheItemIsProducedWithSlot_, (short)1)
                .Then(TheCharacterShouldHave_Products, 2)
                .And(TheEquipmentLeftShouldBeInSlots_, new short[] { 0 })
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(Shell, (sbyte)3)]
        [DataRow(Shell, (sbyte)6)]
        [DataRow(Sword, (sbyte)4)]
        public async Task AMaterialThatStandsForAnyShellRefusesTheRest(short vNum, sbyte rarity)
        {
            await new Spec("A recipe for any shell of rarity 4 to 5 refuses shells of other rarities and other equipment")
                .Given(ARecipeTakesOne_, AnyShell)
                .And(TheCharacterHas_InSlot_OfRarity_, vNum, (short)0, rarity)
                .WhenAsync(TheItemIsProducedWithSlot_, (short)0)
                .Then(TheCharacterShouldHave_Products, 0)
                .And(TheEquipmentLeftShouldBeInSlots_, new short[] { 0 })
                .And(TheProductionShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RecipesThatTakeAnyShellOpenTheShellPowderWindow()
        {
            await new Spec("The client only takes a shell in the window made for shell powder")
                .Given(ARecipeTakesOne_, AnyShell)
                .WhenAsync(TheProductionWindowIsOpened)
                .Then(TheShellPowderWindowShouldBeOpened)
                .ExecuteAsync();
        }

        private void TheShellPowderWindowShouldBeOpened() =>
            Assert.AreEqual(WindowType.ProduceShellPowder, _session.LastPackets.OfType<WopenPacket>().Single().Type);

        private void ARecipeTakesOne_(short material)
        {
            AnNpcAt_CellsMakes_From_Materials(0, 1);
            _session.Character.MapInstance.GetNpcById(NpcId).NotNull().Recipes.NotNull()
                .Single(s => s.ItemVNum == Product).Items.Single().ItemVNum = material;
        }

        private void TheCharacterHas_InSlot_OfRarity_(short vNum, short slot, sbyte rarity) =>
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_itemProvider.Create(vNum, 1, rarity), _session.Character.CharacterId),
                NoscorePocketType.Equipment, slot);

        private Task TheItemIsProducedWithSlot_(short slot) => _service.ProduceAsync(_session, Product, slot);

        private void TheEquipmentLeftShouldBeInSlots_(short[] slots) =>
            CollectionAssert.AreEquivalent(slots, _session.Character.Inventory.Values
                .Where(s => s.Type == NoscorePocketType.Equipment).Select(s => s.Slot).ToArray());

        private void APartnerWears_Materials(short amount) =>
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_itemProvider.Create(Material, amount), _session.Character.CharacterId),
                NoscorePocketType.FirstPartnerInventory, 0);

        private void ThePartnerShouldStillWear_Materials(int amount) =>
            Assert.AreEqual(amount, _session.Character.Inventory.Values
                .Where(s => s.Type == NoscorePocketType.FirstPartnerInventory).Sum(s => s.ItemInstance.Amount));

        private void EveryOtherSlotOfThePocketIsTaken()
        {
            while (World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(
                       _itemProvider.Create(Filler, World.WorldConfiguration.Value.MaxItemAmount), _session.Character.CharacterId)) is { Count: > 0 })
            {
            }
        }

        private void TheProductShouldBeInTheMaterialsSlot()
        {
            var produced = _session.Character.Inventory.Values.Single(s => s.ItemInstance.ItemVNum == Product);
            Assert.AreEqual(_materialStack.Slot, produced.Slot);
        }

        [TestMethod]
        public async Task ProducingWithoutTheMaterialsIsRefused()
        {
            await new Spec("Starting without enough materials gives nothing and says why")
                .Given(AnNpcAt_CellsMakes_From_Materials, 0, (short)5)
                .And(TheCharacterHas_Materials, (short)4)
                .WhenAsync(TheItemIsProduced)
                .Then(TheCharacterShouldHave_Materials, 4)
                .And(TheCharacterShouldHave_Products, 0)
                .And(TheProductionShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ProducingAwayFromTheNpcDoesNothing()
        {
            await new Spec("Producing out of the NPC's reach is ignored")
                .Given(AnNpcAt_CellsMakes_From_Materials, 10, (short)5)
                .And(TheCharacterHas_Materials, (short)7)
                .WhenAsync(TheItemIsProduced)
                .Then(TheCharacterShouldHave_Materials, 7)
                .And(TheCharacterShouldHave_Products, 0)
                .ExecuteAsync();
        }

        private void AnNpcAt_CellsMakes_From_Materials(int distance, short materials)
        {
            var mapInstance = _session.Character.MapInstance;
            mapInstance.LoadNpcs(
                new List<MapNpcDto>
                {
                    new()
                    {
                        MapNpcId = NpcId,
                        MapId = mapInstance.Map.MapId,
                        MapX = (short)(_session.Character.PositionX + distance),
                        MapY = _session.Character.PositionY,
                        VNum = 1
                    }
                },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 1 } }));
            var npc = mapInstance.GetNpcById(NpcId).NotNull();
            npc.Recipes = new List<Recipe>
            {
                new()
                {
                    MapNpcId = NpcId,
                    ItemVNum = Product,
                    Amount = 2,
                    Items = new List<RecipeItemDto> { new() { ItemVNum = Material, Amount = materials } }
                },
                new() { MapNpcId = NpcId, ItemVNum = 1, Amount = 0 }
            };
        }

        private void TheCharacterHas_Materials(short amount) =>
            _materialStack = World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_itemProvider.Create(Material, amount), _session.Character.CharacterId)).NotNull()[0];

        private void TheCharacterHoldsTheScroll() =>
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_itemProvider.Create(Scroll, 1), _session.Character.CharacterId));

        private Task TheScrollIsUsed() => _service.OpenScrollAsync(_session, ScrollSlot, Scroll);

        private Task TheScrollRecipeIsShown() => _service.ShowRecipeAsync(_session, ScrollProduct);

        private Task TheScrollItemIsProduced() => _service.ProduceAsync(_session, ScrollProduct);

        private void TheScrollRecipeListShouldBeSentBeforeTheWindow()
        {
            var list = _session.LastPackets.OfType<MlistPacket>().Single();
            CollectionAssert.AreEqual(new List<short> { ScrollProduct }, list.ItemVNums);
            var wopen = _session.LastPackets.OfType<WopenPacket>().Single();
            PacketAssert.AreEqual(new WopenPacket { Type = WindowType.Production2, Argument = ScrollSlot, Argument2 = Scroll }, wopen);
            var packets = _session.LastPackets.ToList();
            Assert.IsTrue(packets.IndexOf(list) < packets.IndexOf(wopen));
        }

        private void TheScrollMaterialsShouldBeSent()
        {
            var materials = _session.LastPackets.OfType<MlistMaterialsPacket>().Single();
            Assert.AreEqual(1, materials.Amount);
            Assert.AreEqual(Material, materials.Materials.Single().VNum);
            Assert.AreEqual(3, materials.Materials.Single().Amount);
        }

        private void TheCharacterShouldHave_ScrollProducts(int amount) =>
            Assert.AreEqual(amount, _session.Character.Inventory.CountItem(ScrollProduct));

        private void TheCharacterShouldStillHoldTheScroll() =>
            Assert.AreEqual(1, _session.Character.Inventory.CountItem(Scroll));

        private void TheNpcsRecipesAreExchanges() =>
            _session.Character.MapInstance.GetNpcById(NpcId).NotNull().Recipes.NotNull().ToList().ForEach(s => s.IsExchange = true);

        private Task TheExchangeIsShown() => _service.ShowExchangeAsync(_session, Product);

        private void TheExchangeListShouldBeSentBeforeTheExchangeWindow()
        {
            var list = _session.LastPackets.OfType<MlistExchangePacket>().Single();
            CollectionAssert.AreEqual(new List<short> { Product }, list.ItemVNums);
            var wopen = _session.LastPackets.OfType<WopenPacket>().Single();
            Assert.AreEqual(WindowType.Exchange, wopen.Type);
            var packets = _session.LastPackets.ToList();
            Assert.IsTrue(packets.IndexOf(list) < packets.IndexOf(wopen));
        }

        private void TheExchangeCostShouldBeSent()
        {
            var cost = _session.LastPackets.OfType<MlistExchangeCostPacket>().Single();
            Assert.AreEqual(2, cost.Amount);
            Assert.AreEqual(Material, cost.Materials.Single().VNum);
            Assert.AreEqual(5, cost.Materials.Single().Amount);
        }

        private void NothingShouldBeSent() => Assert.AreEqual(0, _session.LastPackets.Count);

        private Task TheProductionWindowIsOpened() =>
            _service.OpenAsync(_session, _session.Character.MapInstance.GetNpcById(NpcId).NotNull());

        private Task TheRecipeIsShown() => _service.ShowRecipeAsync(_session, Product);

        private Task TheItemIsProduced() => _service.ProduceAsync(_session, Product);

        private void TheRecipeListShouldBeSentBeforeTheWindow()
        {
            var list = _session.LastPackets.OfType<MlistPacket>().Single();
            CollectionAssert.AreEqual(new List<short> { Product }, list.ItemVNums);
            var wopen = _session.LastPackets.OfType<WopenPacket>().Single();
            Assert.AreEqual(WindowType.Production, wopen.Type);
            var packets = _session.LastPackets.ToList();
            Assert.IsTrue(packets.IndexOf(list) < packets.IndexOf(wopen));
        }

        private void TheMaterialsShouldBeSent()
        {
            var materials = _session.LastPackets.OfType<MlistMaterialsPacket>().Single();
            Assert.AreEqual(2, materials.Amount);
            Assert.AreEqual(Material, materials.Materials.Single().VNum);
            Assert.AreEqual(5, materials.Materials.Single().Amount);
        }

        private void TheCharacterShouldHave_Materials(int amount) =>
            Assert.AreEqual(amount, _session.Character.Inventory.CountItem(Material));

        private void TheCharacterShouldHave_Products(int amount) =>
            Assert.AreEqual(amount, _session.Character.Inventory.CountItem(Product));

        private void TheProductionShouldBeConfirmed()
        {
            var produced = _session.Character.Inventory.Values.Single(s => s.ItemInstance.ItemVNum == Product);
            PacketAssert.AreEqual(new PdtiPacket
            {
                Type = PdtiPacketType.Produced,
                Vnum = Product,
                RecipeAmount = 2,
                Slot = produced.Slot,
                ItemUpgrade = 0,
                Rare = 0
            }, _session.LastPackets.OfType<PdtiPacket>().Single());
            var guri = _session.LastPackets.OfType<GuriPacket>().Single();
            PacketAssert.AreEqual(new GuriPacket
            {
                Type = GuriPacketType.AfterSumming, Argument = 1, EntityId = _session.Character.CharacterId, Value = 1324, SecondValue = 0
            }, guri);
            var line = _session.LastPackets.OfType<MsgiPacket>().Single();
            PacketAssert.AreEqual(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = Game18NConstString.ItemProduced,
                ArgumentType = 1,
                Game18NArguments = { (int)Product }
            }, line);
            var sent = _session.LastPackets.ToList();
            Assert.IsTrue(sent.IndexOf(guri) < sent.IndexOf(line));
        }

        private void TheMaterialSlotShouldBeSentEmpty()
        {
            var update = _session.LastPackets.OfType<IvnPacket>()
                .Where(s => s.Type == _materialStack.Type.ToPocketType())
                .SelectMany(s => s.IvnSubPackets ?? []).OfType<IvnSubPacket>()
                .First(s => s.Slot == _materialStack.Slot);
            Assert.AreNotEqual(Material, update.VNum);
        }

        private void TheProductionShouldBeRefused()
        {
            PacketAssert.AreEqual(_session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotEnoughIngredients),
                _session.LastPackets.OfType<SayiPacket>().Single());
            Assert.AreEqual(ShopEndPacketType.PersonalShop, _session.LastPackets.OfType<ShopEndPacket>().Single().Type);
        }
    }
}
