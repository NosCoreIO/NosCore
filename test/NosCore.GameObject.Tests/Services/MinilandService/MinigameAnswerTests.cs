//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.MinilandPointService;
using Microsoft.EntityFrameworkCore;
using NodaTime;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.ReputationService;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using Moq;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.ClientPackets.Miniland;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Miniland;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using NosCore.Data.Enumerations.Miniland;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Tests.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.SkillService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Tests.Services.MinilandService
{
    [TestClass]
    public class MinigameAnswerTests
    {
        private TestWorld World;
        private MinigameService _minigames;
        private ClientSession _session;
        private IMinilandService _minilandProvider;
        private InventoryItemInstance _minilandObject;
        private ItemGenerationService _itemProvider;
        private MapDesignObject _mapObject;
        private readonly Mock<IMailHub> _mailHub = new();
        private readonly Mock<IEquipmentStatsService> _equipment = new();

        private static readonly short[] TenKinds = Enumerable.Range(2101, 10).Select(vnum => (short)vnum).ToArray();

        private List<ItemDto> MinilandItems => new(TenKinds.Select(vnum => new Item { Type = NoscorePocketType.Etc, VNum = vnum }))
        {
            new Item { Type = NoscorePocketType.Miniland, VNum = 3000, ItemType = ItemType.Minigame, MinilandObjectPoint = 2000, IsWarehouse = false, EquipmentSlot = EquipmentType.Amulet, MinigameType = MinigameType.Sawmill },
            new Item { Type = NoscorePocketType.Miniland, VNum = 3001, ItemType = ItemType.Minigame, MinilandObjectPoint = 100, IsWarehouse = true },
            new Item { Type = NoscorePocketType.Miniland, VNum = 3002, ItemType = ItemType.Minigame, MinilandObjectPoint = 2000, MinigameType = MinigameType.Quarry },
            new Item { Type = NoscorePocketType.Main, VNum = 1269, Effect = ItemEffectType.MinigameDurabilityCoupon, EffectValue = 300 },
            new Item { Type = NoscorePocketType.Main, VNum = 1271, Effect = ItemEffectType.ProductionCoupon, EffectValue = 500 },
            new Item { Type = NoscorePocketType.Main, VNum = 1272, Effect = ItemEffectType.MinigameDurabilityCoupon, EffectValue = 500 },
            new Item { Type = NoscorePocketType.Etc, VNum = 393, Effect = ItemEffectType.MinigameChest, EffectValue = 1 },
            new Item { Type = NoscorePocketType.Etc, VNum = 392, Effect = ItemEffectType.MinigameChest, EffectValue = 0 },
        };

        private static MinigameRewardService MinigameRewards => new(
            new[] { 999, 4999, 9999, 13999, 17999, 1000000 }
                .Select((max, level) => new MinigameScoreDto
                    { MinigameScoreId = (short)(10 + level), MinigameType = MinigameType.Sawmill, Level = (byte)level, MaximumScore = max })
                .ToList(),
            Enumerable.Range(0, 5)
                .Select(level => new MinigameRewardDto
                    { MinigameRewardId = (short)level, MinigameVNum = 3000, Level = (byte)level, ItemVNum = 1269, Amount = 2 })
                .Concat(TenKinds.Select((vnum, index) => new MinigameRewardDto
                    { MinigameRewardId = (short)(5 + index), MinigameVNum = 3002, Level = 0, ItemVNum = vnum, Amount = 1 }))
                .ToList(),
            [new MinigameBoxDto { MinigameVNum = 3000, Level = 1, DurabilityCost = 15 }],
            new RandomProvider());

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _minilandProvider = await World.OpenMinilandAsync(_session);
            _itemProvider = World.CreateItemGenerator(MinilandItems);
            World.Inject(_mailHub.Object);
            _equipment.Setup(s => s.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            UseRewards(MinigameRewards);
        }

        private void UseRewards(IMinigameRewardService rewards) =>
            _minigames = new MinigameService(World.InventoryService, _itemProvider, rewards,
                World.Clock, new ItemCatalog(MinilandItems), World.Create<ItemDeliveryService>(), Effects.Held(World.Create<BuffService>(), _equipment.Object),
                _minilandProvider, new MinilandPointService(), new ReputationService(), _equipment.Object);

        [TestMethod]
        public async Task PlayMinigameWithoutObjectShouldFail()
        {
            await new Spec("Play minigame without object should fail")
                .WhenAsync(PlayingMinigameWithoutObject)
                .Then(NothingShouldHappen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PlayMinigameWithWarehouseShouldFail()
        {
            await new Spec("Play minigame with warehouse should fail")
                .Given(WarehouseObjectExistsAndPlaced)
                .WhenAsync(PlayingMinigameOnWarehouse)
                .Then(NothingShouldHappen)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(39, 25_001L, Game18NConstString.LevelTooLowForMinigame, 40)]
        [DataRow(40, 25_000L, Game18NConstString.ReputationTooLowForMinigame, 25_001)]
        public async Task PlayingBelowWhatTheMinigameNeedsIsRefused(int level, long reputation, Game18NConstString message, int needed)
        {
            await new Spec("Playing below what the minigame needs is refused")
                .Given(TheMinigameNeedsLevelFortyAndGreenExpert)
                .And(ThePlayerHasLevel_AndReputation_, level, reputation)
                .WhenAsync(PlayingMinigame)
                .Then(TheOnlyAnswerIs_With_, message, needed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PlayingWithExactlyWhatTheMinigameNeedsStartsIt()
        {
            await new Spec("Playing with exactly what the minigame needs starts it")
                .Given(TheMinigameNeedsLevelFortyAndGreenExpert)
                .And(ThePlayerHasLevel_AndReputation_, 40, 25_001L)
                .And(MinilandHasPoints)
                .WhenAsync(PlayingMinigame)
                .Then(TheStartedMinigameShouldBe_, MinigameType.Sawmill)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PlayMinigameWithZeroDurabilityShouldFail()
        {
            await new Spec("Play minigame with zero durability should fail")
                .Given(MinigameObjectExistsAndPlacedWithZeroDurability)
                .WhenAsync(PlayingMinigame)
                .Then(ShouldReceiveRestoreDurabilityMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PlayMinigameWithZeroMinilandPointsShouldAskConfirmation()
        {
            await new Spec("Play minigame with zero miniland points should ask confirmation")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasZeroPoints)
                .WhenAsync(PlayingMinigame)
                .Then(ShouldReceiveConfirmationQuestion)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ConfirmingWithoutPointsStartsTheMinigameOfTheObject()
        {
            await new Spec("Confirming without points starts the minigame of the object")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasZeroPoints)
                .WhenAsync(ConfirmingTheQuestion)
                .Then(TheStartedMinigameShouldBe_, MinigameType.Sawmill)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PlayingStartsTheMinigameOfTheObject()
        {
            await new Spec("Playing starts the minigame of the object")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints)
                .WhenAsync(PlayingMinigame)
                .Then(TheStartedMinigameShouldBe_, MinigameType.Sawmill)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AScoreEarnsTheBoxOfItsBand()
        {
            await new Spec("A score earns the box of its band")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints)
                .AndAsync(PlayingMinigame)
                .And(GameRunsForSeconds_, 60)
                .WhenAsync(Scoring_, 12000)
                .Then(TheEarnedBoxShouldBe_, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ShowManagementShouldSucceed()
        {
            await new Spec("Show management should succeed")
                .Given(MinigameObjectExistsAndPlaced)
                .WhenAsync(ShowingManagement)
                .Then(ShouldReceiveManagementPacket)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ShowGiftsShouldSucceed()
        {
            await new Spec("Show gifts should succeed")
                .Given(MinigameObjectExistsAndPlaced)
                .WhenAsync(ShowingGifts)
                .Then(ShouldReceiveGiftsPacket)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADurabilityCouponRepairsTheMinigame()
        {
            await new Spec("A durability coupon adds its points to the minigame's durability")
                .Given(MinigameObjectExistsAndPlaced)
                .And(CharacterHolds_, (short)1269)
                .WhenAsync(UsingACoupon)
                .Then(DurabilityShouldBe_, 1300)
                .And(CharacterShouldHold_Of_, 0, (short)1269)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACouponIsRefusedWhenLessThanItsMinimumRepairIsMissing()
        {
            await new Spec("A coupon is kept when less than 300 durability is missing")
                .Given(MinigameObjectExistsAndPlacedWithDurability_, 1800)
                .And(CharacterHolds_, (short)1269)
                .WhenAsync(UsingACoupon)
                .Then(DurabilityShouldBe_, 1800)
                .And(CharacterShouldHold_Of_, 1, (short)1269)
                .And(CouponRefusedMessageShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACouponDoesNotRepairPastTheMaximum()
        {
            await new Spec("A coupon stops at the minigame's maximum durability")
                .Given(MinigameObjectExistsAndPlacedWithDurability_, 1650)
                .And(CharacterHolds_, (short)1272)
                .WhenAsync(UsingACoupon)
                .Then(DurabilityShouldBe_, 2000)
                .And(CharacterShouldHold_Of_, 0, (short)1272)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AProductionCouponIsNotARepairCoupon()
        {
            await new Spec("Without a durability coupon nothing is spent and the client is told there are none")
                .Given(MinigameObjectExistsAndPlaced)
                .And(CharacterHolds_, (short)1271)
                .WhenAsync(UsingACoupon)
                .Then(DurabilityShouldBe_, 1000)
                .And(CharacterShouldHold_Of_, 1, (short)1271)
                .And(NoCouponsMessageShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ScoringWithoutAStartedGameEarnsNothing()
        {
            await new Spec("Scoring without a started game earns nothing")
                .Given(MinigameObjectExistsAndPlaced)
                .WhenAsync(Scoring_, 999999)
                .Then(NoBoxShouldBeEarned)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ScoringTooSoonAfterTheStartEarnsNothing()
        {
            await new Spec("Scoring too soon after the start earns nothing")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints)
                .AndAsync(PlayingMinigame)
                .And(GameRunsForSeconds_, 5)
                .WhenAsync(Scoring_, 999999)
                .Then(NoBoxShouldBeEarned)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SelectingAGiftWithoutAFinishedGameGrantsNothing()
        {
            await new Spec("Selecting a gift without a finished game grants nothing")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints)
                .WhenAsync(SelectingGift_, 1)
                .Then(RewardsShouldBeGranted_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFinishedGameGrantsOneRewardUpToTheEarnedBox()
        {
            await new Spec("A finished game grants one reward up to the earned box")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints)
                .AndAsync(PlayingMinigame)
                .And(GameRunsForSeconds_, 60)
                .AndAsync(Scoring_, 5000)
                .WhenAsync(SelectingGift_, 2)
                .AndAsync(SelectingGift_, 1)
                .AndAsync(SelectingGift_, 1)
                .Then(RewardsShouldBeGranted_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(49, (short)2)]
        [DataRow(50, (short)3)]
        [DataRow(99, (short)3)]
        [DataRow(100, (short)4)]
        public async Task AnArmourShellRaisesTheRewardInWholeItems(int percent, short amount)
        {
            await new Spec("An armour shell raises a minigame reward by its percentage, rounded down to whole items")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints)
                .And(TheWornArmourRaisesRewardsBy_, percent)
                .AndAsync(PlayingMinigame)
                .And(GameRunsForSeconds_, 60)
                .AndAsync(Scoring_, 5000)
                .WhenAsync(SelectingGift_, 1)
                .Then(TheRewardShownShouldBe_, amount)
                .And(CharacterShouldHold_Of_, (int)amount, (short)1269)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SelectingAGiftWithoutProductionPointsSaysSo()
        {
            await new Spec("Selecting a gift without production points says so")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasZeroPoints)
                .AndAsync(ConfirmingTheQuestion)
                .And(GameRunsForSeconds_, 60)
                .AndAsync(Scoring_, 5000)
                .WhenAsync(SelectingGift_, 1)
                .Then(RewardsShouldBeGranted_, 0)
                .And(ShouldReceiveNotEnoughProductionPointsMessage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RefillWithANegativeAmountIsIgnored()
        {
            await new Spec("Refill with a negative amount is ignored")
                .Given(MinigameObjectExistsAndPlaced)
                .And(CharacterHasGold_, 0L)
                .WhenAsync(Refilling_, -100000)
                .Then(GoldShouldBe_, 0L)
                .And(DurabilityShouldBe_, 1000)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RefillPastTheMaximumDurabilityIsIgnored()
        {
            await new Spec("Refill past the maximum durability is ignored")
                .Given(MinigameObjectExistsAndPlaced)
                .And(CharacterHasGold_, 1000000L)
                .WhenAsync(Refilling_, 200000)
                .Then(GoldShouldBe_, 1000000L)
                .And(DurabilityShouldBe_, 1000)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RefillCostingMoreThanTheGoldHeldIsIgnored()
        {
            await new Spec("Refill costing more than the gold held is ignored")
                .Given(MinigameObjectExistsAndPlaced)
                .And(CharacterHasGold_, 100L)
                .WhenAsync(Refilling_, 50000)
                .Then(GoldShouldBe_, 100L)
                .And(DurabilityShouldBe_, 1000)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RefillCostsOneHundredGoldPerPoint()
        {
            await new Spec("Refill costs one hundred gold per point")
                .Given(MinigameObjectExistsAndPlaced)
                .And(CharacterHasGold_, 1000000L)
                .WhenAsync(Refilling_, 50000)
                .Then(GoldShouldBe_, 950000L)
                .And(DurabilityShouldBe_, 1500)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OpeningAGiftBatchEmptiesThatLevelsBoxes()
        {
            await new Spec("Opening a gift batch empties that level's boxes")
                .Given(MinigameObjectExistsAndPlaced)
                .And(ObjectHasLevel1Boxes_, 2)
                .WhenAsync(OpeningGiftBatch)
                .Then(Level1BoxesShouldBe_, 0)
                .And(CharacterShouldHold_Of_, 4, (short)1269)
                .And(ReceivedItemMessageShouldSay_, 4)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(2)]
        [DataRow(3)]
        [DataRow(4)]
        public async Task OpeningAHigherGiftBatchEmptiesOnlyThatLevelsBoxes(int tier)
        {
            MinigameObjectExistsAndPlaced();
            _mapObject.Level1BoxAmount = 1;
            SetBoxes(tier, 2);

            await Send_(MinigamePacketType.OpenGiftBatch, tier);

            Assert.AreEqual(0, BoxesAt(tier));
            Assert.AreEqual(1, _mapObject.Level1BoxAmount);
            CharacterShouldHold_Of_(4, 1269);
        }

        [TestMethod]
        public async Task AFullGiftBatchGivesEveryItemItDrew()
        {
            MinigameObjectExistsAndPlaced();
            ObjectHasLevel1Boxes_(200);

            await OpeningGiftBatch();

            Level1BoxesShouldBe_(0);
            CharacterShouldHold_Of_(400, 1269);
        }

        [TestMethod]
        public async Task AGiftBatchWithMoreKindsThanTheWindowShowsGivesThemAll()
        {
            World.WorldConfiguration.Value.BackpackSize = 48;
            PlaceMinigame(_session.Character.CharacterId, 1000, 3002);
            ObjectHasLevel1Boxes_(250);

            await OpeningGiftBatch();

            Assert.AreEqual(250, TenKinds.Sum(vnum => _session.Character.Inventory.CountItem(vnum)));
            Assert.AreEqual(9, _session.LastPackets.OfType<MloPmgPacket>().Single().MloPmgSubPackets?.Count(p => p != null && TenKinds.Contains(p.BoxVNum)));
        }

        [TestMethod]
        public async Task AGiftBatchOutsideTheFiveLevelsOpensNothing()
        {
            MinigameObjectExistsAndPlaced();
            ObjectHasLevel1Boxes_(2);

            await Send_(MinigamePacketType.OpenGiftBatch, 5);

            Level1BoxesShouldBe_(2);
            NothingShouldHappen();
        }

        [TestMethod]
        public async Task AnEmptyGiftBatchOpensNothing()
        {
            MinigameObjectExistsAndPlaced();

            await Send_(MinigamePacketType.OpenGiftBatch, 2);

            NothingShouldHappen();
        }

        [TestMethod]
        public async Task PlayingShowsTheMapThePlayerIsBusy()
        {
            await new Spec("Playing shows the map the player is busy")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints)
                .WhenAsync(PlayingMinigame)
                .Then(TheMapShouldSeeThePlayerBusy)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task StoppingEndsTheBusyAnimationForTheMap()
        {
            await new Spec("Stopping ends the busy animation for the map")
                .Given(MinigameObjectExistsAndPlaced)
                .WhenAsync(StoppingTheGame)
                .Then(TheMapShouldSeeTheAnimationEnd)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FinishingEndsTheBusyAnimationForTheMap()
        {
            await new Spec("Finishing ends the busy animation for the map")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints)
                .AndAsync(PlayingMinigame)
                .And(GameRunsForSeconds_, 60)
                .WhenAsync(Scoring_, 12000)
                .Then(TheMapShouldSeeTheAnimationEnd)
                .ExecuteAsync();
        }

        private Task StoppingTheGame() => Send_(MinigamePacketType.BroadcastEffect, null);

        private void TheMapShouldSeeThePlayerBusy()
        {
            var dance = _session.Character.MapInstance.LastPackets.OfType<GuriDancePacket>().Single();
            Assert.AreEqual(VisualType.Player, dance.VisualType);
            Assert.AreEqual(_session.Character.CharacterId, dance.VisualId);
        }

        private void TheMapShouldSeeTheAnimationEnd()
        {
            var end = _session.Character.MapInstance.LastPackets.OfType<GuriPacket>()
                .Single(p => p.Type == GuriPacketType.CharacterAnimation);
            Assert.AreEqual((uint)VisualType.Player, end.Argument);
            Assert.AreEqual(_session.Character.CharacterId, end.EntityId);
        }

        private void SetBoxes(int tier, byte amount)
        {
            switch (tier)
            {
                case 1: _mapObject.Level2BoxAmount = amount; break;
                case 2: _mapObject.Level3BoxAmount = amount; break;
                case 3: _mapObject.Level4BoxAmount = amount; break;
                default: _mapObject.Level5BoxAmount = amount; break;
            }
        }

        private int BoxesAt(int tier) => tier switch
        {
            1 => _mapObject.Level2BoxAmount,
            2 => _mapObject.Level3BoxAmount,
            3 => _mapObject.Level4BoxAmount,
            _ => _mapObject.Level5BoxAmount
        };

        [TestMethod]
        public async Task OpeningAGiftBatchOfAnotherPlayersObjectGrantsNothing()
        {
            await new Spec("Opening a gift batch of another player's object grants nothing")
                .Given(MinigameObjectOfAnotherPlayerExistsAndPlaced)
                .And(ObjectHasLevel1Boxes_, 2)
                .WhenAsync(OpeningGiftBatch)
                .Then(Level1BoxesShouldBe_, 2)
                .And(NothingShouldHappen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PlayingWithFewerPointsThanARewardCostsAsksConfirmation()
        {
            await new Spec("Playing with fewer points than a reward costs asks confirmation")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints_, 50L)
                .WhenAsync(PlayingMinigame)
                .Then(ShouldReceiveConfirmationQuestion)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClaimingARewardSpendsItsPoints()
        {
            await new Spec("Claiming a reward spends its points")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints)
                .AndAsync(PlayingMinigame)
                .And(GameRunsForSeconds_, 60)
                .AndAsync(Scoring_, 5000)
                .WhenAsync(SelectingGift_, 1)
                .Then(RewardsShouldBeGranted_, 1)
                .And(MinilandPointsShouldBe_, 1900L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReducedProductionPointConsumptionLowersARewardsCost()
        {
            await new Spec("Reduced production point consumption lowers a reward's cost")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints)
                .And(WornEquipmentReducesProductionPointConsumptionBy_, 20)
                .AndAsync(PlayingMinigame)
                .And(GameRunsForSeconds_, 60)
                .AndAsync(Scoring_, 5000)
                .WhenAsync(SelectingGift_, 1)
                .Then(RewardsShouldBeGranted_, 1)
                .And(MinilandPointsShouldBe_, 1920L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AReducedCostIsEnoughToPlayWithoutConfirmation()
        {
            await new Spec("A reduced cost is enough to play without confirmation")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints_, 90L)
                .And(WornEquipmentReducesProductionPointConsumptionBy_, 20)
                .WhenAsync(PlayingMinigame)
                .Then(NoConfirmationQuestionShouldBeAsked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClaimingARewardShowsThePointsLeft()
        {
            await new Spec("Claiming a reward shows the points left")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints)
                .AndAsync(PlayingMinigame)
                .And(GameRunsForSeconds_, 60)
                .AndAsync(Scoring_, 5000)
                .WhenAsync(SelectingGift_, 1)
                .Then(ThePointsShownShouldBe_, 1900L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AClaimedRewardShouldShowInItsInventorySlot()
        {
            await new Spec("A claimed reward should show in its inventory slot")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints)
                .AndAsync(PlayingMinigame)
                .And(GameRunsForSeconds_, 60)
                .AndAsync(Scoring_, 5000)
                .WhenAsync(SelectingGift_, 1)
                .Then(RewardSlotShouldBeShown)
                .And(ReceivedItemMessageShouldSay_, 2)
                .AndAsync(NothingShouldGoToTheParcelBoxAsync)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARewardAddedToAStackShouldNameItsOwnAmount()
        {
            await new Spec("A reward added to a stack should name its own amount")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints)
                .And(CharacterHolds_, (short)1269)
                .AndAsync(PlayingMinigame)
                .And(GameRunsForSeconds_, 60)
                .AndAsync(Scoring_, 5000)
                .WhenAsync(SelectingGift_, 1)
                .Then(ReceivedItemMessageShouldSay_, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARewardThatDoesNotFitShouldGoToTheParcelBox()
        {
            await new Spec("A reward that does not fit should go to the parcel box")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints)
                .AndAsync(PlayingMinigame)
                .And(GameRunsForSeconds_, 60)
                .AndAsync(Scoring_, 5000)
                .And(TheMainPocketIsFull)
                .WhenAsync(SelectingGift_, 1)
                .Then(RewardsShouldBeGranted_, 1)
                .AndAsync(TheRewardShouldGoToTheParcelBoxAsync)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARewardThatFitsNowhereCanBeTakenOnceThereIsRoom()
        {
            await new Spec("A reward that fits nowhere can be taken once there is room")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints_, 2000L)
                .AndAsync(PlayingMinigame)
                .And(GameRunsForSeconds_, 60)
                .AndAsync(Scoring_, 5000)
                .And(TheMainPocketIsFull)
                .And(TheParcelBoxHolds_, 0)
                .WhenAsync(SelectingGift_, 1)
                .Then(RewardsShouldBeGranted_, 0)
                .And(MinilandPointsShouldBe_, 2000L)
                .And(DurabilityShouldBe_, 1000)
                .WhenAsync(TheBagIsEmptiedAndGift_IsSelectedAsync, 1)
                .Then(RewardsShouldBeGranted_, 1)
                .And(CharacterShouldHold_Of_, 2, (short)1269)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGiftBatchThatFitsNowhereKeepsItsBoxes()
        {
            await new Spec("A gift batch that fits nowhere keeps its boxes")
                .Given(MinigameObjectExistsAndPlaced)
                .And(ObjectHasLevel1Boxes_, 200)
                .And(TheMainPocketIsFull)
                .And(TheParcelBoxHolds_, 0)
                .WhenAsync(OpeningGiftBatch)
                .Then(Level1BoxesShouldBe_, 200)
                .And(NoSpaceShouldBeSaid)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARewardStillArrivesWhenTheParcelBoxFillsAfterItIsDrawn()
        {
            await new Spec("A reward still arrives when the parcel box fills after it is drawn")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints)
                .AndAsync(PlayingMinigame)
                .And(GameRunsForSeconds_, 60)
                .AndAsync(Scoring_, 5000)
                .And(TheMainPocketIsFull)
                .And(TheParcelBoxFillsDuringTheDraw)
                .WhenAsync(SelectingGift_, 1)
                .ThenAsync(TheRewardShouldGoToTheParcelBoxAsync)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGiftBatchStillArrivesWhenTheParcelBoxFillsAfterItIsDrawn()
        {
            await new Spec("A gift batch still arrives when the parcel box fills after it is drawn")
                .Given(MinigameObjectExistsAndPlaced)
                .And(ObjectHasLevel1Boxes_, 1)
                .And(TheMainPocketIsFull)
                .And(TheParcelBoxFillsDuringTheDraw)
                .WhenAsync(OpeningGiftBatch)
                .Then(Level1BoxesShouldBe_, 0)
                .AndAsync(TheRewardShouldGoToTheParcelBoxAsync)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABatchWithRoomForOnlySomeOfItsKindsIsRefusedBeforeItIsDrawn()
        {
            PlaceMinigame(_session.Character.CharacterId, 1000, 3002);
            ObjectHasLevel1Boxes_(1);
            TheEtcPocketIsFullOf_(TenKinds[0]);
            TheParcelBoxHolds_(0);

            for (var attempt = 0; attempt < 50; attempt++)
            {
                await OpeningGiftBatch();
            }

            Level1BoxesShouldBe_(1);
        }

        [TestMethod]
        public async Task AFullBagSaysNothingWhenNoRewardIsOwed()
        {
            await new Spec("A full bag says nothing when no reward is owed")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints_, 2000L)
                .And(TheMainPocketIsFull)
                .And(TheParcelBoxHolds_, 0)
                .WhenAsync(SelectingGift_, 1)
                .Then(NoSpaceShouldNotBeSaid)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(254, false)]
        [DataRow(255, true)]
        public async Task AStackOfBoxesThatTakesNoMoreShowsInTheEarnings(int boxes, bool isFull)
        {
            MinigameObjectExistsAndPlaced();
            SetBoxes(3, (byte)boxes);

            await Send_(MinigamePacketType.ShowGifts, null);

            Assert.AreEqual(isFull, _session.LastPackets.OfType<MloPmgPacket>().Single().IsFull);
        }

        [TestMethod]
        public async Task AVisitorRewardKeepsAFullStackOfBoxes()
        {
            await new Spec("A visitor's reward on an object holding the most boxes a stack can count keeps them all")
                .Given(MinigameObjectOfAnotherPlayerExistsAndPlaced)
                .And(ObjectHasLevel1Boxes_, (int)byte.MaxValue)
                .And(PlayerIsVisitingThatMiniland)
                .And(MinilandHasPoints)
                .AndAsync(PlayingMinigame)
                .And(GameRunsForSeconds_, 60)
                .AndAsync(Scoring_, 2000)
                .WhenAsync(SelectingGift_, 0)
                .Then(Level1BoxesShouldBe_, (int)byte.MaxValue)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClaimingARewardWearsTheObjectByItsLevel()
        {
            await new Spec("Claiming a reward wears the object by its level")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints)
                .AndAsync(PlayingMinigame)
                .And(GameRunsForSeconds_, 60)
                .AndAsync(Scoring_, 5000)
                .WhenAsync(SelectingGift_, 1)
                .Then(DurabilityShouldBe_, 985)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClaimingARewardWithoutEnoughPointsIsRefused()
        {
            await new Spec("Claiming a reward without enough points is refused")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandHasPoints)
                .AndAsync(PlayingMinigame)
                .And(GameRunsForSeconds_, 60)
                .AndAsync(Scoring_, 5000)
                .And(MinilandHasPoints_, 50L)
                .WhenAsync(SelectingGift_, 1)
                .Then(RewardsShouldBeGranted_, 0)
                .And(MinilandPointsShouldBe_, 50L)
                .And(DurabilityShouldBe_, 1000)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFreshOwnerEarnsARewardFromTheDailyAllowance()
        {
            await new Spec("A fresh owner earns a reward from the daily allowance")
                .Given(MinigameObjectExistsAndPlaced)
                .And(MinilandPointsWereNeverGranted)
                .AndAsync(OwnerLogsIn)
                .AndAsync(PlayingMinigame)
                .And(GameRunsForSeconds_, 60)
                .AndAsync(Scoring_, 5000)
                .WhenAsync(SelectingGift_, 1)
                .Then(RewardsShouldBeGranted_, 1)
                .And(MinilandPointsShouldBe_, 1900L)
                .ExecuteAsync();
        }

        private void WornEquipmentReducesProductionPointConsumptionBy_(int percent) =>
            _equipment.Setup(s => s.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None with
            {
                BCards = [new BCardDto { Type = BCardType.CardType.DamageToRaceAndProduction, SubType = 51, FirstData = percent }],
            });

        private void NoConfirmationQuestionShouldBeAsked() =>
            Assert.IsFalse(_session.LastPackets.OfType<QnaiPacket>().Any());

        private void MinilandHasPoints_(long points) =>
            _minilandProvider.GetMiniland(_session.Character.CharacterId).MinilandPoint = points;

        private void MinilandPointsWereNeverGranted()
        {
            var miniland = _minilandProvider.GetMiniland(_session.Character.CharacterId);
            miniland.MinilandPoint = 0;
            miniland.MinilandPointRefreshedAt = null;
        }

        private Task OwnerLogsIn() =>
            new CharacterInitializationService(_minilandProvider, World.MapInstanceGeneratorService, World.Clock, minilandPoints: new MinilandPointService())
                .InitializeAsync(_session.Character);

        private void MinilandPointsShouldBe_(long points) =>
            Assert.AreEqual(points, _minilandProvider.GetMiniland(_session.Character.CharacterId).MinilandPoint);

        private void ThePointsShownShouldBe_(long points) =>
            Assert.AreEqual(points, _session.LastPackets.OfType<MinilandPointPacket>().Single().MinilandPoint);

        private void GameRunsForSeconds_(int seconds) => World.Clock.Advance(Duration.FromSeconds(seconds));

        private void CharacterHasGold_(long gold) => _session.Character.Gold = gold;

        private void ObjectHasLevel1Boxes_(int amount) => _mapObject.Level1BoxAmount = (byte)amount;

        private void PlayerIsVisitingThatMiniland()
        {
            var visited = World.GetBaseMap(1);
            visited.MapDesignObjects.TryAdd(_minilandObject.Id, _mapObject);
            _session.Character.MapInstance = visited;
        }

        private Task Send_(MinigamePacketType type, int? point) =>
            _minigames.AnswerAsync(_session, new MinigamePacket
            {
                Type = type,
                Id = 0,
                MinigameVNum = 3000,
                Point = point
            });

        private Task SelectingGift_(int tier) => Send_(MinigamePacketType.SelectGift, tier);

        private Task Refilling_(int gold) => Send_(MinigamePacketType.Refill, gold);

        private Task OpeningGiftBatch() => Send_(MinigamePacketType.OpenGiftBatch, 0);

        private void ReceivedItemMessageShouldSay_(int amount) =>
            Assert.AreEqual(amount.ToString(), _session.LastPackets.OfType<SayiPacket>()
                .Single(p => p.Message == Game18NConstString.ReceivedThisItem).Game18NArguments[1]?.ToString());

        private void GoldShouldBe_(long gold) => Assert.AreEqual(gold, _session.Character.Gold);

        private void NoBoxShouldBeEarned() => Assert.IsFalse(_session.LastPackets.OfType<MloLvPacket>().Any());

        private void RewardsShouldBeGranted_(int count) =>
            Assert.AreEqual(count, _session.LastPackets.OfType<MloRwPacket>().Count());

        private void TheWornArmourRaisesRewardsBy_(int percent) =>
            _equipment.Setup(s => s.Resolve(It.IsAny<IAliveEntity>()))
                .Returns(EquipmentStats.None with { MinigameRewardPercent = percent });

        private void TheRewardShownShouldBe_(short amount) =>
            Assert.AreEqual(amount, _session.LastPackets.OfType<MloRwPacket>().Single().Amount);

        private void RewardSlotShouldBeShown() =>
            Assert.IsTrue(_session.LastPackets.OfType<IvnPacket>()
                .Any(p => p.IvnSubPackets?.Any(s => s?.VNum == 1269) == true));

        private async Task NothingShouldGoToTheParcelBoxAsync() => Assert.AreEqual(0, (await World.MailDao.LoadAllAsync()).Count);

        private async Task TheRewardShouldGoToTheParcelBoxAsync()
        {
            var characterId = _session.Character.CharacterId;
            var mail = (await World.MailDao.LoadAllAsync()).Single(m => m.ReceiverId == characterId);
            Assert.IsTrue(await IsStoredAsync(mail.ItemInstanceId, 1269, 2));
        }

        private async Task<bool> IsStoredAsync(Guid? itemInstanceId, short vnum, short amount) =>
            (await World.ItemInstanceDao.Where(i => i.Id == itemInstanceId).ToListAsync()).SingleOrDefault() is { } item
            && item.ItemVNum == vnum && item.Amount == amount;

        private void TheMainPocketIsFull()
        {
            for (short slot = 0; slot < World.WorldConfiguration.Value.BackpackSize; slot++)
            {
                World.InventoryService.AddItemToPocket(_session.Character,
                    InventoryItemInstance.Create(_itemProvider.Create(1271, 1), _session.Character.CharacterId),
                    NoscorePocketType.Main, slot);
            }
        }

        private void TheEtcPocketIsFullOf_(short vnum)
        {
            World.WorldConfiguration.Value.EtcAdditionalSlots = 0;
            for (short slot = 0; slot < World.WorldConfiguration.Value.BackpackSize; slot++)
            {
                World.InventoryService.AddItemToPocket(_session.Character,
                    InventoryItemInstance.Create(_itemProvider.Create(vnum, 1), _session.Character.CharacterId),
                    NoscorePocketType.Etc, slot);
            }
        }

        private void TheParcelBoxHolds_(int parcels) => World.WorldConfiguration.Value.ParcelBoxSize = (byte)parcels;

        private void TheParcelBoxFillsDuringTheDraw()
        {
            var real = MinigameRewards;
            var rewards = new Mock<IMinigameRewardService>();
            rewards.Setup(r => r.GetRewards(It.IsAny<short>(), It.IsAny<byte>())).Returns(real.GetRewards);
            rewards.Setup(r => r.DrawReward(It.IsAny<short>(), It.IsAny<byte>()))
                .Callback(() => TheParcelBoxHolds_(0))
                .Returns(real.DrawReward);
            UseRewards(rewards.Object);
        }

        private Task TheBagIsEmptiedAndGift_IsSelectedAsync(int tier)
        {
            _session.Character.Inventory.Clear();
            return SelectingGift_(tier);
        }

        private void NoSpaceShouldBeSaid() =>
            Assert.AreEqual(Game18NConstString.NoSpaceForQuestReward, _session.LastPackets.OfType<InfoiPacket>().Single().Message);

        private void NoSpaceShouldNotBeSaid() => Assert.IsFalse(_session.LastPackets.OfType<InfoiPacket>().Any());

        private void Level1BoxesShouldBe_(int amount) => Assert.AreEqual(amount, _mapObject.Level1BoxAmount);

        private void CharacterHolds_(short vnum) =>
            World.InventoryService.AddItemToPocket(_session.Character,
                InventoryItemInstance.Create(_itemProvider.Create(vnum, 1), _session.Character.CharacterId));

        private Task UsingACoupon() =>
            _minigames.AnswerAsync(_session, new MinigamePacket
            {
                Type = MinigamePacketType.UseCoupon,
                Id = 0,
                MinigameVNum = 3000
            });

        private void DurabilityShouldBe_(int expected) =>
            Assert.AreEqual(expected, _minilandObject.ItemInstance.DurabilityPoint);

        private void CharacterShouldHold_Of_(int expected, short vnum) =>
            Assert.AreEqual(expected, _session.Character.Inventory.CountItem(vnum));

        private void NoCouponsMessageShouldBeSent() =>
            Assert.IsTrue(_session.LastPackets.OfType<InfoiPacket>().Any(p => p.Message == Game18NConstString.NoCoupons));

        private void CouponRefusedMessageShouldBeSent() =>
            Assert.IsTrue(_session.LastPackets.OfType<InfoiPacket>().Any(p => p.Message == Game18NConstString.CanNotUseCouponNow));

        private void MinigameObjectExistsAndPlacedWithDurability_(int durability) => PlaceMinigame(_session.Character.CharacterId, durability);

        private void TheMinigameNeedsLevelFortyAndGreenExpert()
        {
            MinigameObjectExistsAndPlaced();
            var item = _minilandObject.ItemInstance.Item;
            item.LevelMinimum = 40;
            item.ReputationMinimum = (byte)ReputationType.GreenExpert;
        }

        private void ThePlayerHasLevel_AndReputation_(int level, long reputation)
        {
            _session.Character.Level = (byte)level;
            _session.Character.Reputation = reputation;
        }

        private void TheOnlyAnswerIs_With_(Game18NConstString message, int needed) =>
            PacketAssert.AreEqual(_session.Character.GenerateSayi(SayColorType.Red, message, 4, needed),
                _session.LastPackets.Single());

        private void MinigameObjectExistsAndPlaced() => PlaceMinigame(_session.Character.CharacterId, 1000);

        private void MinigameObjectExistsAndPlacedWithZeroDurability() => PlaceMinigame(_session.Character.CharacterId, 0);

        private void MinigameObjectOfAnotherPlayerExistsAndPlaced() => PlaceMinigame(_session.Character.CharacterId + 1, 1000);

        private void PlaceMinigame(long ownerId, int durability, short vnum = 3000)
        {
            var item = _itemProvider.Create(vnum, 1);
            item.DurabilityPoint = durability;
            _minilandObject = InventoryItemInstance.Create(item, ownerId);
            _minilandObject.Type = NoscorePocketType.Miniland;
            _minilandObject.Slot = 0;
            if (ownerId == _session.Character.CharacterId)
            {
                _session.Character.Inventory[_minilandObject.Id] = _minilandObject;
            }

            _mapObject = new MapDesignObject
            {
                MinilandObjectId = Guid.NewGuid(),
                MapX = 5,
                MapY = 5,
                Slot = 0
            };
            _minilandProvider.AddMinilandObject(_mapObject, _session.Character.CharacterId, _minilandObject);
        }

        private void WarehouseObjectExistsAndPlaced()
        {
            var item = _itemProvider.Create(3001, 1);
            _minilandObject = InventoryItemInstance.Create(item, _session.Character.CharacterId);
            _minilandObject.Type = NoscorePocketType.Miniland;
            _minilandObject.Slot = 0;
            _session.Character.Inventory[_minilandObject.Id] = _minilandObject;

            var mapObject = new MapDesignObject
            {
                MinilandObjectId = Guid.NewGuid(),
                MapX = 5,
                MapY = 5,
                Slot = 0
            };
            _minilandProvider.AddMinilandObject(mapObject, _session.Character.CharacterId, _minilandObject);
        }

        private void MinilandHasPoints() =>
            _minilandProvider.GetMiniland(_session.Character.CharacterId).MinilandPoint = 2000;

        private void MinilandHasZeroPoints()
        {
            var miniland = _minilandProvider.GetMiniland(_session.Character.CharacterId);
            miniland.MinilandPoint = 0;
        }

        private async Task PlayingMinigameWithoutObject()
        {
            var minigamePacket = new MinigamePacket
            {
                Type = MinigamePacketType.Play,
                Id = 99,
                MinigameVNum = 3000
            };
            await _minigames.AnswerAsync(_session, minigamePacket);
        }

        private async Task PlayingMinigameOnWarehouse()
        {
            var minigamePacket = new MinigamePacket
            {
                Type = MinigamePacketType.Play,
                Id = 0,
                MinigameVNum = 3001
            };
            await _minigames.AnswerAsync(_session, minigamePacket);
        }

        private async Task PlayingMinigame()
        {
            var minigamePacket = new MinigamePacket
            {
                Type = MinigamePacketType.Play,
                Id = 0,
                MinigameVNum = 3000
            };
            await _minigames.AnswerAsync(_session, minigamePacket);
        }

        private async Task ConfirmingTheQuestion()
        {
            await PlayingMinigame();
            var question = _session.LastPackets.OfType<QnaiPacket>().Single();
            _session.LastPackets.Clear();
            await _minigames.AnswerAsync(_session, (MinigamePacket)question.YesPacket.NotNull());
        }

        private async Task ShowingManagement()
        {
            var minigamePacket = new MinigamePacket
            {
                Type = MinigamePacketType.ShowManagement,
                Id = 0,
                MinigameVNum = 3000
            };
            await _minigames.AnswerAsync(_session, minigamePacket);
        }

        private async Task ShowingGifts()
        {
            var minigamePacket = new MinigamePacket
            {
                Type = MinigamePacketType.ShowGifts,
                Id = 0,
                MinigameVNum = 3000
            };
            await _minigames.AnswerAsync(_session, minigamePacket);
        }

        private Task Scoring_(int score) =>
            _minigames.AnswerAsync(_session, new MinigamePacket
            {
                Type = MinigamePacketType.ShowBoxLevels,
                Id = 0,
                MinigameVNum = 3000,
                Point = score
            });

        private void TheStartedMinigameShouldBe_(MinigameType expected) =>
            Assert.AreEqual((short)expected, _session.LastPackets.OfType<MloStPacket>().Single().Game);

        private void TheEarnedBoxShouldBe_(int expected) =>
            Assert.AreEqual(expected, _session.LastPackets.OfType<MloLvPacket>().Single().Level);

        private void NothingShouldHappen()
        {
            Assert.AreEqual(0, _session.LastPackets.Count);
        }

        private void ShouldReceiveNotEnoughProductionPointsMessage() =>
            Assert.AreEqual(Game18NConstString.NotEnoughProductionPoints,
                _session.LastPackets.OfType<MsgiPacket>().LastOrDefault()?.Message);

        private void ShouldReceiveRestoreDurabilityMessage()
        {
            var lastPacket = (SayiPacket?)_session.LastPackets.FirstOrDefault(s => s is SayiPacket);
            Assert.IsNotNull(lastPacket);
            Assert.AreEqual(Game18NConstString.NeedToRestoreDurability, lastPacket.Message);
        }

        private void ShouldReceiveConfirmationQuestion()
        {
            var lastPacket = (QnaiPacket?)_session.LastPackets.FirstOrDefault(s => s is QnaiPacket);
            Assert.IsNotNull(lastPacket);
            Assert.AreEqual(Game18NConstString.NotEnoughProductionPointsAskStart, lastPacket.Question);
            var yes = (MinigamePacket)lastPacket.YesPacket.NotNull();
            Assert.AreEqual(0, yes.Id);
            Assert.AreEqual(3000, yes.MinigameVNum);
            Assert.AreEqual(1, yes.Point);
            Assert.IsFalse(_session.LastPackets.OfType<MloStPacket>().Any());
        }

        private void ShouldReceiveManagementPacket()
        {
            var lastPacket = (MloMgPacket?)_session.LastPackets.FirstOrDefault(s => s is MloMgPacket);
            Assert.IsNotNull(lastPacket);
        }

        private void ShouldReceiveGiftsPacket()
        {
            var lastPacket = (MloPmgPacket?)_session.LastPackets.FirstOrDefault(s => s is MloPmgPacket);
            Assert.IsNotNull(lastPacket);
            CollectionAssert.AreEqual(new short[] { 392, 393 },
                lastPacket.MloPmgSubPackets.NotNull().Take(2).Select(box => box.NotNull().BoxVNum).ToArray());
        }
    }
}
