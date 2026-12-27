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
using NosCore.Algorithm.DropRarityService;
using NosCore.Algorithm.GambleService;
using NosCore.Algorithm.RuneCarvingService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.HiddenTimeSpaceService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.ProductionService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Production;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.ProductionService
{
    [TestClass]
    public class ChampionProductionTests
    {
        private const short Scroll = 1014;
        private const short OldBow = 7001;
        private const short NewBow = 7002;
        private const short OrdinaryBow = 7003;
        private const long ShellOwner = 4242;

        private TestWorld World;
        private ClientSession _session;
        private IItemGenerationService _itemProvider;
        private readonly Mock<IRandomProvider> _random = new();
        private GameObject.Services.ProductionService.ProductionService _service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            World.ItemList.Add(Bow(OldBow, true));
            World.ItemList.Add(Bow(NewBow, true));
            World.ItemList.Add(Bow(OrdinaryBow, false));
            _itemProvider = World.GenerateItemProvider();
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_itemProvider.Create(Scroll, 1), _session.Character.CharacterId));
        }

        private static Item Bow(short vNum, bool champion) => new()
        {
            VNum = vNum, Type = NoscorePocketType.Equipment, ItemType = ItemType.Weapon, EquipmentSlot = EquipmentType.MainWeapon, IsHeroic = champion
        };

        private void TheScrollMakesTheNewBowFrom_(short material) =>
            _service = new GameObject.Services.ProductionService.ProductionService(World.InventoryService, _itemProvider, World.DistanceCalculator,
                [new RecipeDto { RecipeId = 1, ScrollVNum = Scroll, ItemVNum = NewBow, Amount = 1 }],
                [new RecipeItemDto { RecipeId = 1, ItemVNum = material, Amount = 1 }],
                new Mock<IGameEventDispatcher>().Object, new Mock<IQuestService>().Object, new ItemCatalog(World.ItemList),
                new Mock<IHiddenTimeSpaceService>().Object,
                new ChampionProductionService(_itemProvider, new GambleService(), _random.Object),
                _random.Object, new DropRarityService(), new Mock<INpcDialogService>().Object);

        [TestMethod]
        public async Task KeepingTheOptionsCarriesTheShellAndTheRunesOver()
        {
            await new Spec("The new piece takes the shell, its upgrades and the runes; the upgrade level is lost")
                .Given(TheScrollMakesTheNewBowFrom_, OldBow)
                .And(TheCharacterHolds_WithOptions, OldBow)
                .And(TheRarityRollIs_, 0.0)
                .WhenAsync(TheNewBowIsMadeWith_, PdtseOption.KeepOptions)
                .Then(TheOldBowIsGone)
                .And(TheNewBowHasTheShellAndRunes)
                .And(TheNewBowIsBoundTo_, (long?)ShellOwner)
                .And(TheNewBowIsNotUpgraded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RandomOptionsLeaveTheRunesAndTheShellUpgradesBehind()
        {
            await new Spec("With random options nothing of the sacrificed piece is carried over")
                .Given(TheScrollMakesTheNewBowFrom_, OldBow)
                .And(TheCharacterHolds_WithOptions, OldBow)
                .And(TheRarityRollIs_, 0.0)
                .WhenAsync(TheNewBowIsMadeWith_, PdtseOption.RandomOptions)
                .Then(TheOldBowIsGone)
                .And(TheNewBowHasNoRunesNorShellUpgrades)
                .And(TheNewBowIsBoundTo_, (long?)null)
                .And(TheNewBowIsNotUpgraded)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(0.0, 8)]
        [DataRow(0.999, 1)]
        public async Task TheRarityOfTheNewPieceIsRolled(double roll, int rarity)
        {
            await new Spec("The new piece gets a rarity of its own from 1 to 8, and the result window shows it")
                .Given(TheScrollMakesTheNewBowFrom_, OldBow)
                .And(TheCharacterHolds_WithOptions, OldBow)
                .And(TheRarityRollIs_, roll)
                .WhenAsync(TheNewBowIsMadeWith_, PdtseOption.KeepOptions)
                .Then(TheNewBowIsOfRarity_, rarity)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(PdtseOption.KeepOptions)]
        [DataRow(PdtseOption.RandomOptions)]
        public async Task APieceWithoutOptionsIsRefused(PdtseOption option)
        {
            await new Spec("Only a piece that has options can be made into another one")
                .Given(TheScrollMakesTheNewBowFrom_, OldBow)
                .And(TheCharacterHoldsAPlain_, OldBow)
                .WhenAsync(TheNewBowIsMadeWith_, option)
                .Then(TheCharacterStillHolds_, OldBow)
                .And(TheMissingOptionsAreReported)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ChampionGearMadeFromOrdinaryGearNeedsNoOptions()
        {
            await new Spec("Ordinary gear is only a material, so it needs no options")
                .Given(TheScrollMakesTheNewBowFrom_, OrdinaryBow)
                .And(TheCharacterHoldsAPlain_, OrdinaryBow)
                .WhenAsync(TheNewBowIsMadeWith_, PdtseOption.None)
                .Then(TheNewBowIsOfRarity_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(OldBow, MlistButtons.KeepOrRandomOptions)]
        [DataRow(OrdinaryBow, null)]
        public async Task TheWindowOffersTheOptionsOnlyForChampionGearMadeFromChampionGear(short material, MlistButtons? buttons)
        {
            await new Spec("The two buttons replace Produce when the material is champion gear")
                .Given(TheScrollMakesTheNewBowFrom_, material)
                .WhenAsync(TheScrollIsUsed)
                .Then(TheWindowHasTheButtons_, buttons)
                .ExecuteAsync();
        }

        private void TheRarityRollIs_(double roll) => _random.Setup(s => s.NextDouble()).Returns(roll);

        private void TheCharacterHoldsAPlain_(short vNum) => Hold(vNum);

        private WearableInstance Hold(short vNum)
        {
            var piece = (WearableInstance)_itemProvider.Create(vNum, 1);
            World.InventoryService.AddItemToPocket(_session.Character, InventoryItemInstance.Create(piece, _session.Character.CharacterId));
            return piece;
        }

        private void TheCharacterHolds_WithOptions(short vNum)
        {
            var piece = Hold(vNum);
            piece.ChangeOptions([new EquipmentOptionDto { Type = 16, Level = 1, Value = 56 }]);
            piece.Upgrade = 9;
            piece.ShellRarity = 7;
            piece.BoundCharacterId = ShellOwner;
            piece.ShellUpgrades = [2];
            piece.Runes = [new CarvedRune((RuneType)1, 3, true)];
        }

        private Task TheNewBowIsMadeWith_(PdtseOption option) => _service.ProduceAsync(_session, NewBow, option: option);

        private Task TheScrollIsUsed() => _service.OpenScrollAsync(_session, 0, Scroll);

        private WearableInstance NewPiece() =>
            (WearableInstance)_session.Character.Inventory.Values.Single(s => s.ItemInstance.ItemVNum == NewBow).ItemInstance;

        private void TheOldBowIsGone() => Assert.AreEqual(0, _session.Character.Inventory.CountItem(OldBow));

        private void TheCharacterStillHolds_(short vNum) => Assert.AreEqual(1, _session.Character.Inventory.CountItem(vNum));

        private void TheNewBowHasTheShellAndRunes()
        {
            var piece = NewPiece();
            var option = piece.EquipmentOptions.NotNull().Single();
            Assert.AreEqual(56, option.Value);
            Assert.AreEqual(piece.Id, option.WearableInstanceId);
            Assert.AreEqual(7, (int?)piece.ShellRarity);
            Assert.AreEqual(1, piece.ShellUpgrades?.Count);
            Assert.AreEqual(3, piece.Runes.NotNull().Single().Level);
        }

        private void TheNewBowIsBoundTo_(long? owner) => Assert.AreEqual(owner, NewPiece().BoundCharacterId);

        private void TheNewBowHasNoRunesNorShellUpgrades()
        {
            Assert.IsFalse(NewPiece().EquipmentOptions?.Any(o => o.Value == 56) ?? false);
            Assert.IsFalse(NewPiece().Runes is { Count: > 0 });
            Assert.IsFalse(NewPiece().ShellUpgrades is { Count: > 0 });
        }

        private void TheNewBowIsNotUpgraded() => Assert.AreEqual(0, NewPiece().Upgrade);

        private void TheNewBowIsOfRarity_(int rarity)
        {
            Assert.AreEqual(rarity, NewPiece().Rare);
            Assert.AreEqual(rarity, _session.LastPackets.OfType<PdtiPacket>().Single().Rare);
        }

        private void TheMissingOptionsAreReported() =>
            Assert.AreEqual(Game18NConstString.EquipmentMustHaveOptionsForProduction, _session.LastPackets.OfType<SayiPacket>().Single().Message);

        private void TheWindowHasTheButtons_(MlistButtons? buttons) =>
            Assert.AreEqual(buttons, _session.LastPackets.OfType<MlistPacket>().Single().Buttons);
    }
}
