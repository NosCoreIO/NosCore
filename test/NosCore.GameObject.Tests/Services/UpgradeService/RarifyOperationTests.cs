//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NosCore.Algorithm.ShellService;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Shared.Enumerations;
using NosCore.Data.Dto;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.UpgradeService;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Shop;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using NosCore.GameObject.Services.BattleService;

using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.Tests.Services.UpgradeService
{
    [TestClass]
    public class RarifyOperationTests
    {
        private TestWorld World;
        private const short ArmorVNum = 1;
        private const short CellonVNum = 1014;
        private const short ScrollVNum = 1218;
        private const short EventScrollVNum = 9458;
        private const short RarityAmuletVNum = 259;

        private ClientSession _session;
        private Mock<IRandomProvider> _random;
        private RarifyOperation _unprotected;
        private RarifyProtectedOperation _protected;
        private InventoryItemInstance _wearable;
        private IReadOnlyList<IPacket> _result;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _random = World.Freeze<Mock<IRandomProvider>>();
            World.Inject(UpgradeMaterials.Catalog());
            World.Inject(new List<UpgradeCostDto>
            {
                new() { UpgradeCostId = 1, Kind = UpgradePacketType.RarifyItem, Gold = 500 },
                new() { UpgradeCostId = 2, Kind = UpgradePacketType.RarifyItemProtected, Gold = 500 },
            });
            World.Inject(new List<UpgradeCostMaterialDto>
            {
                new() { UpgradeCostMaterialId = 1, UpgradeCostId = 1, ItemVNum = CellonVNum, Amount = 5 },
                new() { UpgradeCostMaterialId = 2, UpgradeCostId = 2, ItemVNum = CellonVNum, Amount = 5 },
                new() { UpgradeCostMaterialId = 3, UpgradeCostId = 2, ItemVNum = ScrollVNum, Amount = 1 },
            });
            World.Inject<IChampionOptionService>(new ChampionOptionService(new ChampionShellService(), new RandomProvider()));
            _unprotected = World.Create<RarifyOperation>();
            _protected = World.Create<RarifyProtectedOperation>();
        }

        [TestMethod]
        public async Task LowRollLandsOnHighestRareAndIsCountedAsSuccess()
        {
            await new Spec("Roll inside the rare7 band rarifies up to 7")
                .Given(WearableAtRarity_, (sbyte)0)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.02)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)7)
                .And(CellonRemainingShouldBe_, (short)95)
                .And(GoldShouldBe_, 99_500L)
                .And(TheChatLineShouldCarryTheRarity_, 7L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RollOutsideAllBandsDestroysTheItem()
        {
            await new Spec("Roll that matches no rare band destroys the wearable (unprotected)")
                .Given(WearableAtRarity_, (sbyte)5)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.50)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(SourceSlotShouldBeEmpty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ProtectedScrollAbsorbsNoBandMatchAndKeepsOriginalRare()
        {
            await new Spec("Protected scroll absorbs a no-band-match roll; item kept at original rare")
                .Given(WearableAtRarity_, (sbyte)5)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.50)
                .WhenAsync(ProtectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)5)
                .And(WearableShouldNotBeFixed)
                .And(ScrollShouldHaveBeenConsumed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ProtectedScrollSkipsBandsThatWouldDowngrade()
        {
            await new Spec("Protected scroll allows improvement bands (rare7 with originalRare=5)")
                .Given(WearableAtRarity_, (sbyte)5)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.02)
                .WhenAsync(ProtectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)7)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SuccessRerollsTheRarityBonusOfTheArmour()
        {
            await new Spec("Successful rarify re-rolls the rarity bonus of the armour")
                .Given(WearableAtRarity_, (sbyte)0)
                .And(SourceWearableHasPreExistingDefenseStats)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.02)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)7)
                .And(TheArmourShouldSpend_RarityPointsOnDefenceAndDodge, 10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RarityAtMaxIsRefused()
        {
            await new Spec("Rarify at +8 cap is rejected with no charges")
                .Given(WearableAtRarity_, (sbyte)8)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(TheRefusalPacketsShouldBe_, Game18NConstString.CanNotGambleThat)
                .And(GoldShouldBe_, 100_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABetShowsTheOptionsAndLeavesTheWindowOpen()
        {
            await new Spec("A successful bet fills the window's After list")
                .Given(WearableAtRarity_, (sbyte)0)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.02)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(TheWindowShouldEndWith_, OptionWindowState.Result)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADestroyedItemEmptiesTheWindow()
        {
            await new Spec("A lost bet empties the window")
                .Given(WearableAtRarity_, (sbyte)5)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.50)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(TheWindowShouldEndWith_, OptionWindowState.Reset)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow((sbyte)0, 0.99, (byte)7, 5, OptionWindowState.Unchanged)]
        [DataRow((sbyte)0, 0.30, (byte)7, 5, OptionWindowState.Result)]
        [DataRow((sbyte)0, 0.02, (byte)7, 5, OptionWindowState.FinalResult)]
        [DataRow((sbyte)0, 0.99, (byte)7, 1, OptionWindowState.FinalResult)]
        [DataRow((sbyte)0, 0.99, (byte)0, 1, OptionWindowState.Unchanged)]
        public async Task AutomaticBetsGoOnUntilTheirRarityOrTheLastScroll(sbyte rare, double roll, byte target, int scrolls, OptionWindowState expected)
        {
            await new Spec("Automatic bets stop at the rarity asked for, or once they cannot be paid")
                .Given(WearableAtRarity_, rare)
                .And(CellonAnd_ScrollsInInventory, (short)scrolls)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, roll)
                .WhenAsync(ProtectedBetsUntilRarity_AreExecuted, target)
                .Then(TheWindowShouldEndWith_, expected)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASavedItemIsAnnouncedAsUnchanged()
        {
            await new Spec("The banner of a protected miss says the rarity stays")
                .Given(WearableAtRarity_, (sbyte)5)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.50)
                .WhenAsync(ProtectedRarifyIsExecuted)
                .Then(TheResultShouldSay_, Game18NConstString.RarityUnchangedProtectionScroll)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANegativeRarityItemRollsTheSameBands()
        {
            await new Spec("A rarity -1 item is gambled like a rarity 0 one")
                .Given(WearableAtRarity_, (sbyte)-1)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.02)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)7)
                .And(GoldShouldBe_, 99_500L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AProtectedMissKeepsANegativeRarity()
        {
            await new Spec("A protection scroll keeps a rarity -2 item at -2 when no band is hit")
                .Given(WearableAtRarity_, (sbyte)-2)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.99)
                .WhenAsync(ProtectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)-2)
                .And(WearableShouldNotBeFixed)
                .And(ScrollShouldHaveBeenConsumed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ProtectedWithoutScrollIsRejected()
        {
            await new Spec("Protected rarify with no scroll in inventory rejects with InfoiPacket")
                .Given(WearableAtRarity_, (sbyte)0)
                .And(CellonInInventoryNoScroll)
                .And(CharacterHasGold_, 100_000L)
                .WhenAsync(ProtectedRarifyIsExecuted)
                .Then(TheMissingScrollShouldBeReported)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheEventCopyOfTheScrollProtectsTheGamble()
        {
            await new Spec("A protected gamble is paid with the event copy of the scroll")
                .Given(WearableAtRarity_, (sbyte)5)
                .And(CellonAndEventScrollInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.50)
                .WhenAsync(ProtectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)5)
                .And(EventScrollShouldHaveBeenConsumed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARingCannotBeRarified()
        {
            await new Spec("A ring sent to the rarity window is left alone and nothing is charged")
                .Given(RingAtRarity_, (sbyte)0)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.02)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(NoPacketsShouldHaveBeenReturned)
                .And(WearableRarityShouldBe_, (sbyte)0)
                .And(CellonRemainingShouldBe_, (short)100)
                .And(GoldShouldBe_, 100_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABlessingAmuletWidensEveryBandAndSpendsAUse()
        {
            await new Spec("A roll just past the rare 1 band still lands on rare 1 with a Blessing Amulet worn")
                .Given(WearableAtRarity_, (sbyte)0)
                .And(AmuletWith_UsesIsWorn_, ItemEffectType.RedAmulet, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.52)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)1)
                .And(TheAmuletShouldHave_UsesLeft, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AProtectionAmuletKeepsTheItemOnAFailedGamble()
        {
            await new Spec("A failed gamble with a Protection Amulet worn keeps the item at its rarity")
                .Given(WearableAtRarity_, (sbyte)5)
                .And(AmuletWith_UsesIsWorn_, ItemEffectType.BlueAmulet, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.90)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)5)
                .And(TheAmuletShouldHave_UsesLeft, 2)
                .And(TheResultShouldSay_, Game18NConstString.ItemSurvivedWithProtection)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AProtectionAmuletDoesNotWidenTheBands()
        {
            await new Spec("A roll just past the rare 1 band fails with a Protection Amulet worn")
                .Given(WearableAtRarity_, (sbyte)3)
                .And(AmuletWith_UsesIsWorn_, ItemEffectType.BlueAmulet, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.52)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAmuletDisappearsWithItsLastUse()
        {
            _session.Character.HatInvisible = true;
            _session.Character.Hold(new ItemInstance(new Item { VNum = 339, EquipmentSlot = EquipmentType.Hat }),
                NoscorePocketType.Wear, (short)EquipmentType.Hat);

            await new Spec("The amulet is taken off and gone after its last gamble")
                .Given(WearableAtRarity_, (sbyte)0)
                .And(AmuletWith_UsesIsWorn_, ItemEffectType.RedAmulet, 1)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.02)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)7)
                .And(NoAmuletShouldBeWorn)
                .ExecuteAsync();

            var sent = _session.LastPackets.Concat(_result).Where(p => p is EquipPacket or EqPacket).ToList();
            Assert.IsTrue(sent is [EquipPacket { Hat.VNum: 339, Amulet: null }, EqPacket { EqSubPacket.Hat: 0 }]);
        }

        [TestMethod]
        public async Task AScrollGambleIsRefusedWhileAnAmuletIsWorn()
        {
            await new Spec("Gambling with a scroll while wearing a betting amulet is refused and charges nothing")
                .Given(WearableAtRarity_, (sbyte)0)
                .And(AmuletWith_UsesIsWorn_, ItemEffectType.RedAmulet, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.02)
                .WhenAsync(ProtectedRarifyIsExecuted)
                .Then(TheRefusalShouldBe_, Game18NConstString.UnequipTheAmuletFirstThenYou)
                .And(WearableRarityShouldBe_, (sbyte)0)
                .And(GoldShouldBe_, 100_000L)
                .And(TheAmuletShouldHave_UsesLeft, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABettingAmuletRefusesChampionGear()
        {
            await new Spec("A champion item cannot be gambled while wearing a normal betting amulet")
                .Given(ChampionWearableAtRarity_, (sbyte)0)
                .And(AmuletWith_UsesIsWorn_, ItemEffectType.BlueAmulet, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.02)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(TheRefusalShouldBe_, Game18NConstString.YouAreWearingAnIncorrectAmulet)
                .And(WearableRarityShouldBe_, (sbyte)0)
                .And(GoldShouldBe_, 100_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACarriedBettingProtectionAmuletTakesTheLossOfAFailedGamble()
        {
            await new Spec("A failed gamble with an Amulet of Betting Protection (Equipment) in the bag keeps the armour and spends a use")
                .Given(WearableAtRarity_, (sbyte)5)
                .And(BettingGuardWith_UsesIsCarried_, ItemEffectType.ArmorBettingProtectionAmulet, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.90)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)5)
                .And(TheBettingGuardShouldHave_UsesLeft, 2)
                .And(TheResultShouldSay_, Game18NConstString.ItemSurvivedWithProtection)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABettingProtectionAmuletIsGoneAfterItsLastUse()
        {
            await new Spec("The last use of an Amulet of Betting Protection takes it out of the bag")
                .Given(WearableAtRarity_, (sbyte)5)
                .And(BettingGuardWith_UsesIsCarried_, ItemEffectType.ArmorBettingProtectionAmulet, 1)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.90)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)5)
                .And(NoBettingGuardShouldBeCarried)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABettingProtectionAmuletIsNotSpentOnASuccessfulGamble()
        {
            await new Spec("A successful gamble leaves the Amulet of Betting Protection's uses alone")
                .Given(WearableAtRarity_, (sbyte)0)
                .And(BettingGuardWith_UsesIsCarried_, ItemEffectType.ArmorBettingProtectionAmulet, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.01)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(TheBettingGuardShouldHave_UsesLeft, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheWeaponBettingProtectionAmuletDoesNotGuardArmour()
        {
            await new Spec("An Amulet of Betting Protection (Weapon) in the bag does not save armour")
                .Given(WearableAtRarity_, (sbyte)5)
                .And(BettingGuardWith_UsesIsCarried_, ItemEffectType.WeaponBettingProtectionAmulet, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.90)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(SourceSlotShouldBeEmpty)
                .And(TheBettingGuardShouldHave_UsesLeft, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACarriedRarityAmuletRaisesTheRarityByOneWithoutRolling()
        {
            await new Spec("A gamble with an Amulet for Increasing Rarity in the bag adds one rarity level and uses it up")
                .Given(WearableAtRarity_, (sbyte)3)
                .And(RarityAmuletIsCarried_, ItemEffectType.RarityIncreaseAmulet)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.90)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)4)
                .And(TheResultShouldSay_, Game18NConstString.RarityLevelIncreased)
                .And(NoRarityAmuletShouldBeCarried)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARarityAmuletIsNotUsedOnARareSevenItem()
        {
            await new Spec("An item already at rare 7 rolls normally and keeps the Amulet for Increasing Rarity")
                .Given(WearableAtRarity_, (sbyte)7)
                .And(RarityAmuletIsCarried_, ItemEffectType.RarityIncreaseAmulet)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.01)
                .WhenAsync(ProtectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)7)
                .And(TheRarityAmuletShouldStillBeCarried)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task OnlyARandomChampionAmuletChangesTheShellOptions(bool random)
        {
            await new Spec("A champion item keeps its shell options unless the worn amulet is a random one")
                .Given(ChampionWearableAtRarity_, (sbyte)0)
                .And(TheWearableHasAnOptionNoRollGives)
                .And(AmuletWith_UsesIsWorn_, ItemEffectType.Heroic, 3)
                .And(TheAmuletRollsShellOptions_, random)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.0)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(TheOptionShouldBeKept_, !random)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task OnlyARandomChampionScrollChangesTheShellOptions(bool random)
        {
            await new Spec("A champion item keeps its shell options unless the scroll is a random one")
                .Given(ChampionWearableAtRarity_, (sbyte)0)
                .And(TheWearableHasAnOptionNoRollGives)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(AChampionScrollIsUsed, MaterialType.GuaranteedChampionBlessingScroll)
                .And(TheScrollRollsShellOptions_, random)
                .And(NextRollWillBe_, 0.0)
                .WhenAsync(ProtectedRarifyIsExecuted)
                .Then(TheOptionShouldBeKept_, !random)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedBetWithARandomAmuletKeepsTheShellOptions()
        {
            await new Spec("A lost bet changes nothing, a random amulet included")
                .Given(ChampionWearableAtRarity_, (sbyte)5)
                .And(TheWearableHasAnOptionNoRollGives)
                .And(AmuletWith_UsesIsWorn_, ItemEffectType.RandomHeroic, 3)
                .And(TheAmuletRollsShellOptions_, true)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.99)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(TheOptionShouldBeKept_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChampionRarityAmuletRaisesChampionGearToRareEight()
        {
            await new Spec("A champion item at rare 7 reaches rare 8 with a Champion Amulet for Increasing Rarity")
                .Given(ChampionWearableAtRarity_, (sbyte)7)
                .And(RarityAmuletIsCarried_, ItemEffectType.HeroicRarityIncreaseAmulet)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.90)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)8)
                .And(NoRarityAmuletShouldBeCarried)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChampionRarityAmuletIsIgnoredOnOrdinaryGear()
        {
            await new Spec("An ordinary item gambles normally and keeps a Champion Amulet for Increasing Rarity")
                .Given(WearableAtRarity_, (sbyte)3)
                .And(RarityAmuletIsCarried_, ItemEffectType.HeroicRarityIncreaseAmulet)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.90)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(SourceSlotShouldBeEmpty)
                .And(TheRarityAmuletShouldStillBeCarried)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChampionBlessingAmuletCanReachRareEight()
        {
            await new Spec("A champion item gambled with a Champion Blessing Amulet worn can land on rare 8")
                .Given(ChampionWearableAtRarity_, (sbyte)0)
                .And(AmuletWith_UsesIsWorn_, ItemEffectType.Heroic, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.0130)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)8)
                .And(TheAmuletShouldHave_UsesLeft, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChampionBlessingAmuletKeepsChampionGearOnAFailedGamble()
        {
            await new Spec("A failed champion gamble with a Champion Blessing Amulet worn keeps the item")
                .Given(ChampionWearableAtRarity_, (sbyte)5)
                .And(AmuletWith_UsesIsWorn_, ItemEffectType.Heroic, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.90)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)5)
                .And(TheResultShouldSay_, Game18NConstString.ItemSurvivedWithProtection)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChampionBlessingAmuletRefusesOrdinaryGear()
        {
            await new Spec("An ordinary item cannot be gambled while wearing a Champion Blessing Amulet")
                .Given(WearableAtRarity_, (sbyte)0)
                .And(AmuletWith_UsesIsWorn_, ItemEffectType.Heroic, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.02)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(TheRefusalShouldBe_, Game18NConstString.YouAreWearingAnIncorrectAmulet)
                .And(GoldShouldBe_, 100_000L)
                .And(TheAmuletShouldHave_UsesLeft, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARandomChampionBlessingAmuletCanReachRareEight()
        {
            await new Spec("A champion item gambled with the random Champion Blessing Amulet worn can land on rare 8")
                .Given(ChampionWearableAtRarity_, (sbyte)0)
                .And(AmuletWith_UsesIsWorn_, ItemEffectType.RandomHeroic, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.0130)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)8)
                .And(TheAmuletShouldHave_UsesLeft, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARandomChampionBlessingAmuletKeepsChampionGearOnAFailedGamble()
        {
            await new Spec("A failed champion gamble with the random Champion Blessing Amulet worn keeps the item")
                .Given(ChampionWearableAtRarity_, (sbyte)5)
                .And(AmuletWith_UsesIsWorn_, ItemEffectType.RandomHeroic, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.90)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)5)
                .And(TheResultShouldSay_, Game18NConstString.ItemSurvivedWithProtection)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARandomChampionBlessingAmuletRefusesOrdinaryGear()
        {
            await new Spec("An ordinary item cannot be gambled while wearing the random Champion Blessing Amulet")
                .Given(WearableAtRarity_, (sbyte)0)
                .And(AmuletWith_UsesIsWorn_, ItemEffectType.RandomHeroic, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.02)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(TheRefusalShouldBe_, Game18NConstString.YouAreWearingAnIncorrectAmulet)
                .And(GoldShouldBe_, 100_000L)
                .And(TheAmuletShouldHave_UsesLeft, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChampionProtectionAmuletKeepsChampionGearAndIsGoneAfterItsOnlyUse()
        {
            await new Spec("A failed champion gamble with Weakened Fernon's Cursed Amulet worn keeps the item and spends the amulet")
                .Given(ChampionWearableAtRarity_, (sbyte)5)
                .And(AmuletWith_UsesIsWorn_, ItemEffectType.HeroicProtectionAmulet, 1)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.90)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)5)
                .And(TheResultShouldSay_, Game18NConstString.ItemSurvivedWithProtection)
                .And(NoAmuletShouldBeWorn)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChampionProtectionAmuletCanReachRareEight()
        {
            await new Spec("A champion item gambled with Weakened Fernon's Cursed Amulet worn can land on rare 8")
                .Given(ChampionWearableAtRarity_, (sbyte)0)
                .And(AmuletWith_UsesIsWorn_, ItemEffectType.HeroicProtectionAmulet, 1)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.0120)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)8)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChampionProtectionAmuletDoesNotWidenTheBands()
        {
            await new Spec("A roll just past the rare 1 band fails with Weakened Fernon's Cursed Amulet worn")
                .Given(ChampionWearableAtRarity_, (sbyte)3)
                .And(AmuletWith_UsesIsWorn_, ItemEffectType.HeroicProtectionAmulet, 1)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.52)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)3)
                .And(TheResultShouldSay_, Game18NConstString.ItemSurvivedWithProtection)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChampionProtectionAmuletRefusesOrdinaryGear()
        {
            await new Spec("An ordinary item cannot be gambled while wearing Weakened Fernon's Cursed Amulet")
                .Given(WearableAtRarity_, (sbyte)0)
                .And(AmuletWith_UsesIsWorn_, ItemEffectType.HeroicProtectionAmulet, 1)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.02)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(TheRefusalShouldBe_, Game18NConstString.YouAreWearingAnIncorrectAmulet)
                .And(GoldShouldBe_, 100_000L)
                .And(TheAmuletShouldHave_UsesLeft, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEventAmuletRefusesAnItemThatIsNotBound()
        {
            await new Spec("An item that is not bound cannot be gambled while wearing an event Blessing Amulet")
                .Given(WearableAtRarity_, (sbyte)0)
                .And(EventAmuletWith_UsesIsWorn_, ItemEffectType.RedAmulet, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.02)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(TheRefusalPacketsShouldBe_, Game18NConstString.CanOnlyBeUsedOnBoundItems)
                .And(WearableRarityShouldBe_, (sbyte)0)
                .And(GoldShouldBe_, 100_000L)
                .And(CellonRemainingShouldBe_, (short)100)
                .And(TheAmuletShouldHave_UsesLeft, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEventAmuletRefusesAnItemBoundToAnotherCharacter()
        {
            await new Spec("An item bound to someone else cannot be gambled while wearing an event Protection Amulet")
                .Given(WearableAtRarity_, (sbyte)0)
                .And(TheItemIsBoundToCharacter_, 999L)
                .And(EventAmuletWith_UsesIsWorn_, ItemEffectType.BlueAmulet, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.02)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(TheRefusalPacketsShouldBe_, Game18NConstString.CanOnlyBeUsedOnBoundItems)
                .And(GoldShouldBe_, 100_000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEventAmuletGuardsAnItemBoundToTheGambler()
        {
            await new Spec("A failed gamble of an item bound to the gambler keeps it with an event Blessing Amulet worn")
                .Given(WearableAtRarity_, (sbyte)5)
                .And(TheItemIsBoundToTheGambler)
                .And(EventAmuletWith_UsesIsWorn_, ItemEffectType.RedAmulet, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.90)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)5)
                .And(TheResultShouldSay_, Game18NConstString.ItemSurvivedWithProtection)
                .And(TheAmuletShouldHave_UsesLeft, 2)
                .And(GoldShouldBe_, 99_500L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEventChampionAmuletChecksTheChampionLevelFirst()
        {
            await new Spec("An ordinary item that is not bound is refused as the wrong amulet by an event Champion Blessing Amulet")
                .Given(WearableAtRarity_, (sbyte)0)
                .And(EventAmuletWith_UsesIsWorn_, ItemEffectType.Heroic, 3)
                .And(MaterialsInInventory)
                .And(CharacterHasGold_, 100_000L)
                .And(NextRollWillBe_, 0.02)
                .WhenAsync(UnprotectedRarifyIsExecuted)
                .Then(TheRefusalShouldBe_, Game18NConstString.YouAreWearingAnIncorrectAmulet)
                .And(GoldShouldBe_, 100_000L)
                .ExecuteAsync();
        }

        // --- Givens ---

        [TestMethod]
        public async Task AChampionBlessingScrollIsKeptOnSuccess()
        {
            await new Spec("A Champion Blessing scroll lets champion gear reach rarity 8 and is only spent by a failure")
                .Given(ChampionWearableAtRarity_, (sbyte)0)
                .And(MaterialsInInventory)
                .And(AChampionScrollIsUsed, MaterialType.ChampionBlessingScroll)
                .And(CharacterHasGold_, 10_000L)
                .And(NextRollWillBe_, 0.0)
                .WhenAsync(ProtectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)8)
                .And(ChampionScrollsLeftShouldBe_, MaterialType.ChampionBlessingScroll, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedBetSpendsTheChampionBlessingScrollAndKeepsTheGear()
        {
            await new Spec("A failure spends the Champion Blessing scroll and leaves the gear as it was")
                .Given(ChampionWearableAtRarity_, (sbyte)3)
                .And(MaterialsInInventory)
                .And(AChampionScrollIsUsed, MaterialType.ChampionBlessingScroll)
                .And(CharacterHasGold_, 10_000L)
                .And(NextRollWillBe_, 0.9999)
                .WhenAsync(ProtectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)3)
                .And(ChampionScrollsLeftShouldBe_, MaterialType.ChampionBlessingScroll, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGuaranteedChampionScrollAlwaysLands()
        {
            await new Spec("Even the worst roll lands with a guaranteed scroll, which is spent")
                .Given(ChampionWearableAtRarity_, (sbyte)0)
                .And(MaterialsInInventory)
                .And(AChampionScrollIsUsed, MaterialType.GuaranteedChampionBlessingScroll)
                .And(CharacterHasGold_, 10_000L)
                .And(NextRollWillBe_, 0.9999)
                .WhenAsync(ProtectedRarifyIsExecuted)
                .Then(WearableRarityShouldBe_, (sbyte)1)
                .And(ChampionScrollsLeftShouldBe_, MaterialType.GuaranteedChampionBlessingScroll, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChampionScrollRefusesOrdinaryGear()
        {
            await new Spec("A Champion Blessing scroll works on champion gear only")
                .Given(WearableAtRarity_, (sbyte)0)
                .And(MaterialsInInventory)
                .And(AChampionScrollIsUsed, MaterialType.ChampionBlessingScroll)
                .And(CharacterHasGold_, 10_000L)
                .WhenAsync(ProtectedRarifyIsExecuted)
                .Then(TheRefusalShouldBe_, Game18NConstString.CanNotGambleThat)
                .And(WearableRarityShouldBe_, (sbyte)0)
                .And(ChampionScrollsLeftShouldBe_, MaterialType.ChampionBlessingScroll, 1)
                .ExecuteAsync();
        }

        private void WearableAtRarity_(sbyte rare) => PlaceWearable(rare, EquipmentType.Armor);

        private void ChampionWearableAtRarity_(sbyte rare)
        {
            PlaceWearable(rare, EquipmentType.Armor);
            _wearable.ItemInstance.Item.IsHeroic = true;
        }

        private void TheWearableHasAnOptionNoRollGives() => ((WearableInstance)_wearable.ItemInstance).EquipmentOptions =
            [new EquipmentOptionDto { Level = 1, Type = (byte)ArmorShellOptionType.PvpImmuneToFire, Value = 1 }];

        private void TheAmuletRollsShellOptions_(bool random) => _session.Character.Inventory
            .LoadBySlotAndType((short)EquipmentType.Amulet, NoscorePocketType.Wear).NotNull().ItemInstance.Item.RollsShellOptions = random;

        private void TheScrollRollsShellOptions_(bool random) =>
            _session.Character.NpcDialog.NotNull().OpenedBy.NotNull().RollsShellOptions = random;

        private void TheOptionShouldBeKept_(bool kept)
        {
            var options = ((WearableInstance)_wearable.ItemInstance).EquipmentOptions.NotNull();
            Assert.AreEqual(kept, options.Any(o => o.Type == (byte)ArmorShellOptionType.PvpImmuneToFire));
            Assert.AreNotEqual(0, options.Count);
        }

        private void AmuletWith_UsesIsWorn_(ItemEffectType effect, int uses) => WearAmulet(effect, uses, false);

        private void EventAmuletWith_UsesIsWorn_(ItemEffectType effect, int uses) => WearAmulet(effect, uses, true);

        private void TheItemIsBoundToCharacter_(long characterId) => _wearable.ItemInstance.BoundCharacterId = characterId;

        private void TheItemIsBoundToTheGambler() => _wearable.ItemInstance.BoundCharacterId = _session.Character.CharacterId;

        private void WearAmulet(ItemEffectType effect, int uses, bool onlyForBoundItems)
        {
            var item = new Item
            {
                VNum = 282,
                Type = NoscorePocketType.Equipment,
                ItemType = ItemType.Fashion,
                EquipmentSlot = EquipmentType.Amulet,
                Effect = effect,
                EffectValue = 3,
                OnlyForBoundItems = onlyForBoundItems,
            };
            _session.Character.Hold(new WearableInstance(item, new Mock<ILogger<WearableInstance>>().Object, World.LogLanguageLocalizer)
                {
                    DurabilityPoint = uses,
                }, NoscorePocketType.Wear, (short)EquipmentType.Amulet);
        }

        private void RingAtRarity_(sbyte rare) => PlaceWearable(rare, EquipmentType.Ring);

        private void RarityAmuletIsCarried_(ItemEffectType effect)
        {
            var item = new Item
            {
                VNum = RarityAmuletVNum,
                Type = NoscorePocketType.Equipment,
                ItemType = ItemType.Fashion,
                EquipmentSlot = EquipmentType.Amulet,
                Effect = effect,
            };
            _session.Character.Hold(new WearableInstance(item, new Mock<ILogger<WearableInstance>>().Object, World.LogLanguageLocalizer),
                NoscorePocketType.Equipment, 1);
        }

        private const short BettingGuardVNum = 258;

        private void BettingGuardWith_UsesIsCarried_(ItemEffectType effect, int uses)
        {
            var item = new Item
            {
                VNum = BettingGuardVNum,
                Type = NoscorePocketType.Equipment,
                ItemType = ItemType.Jewelery,
                EquipmentSlot = EquipmentType.Amulet,
                Effect = effect,
                EffectValue = 3,
            };
            _session.Character.Hold(new WearableInstance(item, new Mock<ILogger<WearableInstance>>().Object, World.LogLanguageLocalizer)
                {
                    DurabilityPoint = uses,
                }, NoscorePocketType.Equipment, 2);
        }

        private InventoryItemInstance? CarriedBettingGuard() => _session.Character.Inventory.GetAll()
            .FirstOrDefault(i => i.ItemInstance.Item.VNum == BettingGuardVNum);

        private void TheBettingGuardShouldHave_UsesLeft(int uses) =>
            Assert.AreEqual(uses, CarriedBettingGuard().NotNull().ItemInstance.DurabilityPoint);

        private void NoBettingGuardShouldBeCarried() => Assert.IsNull(CarriedBettingGuard());

        private void PlaceWearable(sbyte rare, EquipmentType slot)
        {
            var item = new Item
            {
                VNum = ArmorVNum,
                Type = NoscorePocketType.Equipment,
                ItemType = ItemType.Armor,
                EquipmentSlot = slot,
            };
            var wearable = new WearableInstance(item, new Mock<ILogger<WearableInstance>>().Object,
                World.LogLanguageLocalizer)
            {
                Rare = rare,
            };
            _wearable = _session.Character.Hold(wearable, NoscorePocketType.Equipment, 0);
        }

        private void SourceWearableHasPreExistingDefenseStats()
        {
            var wearable = (WearableInstance)_wearable.ItemInstance;
            wearable.CloseDefence = 50;
            wearable.DistanceDefence = 50;
            wearable.MagicDefence = 50;
        }

        private void MaterialsInInventory()
        {
            AddStack(CellonVNum, 100, slot: 0);
            AddStack(ScrollVNum, 5, slot: 1);
        }

        private void CellonInInventoryNoScroll() => AddStack(CellonVNum, 100, slot: 0);

        private void CellonAnd_ScrollsInInventory(short scrolls)
        {
            AddStack(CellonVNum, 100, slot: 0);
            AddStack(ScrollVNum, scrolls, slot: 1);
        }

        private void CellonAndEventScrollInInventory()
        {
            AddStack(CellonVNum, 100, slot: 0);
            _session.Character.Hold(new ItemInstance(new Item
            {
                VNum = EventScrollVNum, Type = NoscorePocketType.Main, Material = MaterialType.EquipmentProtectionScroll,
            }) { Amount = 5 }, NoscorePocketType.Main, 1);
        }

        private void EventScrollShouldHaveBeenConsumed() =>
            Assert.AreEqual(4, _session.Character.Inventory.CountItem(EventScrollVNum));

        private void AddStack(short vnum, short amount, short slot)
        {
            _session.Character.Hold(new ItemInstance(new Item { VNum = vnum, Type = NoscorePocketType.Main }) { Amount = amount },
                NoscorePocketType.Main, slot);
        }

        private void CharacterHasGold_(long gold) => _session.Character.Gold = gold;

        private void NextRollWillBe_(double roll) => _random.Setup(r => r.NextDouble()).Returns(roll);

        private void AChampionScrollIsUsed(MaterialType material)
        {
            var scroll = new Item { VNum = UpgradeMaterials.VNum(material), Type = NoscorePocketType.Main, Material = material };
            _session.Character.Hold(new ItemInstance(scroll) { Amount = 1 }, NoscorePocketType.Main, 6);
            World.NpcDialogService.OpenRemotely(_session.Character, NpcDialogWindow.ShopMenu, 125, scroll);
        }

        // --- Whens ---

        private async Task UnprotectedRarifyIsExecuted() => _result = await _unprotected.ExecuteAsync(
            _session, BuildPacket(UpgradePacketType.RarifyItem));

        private async Task ProtectedRarifyIsExecuted() => _result = await _protected.ExecuteAsync(
            _session, BuildPacket(UpgradePacketType.RarifyItemProtected));

        private async Task ProtectedBetsUntilRarity_AreExecuted(byte target)
        {
            var packet = BuildPacket(UpgradePacketType.RarifyItemProtected);
            packet.TargetRarity = target;
            _result = await _protected.ExecuteAsync(_session, packet);
        }

        private static UpgradePacket BuildPacket(UpgradePacketType type) => new()
        {
            UpgradeType = type,
            InventoryType = PocketType.Equipment,
            Slot = 0,
        };

        // --- Thens ---

        private void ChampionScrollsLeftShouldBe_(MaterialType material, int amount) =>
            Assert.AreEqual(amount, _session.Character.Inventory.CountItem(UpgradeMaterials.VNum(material)));


        private void WearableRarityShouldBe_(sbyte expected) =>
            Assert.AreEqual(expected, ((WearableInstance)_session.Character.Inventory
                .LoadBySlotAndType(0, NoscorePocketType.Equipment).NotNull().ItemInstance).Rare);

        private void WearableShouldNotBeFixed() =>
            Assert.AreNotEqual(true, ((WearableInstance)_session.Character.Inventory
                .LoadBySlotAndType(0, NoscorePocketType.Equipment).NotNull().ItemInstance).IsFixed);

        private void SourceSlotShouldBeEmpty() =>
            Assert.IsNull(_session.Character.Inventory.LoadBySlotAndType(0, NoscorePocketType.Equipment));

        private void TheArmourShouldSpend_RarityPointsOnDefenceAndDodge(int points)
        {
            var armour = (WearableInstance)_session.Character.Inventory
                .LoadBySlotAndType(0, NoscorePocketType.Equipment).NotNull().ItemInstance;
            Assert.AreEqual(points, armour.CloseDefence + armour.DistanceDefence + armour.MagicDefence + armour.DefenceDodge);
            Assert.AreEqual(armour.DefenceDodge, armour.DistanceDefenceDodge);
        }

        private InventoryItemInstance? WornAmulet() =>
            _session.Character.Inventory.LoadBySlotAndType(EquipmentType.Amulet, NoscorePocketType.Wear);

        private void TheAmuletShouldHave_UsesLeft(int uses) =>
            Assert.AreEqual(uses, WornAmulet().NotNull().ItemInstance.DurabilityPoint);

        private void NoAmuletShouldBeWorn() => Assert.IsNull(WornAmulet());

        private int CarriedRarityAmulets() => _session.Character.Inventory.GetAll()
            .Count(i => i.ItemInstance.Item.VNum == RarityAmuletVNum);

        private void NoRarityAmuletShouldBeCarried() => Assert.AreEqual(0, CarriedRarityAmulets());

        private void TheRarityAmuletShouldStillBeCarried() => Assert.AreEqual(1, CarriedRarityAmulets());

        private void TheResultShouldSay_(Game18NConstString message) =>
            Assert.AreEqual(message, _result.OfType<MsgiPacket>().Single().Message);

        private void TheChatLineShouldCarryTheRarity_(long rare)
        {
            var say = _result.OfType<NosCore.Packets.ServerPackets.Chats.SayiPacket>().Single();
            Assert.AreEqual(Game18NConstString.GambleSuccessful, say.Message);
            Assert.AreEqual(rare, say.Game18NArguments[0]);
        }

        private void TheRefusalShouldBe_(Game18NConstString message) =>
            Assert.AreEqual(message, _result.OfType<MsgiPacket>().Single().Message);

        private void TheRefusalPacketsShouldBe_(Game18NConstString message)
        {
            Assert.AreEqual(2, _result.Count);
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = message }, _result[0] as MsgiPacket);
            PacketAssert.AreEqual(new ShopEndPacket { Type = ShopEndPacketType.CloseSubWindow }, _result[1] as ShopEndPacket);
        }

        private void CellonRemainingShouldBe_(short expected) =>
            Assert.AreEqual(expected, _session.Character.Inventory.CountItem(CellonVNum));

        private void ScrollShouldHaveBeenConsumed() =>
            Assert.AreEqual(4, _session.Character.Inventory.CountItem(ScrollVNum));

        private void GoldShouldBe_(long expected) => Assert.AreEqual(expected, _session.Character.Gold);

        private void NoPacketsShouldHaveBeenReturned() => Assert.AreEqual(0, _result?.Count ?? 0);

        private void TheMissingScrollShouldBeReported()
        {
            Assert.AreEqual(Game18NConstString.NotEnoughIngredients, _result.OfType<InfoiPacket>().Single().Message);
            Assert.IsTrue(_result.OfType<ShopEndPacket>().Any());
        }

        private void TheWindowShouldEndWith_(OptionWindowState state)
        {
            Assert.AreEqual(state, _result.OfType<ZiSucPacket>().Single().State);
            Assert.IsInstanceOfType<ZiSucPacket>(_result[^1]);
            Assert.IsFalse(_result.OfType<ShopEndPacket>().Any());
        }
    }
}
