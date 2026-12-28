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
using NosCore.Algorithm.ExperienceService;
using NosCore.Algorithm.HeroExperienceService;
using NosCore.Algorithm.JobExperienceService;
using NosCore.Data.Enumerations;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Mapping;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MailService;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.QuestService.Rewards;
using NosCore.GameObject.Services.ShellOptionService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.QuestService
{
    [TestClass]
    public class QuestRewardServiceTests
    {
        private const short QuestId = 100;
        private TestWorld World;
        private ClientSession Session;
        private Mock<IExperienceProgressionService> Experience;
        private Mock<IParcelPostService> Parcels;
        private PlayerComponentBundle Character;
        private readonly List<QuestRewardDto> Rewards = new();
        private readonly List<QuestQuestRewardDto> Links = new();
        private readonly List<NpcMonsterDto> Monsters = new();
        private readonly CharacterQuest Tracked = new()
        {
            QuestId = QuestId,
            Quest = new Quest { QuestId = QuestId, QuestType = QuestType.Dialog1, QuestObjectives = [] },
        };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.WorldConfiguration.Value.MaxGoldAmount = 1_000_000_000;
            Session = await World.CreateSessionAsync();
            Character = Session.Character;
            Experience = World.Freeze<Mock<IExperienceProgressionService>>();
            Parcels = World.Freeze<Mock<IParcelPostService>>();
            World.Inject(Rewards);
            World.Inject(Links);
            World.Inject(Monsters);
        }

        private void Hunt(short vnum, byte level, int xp, int jobXp, int kills)
        {
            Monsters.Add(new NpcMonsterDto { NpcMonsterVNum = vnum, Level = level, Xp = xp, JobXp = jobXp });
            var objective = new QuestObjectiveDto { QuestObjectiveId = System.Guid.NewGuid(), QuestId = QuestId, FirstData = vnum, SecondData = kills };
            Tracked.Quest.QuestType = QuestType.Hunt;
            Tracked.Quest.QuestObjectives.Add(objective);
            Tracked.ObjectiveProgress[objective.QuestObjectiveId] = kills;
        }

        private void Prize(QuestRewardDto reward)
        {
            reward.QuestRewardId = (short)(Rewards.Count + 1);
            Rewards.Add(reward);
            Links.Add(new QuestQuestRewardDto { Id = System.Guid.NewGuid(), QuestId = QuestId, QuestRewardId = reward.QuestRewardId, Position = (byte)Links.Count });
        }

        private void TheBagIsFull()
        {
            for (short slot = 0; slot < World.WorldConfiguration.Value.BackpackSize; slot++)
            {
                World.InventoryService.AddItemToPocket(Character, InventoryItemInstance.Create(
                    World.GenerateItemProvider().Create(1013, 999), Character.CharacterId), NoscorePocketType.Main, slot);
            }
        }

        private Task<bool> GiveAsync() => World.Create<QuestRewardService>().GiveAsync(Character, Tracked);

        private QrPacket Window => Session.LastPackets.OfType<QrPacket>().Single();

        [TestMethod]
        public void EveryRewardTypeButNoneHasExactlyOneClass()
        {
            var types = World.Create<IEnumerable<IQuestReward>>().Select(r => r.Type).ToList();

            CollectionAssert.AreEquivalent(System.Enum.GetValues<QuestRewardType>().Where(t => t != QuestRewardType.None).ToList(), types);
        }

        [TestMethod]
        public void AQuestWhosePrizeIsOnlyNotRepeatableHasNoRewards()
        {
            Prize(new QuestRewardDto { RewardType = QuestRewardType.NotRepeatable });

            Assert.IsFalse(World.Create<QuestRewardService>().HasRewards(QuestId));
        }

        [TestMethod]
        public void AQuestWithGoldBesidesNotRepeatableHasRewards()
        {
            Prize(new QuestRewardDto { RewardType = QuestRewardType.NotRepeatable });
            Prize(new QuestRewardDto { RewardType = QuestRewardType.Gold, Amount = 100 });

            Assert.IsTrue(World.Create<QuestRewardService>().HasRewards(QuestId));
        }

        [TestMethod]
        public async Task GoldIsAddedAndPrintedInTheWindow()
        {
            Character.Gold = 100;
            Prize(new QuestRewardDto { RewardType = QuestRewardType.Gold, Amount = 2500 });

            await GiveAsync();

            Assert.AreEqual(2600, Character.Gold);
            Assert.AreEqual(QuestRewardType.Gold, Window.Reward1Type);
            Assert.AreEqual(2500, Window.Reward1Amount);
            Assert.AreEqual(QuestId, Window.QuestId);
        }

        [TestMethod]
        public async Task TheWindowShowsOnlyTheIconOfAnExperienceLevelOrReputationReward()
        {
            Character.Level = 10;
            Prize(new QuestRewardDto { RewardType = QuestRewardType.Experience, Data = 26, Amount = 37 });
            Prize(new QuestRewardDto { RewardType = QuestRewardType.JobExperience, Data = 16, Amount = 30 });
            Prize(new QuestRewardDto { RewardType = QuestRewardType.Reputation, Amount = 50 });
            Prize(new QuestRewardDto { RewardType = QuestRewardType.LevelAndJobLevel, Data = 27, SecondData = 12 });

            await GiveAsync();

            PacketAssert.AreEqual(new QrPacket
            {
                Reward1Type = QuestRewardType.Experience,
                Reward2Type = QuestRewardType.JobExperience,
                Reward3Type = QuestRewardType.Reputation,
                Reward4Type = QuestRewardType.LevelAndJobLevel,
                QuestId = QuestId,
            }, Window);
        }

        [TestMethod]
        public async Task TheWindowKeepsTheQuestsOrderWhateverOrderTheRowsAreReadIn()
        {
            Prize(new QuestRewardDto { RewardType = QuestRewardType.Reputation, Amount = 50 });
            Prize(new QuestRewardDto { RewardType = QuestRewardType.Gold, Amount = 100 });
            Links.Reverse();

            await GiveAsync();

            Assert.AreEqual((QuestRewardType.Reputation, QuestRewardType.Gold), (Window.Reward1Type, Window.Reward2Type));
        }

        [TestMethod]
        public async Task ExperienceIsAPercentOfTheNamedLevel()
        {
            Prize(new QuestRewardDto { RewardType = QuestRewardType.Experience, Data = 20, Amount = 35 });

            await GiveAsync();

            var expected = World.Create<ExperienceService>().GetExperience(20) / 100 * 35;
            Experience.Verify(e => e.AddExperienceAsync(Character, expected, 0, 0, 0, 0));
        }

        [TestMethod]
        public async Task ANegativeLevelIsStillThatLevelsBar()
        {
            Character.Level = 83;
            Prize(new QuestRewardDto { RewardType = QuestRewardType.Experience, Data = -80, Amount = 4 });

            await GiveAsync();

            var expected = World.Create<ExperienceService>().GetExperience(80) / 100 * 4;
            Experience.Verify(e => e.AddExperienceAsync(Character, expected, 0, 0, 0, 0));
        }

        [TestMethod]
        public async Task ANegativeJobLevelIsStillThatLevelsBar()
        {
            Character.JobLevel = 83;
            Prize(new QuestRewardDto { RewardType = QuestRewardType.JobExperience, Data = -80, Amount = 4 });

            await GiveAsync();

            var expected = World.Create<JobExperienceService>().GetJobExperience(Character.Class, 80) / 100 * 4;
            Experience.Verify(e => e.AddExperienceAsync(Character, 0, expected, 0, 0, 0));
        }

        [TestMethod]
        public async Task ANegativeChampionLevelIsStillThatLevelsBar()
        {
            Character.HeroLevel = 12;
            Prize(new QuestRewardDto { RewardType = QuestRewardType.HeroExperience, Data = -60, Amount = 2 });

            await GiveAsync();

            var expected = World.Create<HeroExperienceService>().GetHeroExperience(60) / 100 * 2;
            Experience.Verify(e => e.AddExperienceAsync(Character, 0, 0, expected, 0, 0));
        }

        [TestMethod]
        public async Task SomeoneWithoutAChampionLevelGetsNoChampionExperience()
        {
            Character.HeroLevel = 0;
            Prize(new QuestRewardDto { RewardType = QuestRewardType.HeroExperience, Data = -60, Amount = 2 });

            await GiveAsync();

            Experience.VerifyNoOtherCalls();
        }

        [TestMethod]
        [DataRow(27, 85, 723520)]
        [DataRow(30, 19, 223345)]
        public async Task AShareOfALevelCountsWholeHundredths(int level, int percent, int expected)
        {
            Prize(new QuestRewardDto { RewardType = QuestRewardType.Experience, Data = (short)level, Amount = percent });

            await GiveAsync();

            Experience.Verify(e => e.AddExperienceAsync(Character, expected, 0, 0, 0, 0));
        }

        [TestMethod]
        public async Task JobExperienceWithoutALevelIsAFlatAmount()
        {
            Prize(new QuestRewardDto { RewardType = QuestRewardType.JobExperience, Amount = 800 });

            await GiveAsync();

            Experience.Verify(e => e.AddExperienceAsync(Character, 0, 800, 0, 0, 0));
        }

        [TestMethod]
        public async Task JobExperienceWithALevelIsAPercentOfThatJobLevel()
        {
            Prize(new QuestRewardDto { RewardType = QuestRewardType.JobExperience, Data = 7, Amount = 20 });

            await GiveAsync();

            var expected = World.Create<JobExperienceService>().GetJobExperience(Character.Class, 7) / 100 * 20;
            Experience.Verify(e => e.AddExperienceAsync(Character, 0, expected, 0, 0, 0));
        }

        [TestMethod]
        public async Task ReputationIsAdded()
        {
            Character.Reputation = 1000;
            Prize(new QuestRewardDto { RewardType = QuestRewardType.Reputation, Amount = 500 });

            await GiveAsync();

            Assert.AreEqual(1500, Character.Reputation);
        }

        [TestMethod]
        public async Task OneOfTheListedItemsIsGivenInTheListedAmount()
        {
            Prize(new QuestRewardDto { RewardType = QuestRewardType.EtcMainItem, Data = 1012, SecondData = 1013, Amount = 3 });

            await GiveAsync();

            var given = Window.Reward1Data;
            CollectionAssert.Contains(new[] { 1012, 1013 }, given);
            Assert.AreEqual(3, Character.Inventory.CountItem((short)given));
            Assert.AreEqual(3, Window.Reward1Amount);
        }

        [TestMethod]
        [DataRow(QuestRewardType.EtcMainItem)]
        [DataRow(QuestRewardType.ClassItem)]
        public async Task AMissingPrizeLeavesTheWholeQuestUnpaidUntilTheListIsCorrected(QuestRewardType type)
        {
            Tracked.ObjectivesCompletedOn = World.Clock.GetCurrentInstant();
            Character.Quests.TryAdd(System.Guid.NewGuid(), Tracked);
            Prize(new QuestRewardDto { RewardType = QuestRewardType.Reputation, Amount = 500 });
            var reward = new QuestRewardDto { RewardType = type, Data = 1012, SecondData = short.MaxValue, Amount = 1 };
            Prize(reward);
            World.Random.Setup(r => r.Next(0, 2)).Returns(0);
            World.Inject<IQuestRewardService>(World.Create<QuestRewardService>());
            var quests = World.Create<GameObject.Services.QuestService.QuestService>();
            var reputation = Character.Reputation;

            Assert.IsFalse(await quests.PayQuestAsync(Character, QuestId));
            Assert.IsNull(Tracked.CompletedOn);
            Assert.AreEqual(reputation, Character.Reputation);
            Assert.AreEqual(0, Character.Inventory.CountItem(1012));
            World.Random.Verify(r => r.Next(0, 2), Times.Never);
            Assert.IsTrue(Session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.SorryThisIsCurrentlyUnavailable));

            reward.SecondData = 1013;
            Assert.IsTrue(await quests.PayQuestAsync(Character, QuestId));
            Assert.IsTrue(await quests.PayQuestAsync(Character, QuestId));
            Assert.AreEqual(reputation + 500, Character.Reputation);
            Assert.AreEqual(1, Character.Inventory.CountItem(1012));
            World.Random.Verify(r => r.Next(0, 2), Times.Once);
        }

        [TestMethod]
        public async Task AnUnexpectedFailureBeforeTheDrawLeavesTheClaimOpenAndReachesTheCaller()
        {
            Tracked.ObjectivesCompletedOn = World.Clock.GetCurrentInstant();
            Character.Quests.TryAdd(System.Guid.NewGuid(), Tracked);
            TheBagIsFull();
            Parcels.Setup(p => p.CountAsync(Character.CharacterId)).ThrowsAsync(new System.InvalidOperationException());
            Prize(new QuestRewardDto { RewardType = QuestRewardType.EtcMainItem, Data = 1012, Amount = 1 });
            World.Inject<IQuestRewardService>(World.Create<QuestRewardService>());
            var quests = World.Create<GameObject.Services.QuestService.QuestService>();

            await Assert.ThrowsExactlyAsync<System.InvalidOperationException>(() => quests.PayQuestAsync(Character, QuestId));
            Assert.IsNull(Tracked.CompletedOn);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task AFailedParcelCountLeavesTheRewardForTheNextClaim(bool wrapped)
        {
            Tracked.ObjectivesCompletedOn = World.Clock.GetCurrentInstant();
            Character.Quests.TryAdd(System.Guid.NewGuid(), Tracked);
            TheBagIsFull();
            var timeout = new System.TimeoutException();
            Parcels.SetupSequence(p => p.CountAsync(Character.CharacterId))
                .ThrowsAsync(wrapped ? new Npgsql.NpgsqlException("Read timed out", timeout) : timeout).ReturnsAsync(0);
            Prize(new QuestRewardDto { RewardType = QuestRewardType.WearItem, Data = 1, SecondData = 1012, Amount = 1 });
            World.Random.Setup(r => r.Next(0, 2)).Returns(0);
            World.Inject<IQuestRewardService>(World.Create<QuestRewardService>());
            var quests = World.Create<GameObject.Services.QuestService.QuestService>();

            Assert.IsTrue(await quests.ClaimQuestAsync(Character, Tracked.Slot));
            Assert.IsNull(Tracked.CompletedOn);
            Assert.IsTrue(Session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.SorryThisIsCurrentlyUnavailable));
            World.Random.Verify(r => r.Next(0, 2), Times.Never);

            Assert.IsTrue(await quests.PayQuestAsync(Character, QuestId));
            Assert.IsTrue(await quests.PayQuestAsync(Character, QuestId));
            World.Random.Verify(r => r.Next(0, 2), Times.Once);
            Assert.AreEqual(1, Character.Inventory.CountItem(1));
        }

        [TestMethod]
        public async Task FreeingABagSlotLetsThePlayerClaimWhileParcelsAreStillUnavailable()
        {
            Tracked.ObjectivesCompletedOn = World.Clock.GetCurrentInstant();
            Character.Quests.TryAdd(System.Guid.NewGuid(), Tracked);
            TheBagIsFull();
            Parcels.Setup(p => p.CountAsync(Character.CharacterId)).ThrowsAsync(new System.TimeoutException());
            Prize(new QuestRewardDto { RewardType = QuestRewardType.WearItem, Data = 1, SecondData = 1012, Amount = 1 });
            World.Random.Setup(r => r.Next(0, 2)).Returns(1);
            World.Inject<IQuestRewardService>(World.Create<QuestRewardService>());
            var quests = World.Create<GameObject.Services.QuestService.QuestService>();

            Assert.IsFalse(await quests.PayQuestAsync(Character, QuestId));
            Assert.IsNull(Tracked.CompletedOn);
            World.Random.Verify(r => r.Next(0, 2), Times.Never);

            World.InventoryService.DeleteFromTypeAndSlot(Character, NoscorePocketType.Main, 0);
            Assert.IsTrue(await quests.PayQuestAsync(Character, QuestId));
            Assert.IsTrue(await quests.PayQuestAsync(Character, QuestId));

            Assert.IsNotNull(Tracked.CompletedOn);
            Parcels.Verify(p => p.CountAsync(Character.CharacterId), Times.Once);
            Parcels.Verify(p => p.SendAsync(Character, It.IsAny<IItemInstance>(), 1), Times.Never);
            World.Random.Verify(r => r.Next(0, 2), Times.Once);
            Assert.AreEqual(1, Character.Inventory.CountItem(1012));
            Assert.AreEqual(1012, Window.Reward1Data);
        }

        [TestMethod]
        [DataRow(true, false)]
        [DataRow(false, false)]
        [DataRow(true, true)]
        [DataRow(false, true)]
        public async Task LeavingDuringTheParcelCheckKeepsTheQuestUnpaid(bool room, bool backBeforeCount)
        {
            Tracked.ObjectivesCompletedOn = World.Clock.GetCurrentInstant();
            Character.Quests.TryAdd(System.Guid.NewGuid(), Tracked);
            TheBagIsFull();
            var count = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            Parcels.Setup(p => p.CountAsync(Character.CharacterId)).Returns(count.Task);
            Prize(new QuestRewardDto { RewardType = QuestRewardType.WearItem, Data = 1, SecondData = 1012, Amount = 1 });
            World.Random.Setup(r => r.Next(0, 2)).Returns(0);
            World.Inject<IQuestRewardService>(World.Create<QuestRewardService>());
            var quests = World.Create<GameObject.Services.QuestService.QuestService>();

            var claim = quests.PayQuestAsync(Character, QuestId);
            Assert.IsFalse(claim.IsCompleted);
            var duplicate = quests.PayQuestAsync(Character, QuestId);
            await quests.GiveUpQuestAsync(Character, Tracked.Slot);
            Assert.AreSame(Tracked, Character.Quests.Values.Single());
            Assert.IsTrue(await Session.Departure.StartAsync(System.TimeSpan.FromSeconds(1)));
            var saved = new CharacterQuest { Quest = Tracked.Quest };
            GameObjectMapper.CopyTo(Tracked, saved);
            var again = backBeforeCount ? await World.LogBackInAsync(Session) : null;
            count.SetResult(room ? 0 : World.WorldConfiguration.Value.ParcelBoxSize);

            Assert.IsNull(saved.CompletedOn);
            Assert.IsFalse(await claim);
            Assert.IsFalse(await duplicate);
            Parcels.Verify(p => p.CountAsync(Character.CharacterId), Times.Once);
            World.Random.Verify(r => r.Next(0, 2), Times.Never);
            Parcels.Verify(p => p.SendAsync(Character, It.IsAny<IItemInstance>(), 1), Times.Never);

            var next = (again ?? await World.LogBackInAsync(Session)).Character;
            next.Quests.TryAdd(System.Guid.NewGuid(), saved);
            Assert.IsTrue(await quests.PayQuestAsync(next, QuestId));
            Assert.IsTrue(await quests.PayQuestAsync(next, QuestId));
            Assert.IsNotNull(saved.CompletedOn);
            Assert.AreEqual(1, next.Inventory.CountItem(1));
            World.Random.Verify(r => r.Next(0, 2), Times.Once);
        }

        [TestMethod]
        public async Task NoItemIsDrawnUntilEveryPossiblePrizeFits()
        {
            var options = World.Freeze<Mock<IChampionOptionService>>();
            TheBagIsFull();
            Parcels.Setup(p => p.CountAsync(Character.CharacterId)).ReturnsAsync(World.WorldConfiguration.Value.ParcelBoxSize);
            Prize(new QuestRewardDto { RewardType = QuestRewardType.WearItem, Data = 1, SecondData = 1012, Amount = 1, Rarity = 2 });
            World.Random.Setup(r => r.Next(0, 2)).Returns(0);

            Assert.IsFalse(await GiveAsync());
            World.Random.Verify(r => r.Next(0, 2), Times.Never);
            World.Random.Verify(r => r.NextDouble(), Times.Never);
            options.Verify(o => o.RollFor(It.IsAny<WearableInstance>()), Times.Never);
            Assert.AreEqual(0, Character.Inventory.CountItem(1));

            Parcels.Setup(p => p.CountAsync(Character.CharacterId)).ReturnsAsync(World.WorldConfiguration.Value.ParcelBoxSize - 1);
            Assert.IsTrue(await GiveAsync());
            World.Random.Verify(r => r.Next(0, 2), Times.Once);
            options.Verify(o => o.RollFor(It.IsAny<WearableInstance>()), Times.Once);
            Assert.AreEqual(1, Character.Inventory.CountItem(1));
        }

        [TestMethod]
        public async Task TwoDrawsAndAFixedRewardShareTheAvailableParcels()
        {
            TheBagIsFull();
            Prize(new QuestRewardDto { RewardType = QuestRewardType.EtcMainItem, Data = 1012, Amount = 1 });
            Prize(new QuestRewardDto { RewardType = QuestRewardType.EtcMainItem, Data = 1, SecondData = 1012, Amount = 1 });
            Prize(new QuestRewardDto { RewardType = QuestRewardType.EtcMainItem, Data = 1, SecondData = 1013, Amount = 1 });
            Parcels.Setup(p => p.CountAsync(Character.CharacterId)).ReturnsAsync(World.WorldConfiguration.Value.ParcelBoxSize - 2);

            Assert.IsFalse(await GiveAsync());
            World.Random.Verify(r => r.Next(0, 2), Times.Never);
            Parcels.Verify(p => p.CountAsync(Character.CharacterId), Times.Once);

            World.Random.Setup(r => r.Next(0, 2)).Returns(1);
            Parcels.Setup(p => p.CountAsync(Character.CharacterId)).ReturnsAsync(World.WorldConfiguration.Value.ParcelBoxSize - 3);
            Assert.IsTrue(await GiveAsync());
            Parcels.Verify(p => p.CountAsync(Character.CharacterId), Times.Exactly(2));
            Parcels.Verify(p => p.SendAsync(Character, It.IsAny<IItemInstance>(), 1), Times.Exactly(3));
        }

        [TestMethod]
        public async Task ASlotTakenWhileCountingParcelsStopsTheDraw()
        {
            TheBagIsFull();
            var last = Character.Inventory.Values.First();
            Character.Inventory.DeleteById(last.ItemInstanceId);
            Prize(new QuestRewardDto { RewardType = QuestRewardType.EtcMainItem, Data = 1012, Amount = 1 });
            Prize(new QuestRewardDto { RewardType = QuestRewardType.EtcMainItem, Data = 1012, SecondData = 1013, Amount = 1 });
            Parcels.Setup(p => p.CountAsync(Character.CharacterId))
                .Callback(() => World.InventoryService.AddItemToPocket(Character, last))
                .ReturnsAsync(World.WorldConfiguration.Value.ParcelBoxSize - 1);

            Assert.IsFalse(await GiveAsync());

            World.Random.Verify(r => r.Next(0, 2), Times.Never);
            Assert.AreEqual(0, Character.Inventory.CountItem(1012));
            Parcels.Verify(p => p.SendAsync(Character, It.IsAny<IItemInstance>(), 1), Times.Never);
        }

        [TestMethod]
        public async Task AnItemThatDoesNotFitInTheBagIsSentAsAParcel()
        {
            TheBagIsFull();
            Prize(new QuestRewardDto { RewardType = QuestRewardType.EtcMainItem, Data = 1012, Amount = 1 });

            await GiveAsync();

            Parcels.Verify(p => p.SendAsync(Character, It.Is<IItemInstance>(i => i.ItemVNum == 1012), 1), Times.Once);
            Assert.AreEqual(0, Character.Inventory.CountItem(1012));
            Assert.AreEqual(QuestRewardType.EtcMainItem, Window.Reward1Type);
            Assert.AreEqual(1012, Window.Reward1Data);
        }

        [TestMethod]
        public async Task APrizeWithNoRoomAnywhereGivesNothingAtAll()
        {
            Character.Gold = 100;
            TheBagIsFull();
            Parcels.Setup(p => p.CountAsync(Character.CharacterId)).ReturnsAsync(World.WorldConfiguration.Value.ParcelBoxSize);
            Prize(new QuestRewardDto { RewardType = QuestRewardType.Gold, Amount = 2500 });
            Prize(new QuestRewardDto { RewardType = QuestRewardType.EtcMainItem, Data = 1012, Amount = 1 });

            Assert.IsFalse(await GiveAsync());

            Parcels.Verify(p => p.SendAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<IItemInstance>(), It.IsAny<short>()), Times.Never);
            Assert.AreEqual(100, Character.Gold);
            Assert.AreEqual(0, Character.Inventory.CountItem(1012));
            Assert.IsFalse(Session.LastPackets.OfType<QrPacket>().Any());
        }

        [TestMethod]
        public async Task AClassItemMatchesTheCharactersClass()
        {
            Character.Class = CharacterClassType.Archer;
            var catalog = World.Freeze<Mock<IItemCatalog>>();
            catalog.Setup(c => c.GetItem(1012)).Returns(new Item { VNum = 1012, Class = 1 << (byte)CharacterClassType.Swordsman });
            catalog.Setup(c => c.GetItem(1013)).Returns(new Item { VNum = 1013, Class = 1 << (byte)CharacterClassType.Archer });
            Prize(new QuestRewardDto { RewardType = QuestRewardType.ClassItem, Data = 1012, SecondData = 1013, Amount = 1 });

            await GiveAsync();

            Assert.AreEqual(1, Character.Inventory.CountItem(1013));
            Assert.AreEqual(0, Character.Inventory.CountItem(1012));
            Assert.AreEqual((QuestRewardType.WearItem, 1013, 1), (Window.Reward1Type, Window.Reward1Data, Window.Reward1Amount));
        }

        [TestMethod]
        public async Task ALevelRewardNeverLowersTheLevel()
        {
            Character.Level = 30;
            Prize(new QuestRewardDto { RewardType = QuestRewardType.Level, Data = 17 });

            await GiveAsync();

            Assert.AreEqual(30, Character.Level);
        }

        [TestMethod]
        public async Task ALevelRewardRaisesALowerLevel()
        {
            World.Inject<IExperienceProgressionService>(World.Create<ExperienceProgressionService>());
            Character.Level = 10;
            Prize(new QuestRewardDto { RewardType = QuestRewardType.LevelAndJobLevel, Data = 20, SecondData = 5 });

            await GiveAsync();

            Assert.AreEqual(20, Character.Level);
            Assert.AreEqual(5, Character.JobLevel);
        }

        [TestMethod]
        public async Task GoldPerMonsterIsWorthThatManyHuntedMonsters()
        {
            Character.Gold = 0;
            Hunt(24, 10, 0, 0, 8);
            Prize(new QuestRewardDto { RewardType = QuestRewardType.GoldPerMonster, Amount = 5 });

            await GiveAsync();

            Assert.IsTrue(Character.Gold is >= 5 * 40 and <= 5 * 120, $"{Character.Gold}");
            Assert.AreEqual((int)Character.Gold, Window.Reward1Amount);
        }

        [TestMethod]
        public async Task GoldPerMonsterWithoutAHuntUsesTheCharactersLevel()
        {
            Character.Gold = 0;
            Character.Level = 2;
            Prize(new QuestRewardDto { RewardType = QuestRewardType.GoldPerMonster, Amount = 10 });

            await GiveAsync();

            Assert.IsTrue(Character.Gold is >= 10 * 8 and <= 10 * 24, $"{Character.Gold}");
        }

        [TestMethod]
        public async Task GoldPerKillIsAPercentOfTheKilledMonstersGold()
        {
            Character.Gold = 0;
            Hunt(24, 10, 0, 0, 4);
            Prize(new QuestRewardDto { RewardType = QuestRewardType.GoldPerKill, Amount = 50 });

            await GiveAsync();

            Assert.IsTrue(Character.Gold is >= 4 * 40 / 2 and <= 4 * 120 / 2, $"{Character.Gold}");
        }

        [TestMethod]
        public async Task ExperiencePerMonsterIsTheHuntedMonstersExperienceTimesTheCount()
        {
            Hunt(24, 10, 150, 20, 8);
            Prize(new QuestRewardDto { RewardType = QuestRewardType.ExperiencePerMonster, Amount = 10 });

            await GiveAsync();

            Experience.Verify(e => e.AddExperienceAsync(Character, 1500, 0, 0, 0, 0));
        }

        [TestMethod]
        public async Task ExperiencePerMonsterWithoutAHuntPaysNothing()
        {
            Prize(new QuestRewardDto { RewardType = QuestRewardType.ExperiencePerMonster, Amount = 10 });

            await GiveAsync();

            Experience.Verify(e => e.AddExperienceAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int>()), Times.Never);
        }

        [TestMethod]
        public async Task ExperiencePerKillCountsEveryKillAtTheCharactersLevel()
        {
            Character.Level = 76;
            Hunt(24, 10, 150, 20, 4);
            Hunt(25, 12, 200, 30, 2);
            Prize(new QuestRewardDto { RewardType = QuestRewardType.ExperiencePerKill, Amount = 50 });
            Prize(new QuestRewardDto { RewardType = QuestRewardType.JobExperiencePerKill, Amount = 100 });

            await GiveAsync();

            Experience.Verify(e => e.AddExperienceAsync(Character, 6 * 76 * 60 / 2, 0, 0, 0, 0));
            Experience.Verify(e => e.AddExperienceAsync(Character, 0, 6 * 105, 0, 0, 0));
        }

        [TestMethod]
        public async Task EachRewardIsPrintedInTheChatAsItIsHandedOut()
        {
            Character.Gold = 0;
            Prize(new QuestRewardDto { RewardType = QuestRewardType.Gold, Amount = 2500 });
            Prize(new QuestRewardDto { RewardType = QuestRewardType.EtcMainItem, Data = 1012, Amount = 10 });
            Prize(new QuestRewardDto { RewardType = QuestRewardType.ExperiencePerKill, Amount = 50 });
            Prize(new QuestRewardDto { RewardType = QuestRewardType.Reputation, Amount = 30 });

            await GiveAsync();

            var lines = RewardLines();
            Assert.AreEqual(4, lines.Count);
            PacketAssert.AreEqual(Line(Game18NConstString.QuestRewardGold, 4, 2500L), lines[0]);
            PacketAssert.AreEqual(Line(Game18NConstString.QuestRewardItem, 2, "1012", 10L), lines[1]);
            PacketAssert.AreEqual(Line(Game18NConstString.QuestRewardExperience, 0), lines[2]);
            PacketAssert.AreEqual(Line(Game18NConstString.QuestRewardReputation, 4, 30L), lines[3]);
        }

        [TestMethod]
        public async Task ALevelRewardIsPrintedInTheChat()
        {
            Character.Level = 10;
            Prize(new QuestRewardDto { RewardType = QuestRewardType.Level, Data = 17 });

            await GiveAsync();

            PacketAssert.AreEqual(Line(Game18NConstString.QuestRewardLevelUp, 0), RewardLines().Single());
        }

        [TestMethod]
        public async Task ASpecialistCardSaysACardWasReceived()
        {
            Prize(new QuestRewardDto { RewardType = QuestRewardType.WearItem, Data = 912, Amount = 1 });

            await GiveAsync();

            Assert.AreEqual(1, Character.Inventory.CountItem(912));
            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = Character.CharacterId,
                Type = SayColorType.Red,
                Message = Game18NConstString.ReceivedSpecialistCard,
            }, Session.LastPackets.OfType<SayiPacket>().Single());
            Assert.AreEqual(QuestRewardType.WearItem, Window.Reward1Type);
            Assert.AreEqual(912, Window.Reward1Data);
        }

        [TestMethod]
        public async Task AWearableArrivesWithThePrizesRarity()
        {
            Prize(new QuestRewardDto { RewardType = QuestRewardType.WearItem, Data = 1, Amount = 1, Rarity = 2 });

            await GiveAsync();

            Assert.AreEqual(2, Character.Inventory.Values.Single(i => i.ItemInstance.ItemVNum == 1).ItemInstance.Rare);
        }

        [TestMethod]
        public async Task QuestGoldPrintsOnlyTheRewardLine()
        {
            Prize(new QuestRewardDto { RewardType = QuestRewardType.Gold, Amount = 2500 });

            await GiveAsync();

            Assert.IsFalse(Session.LastPackets.OfType<SayPacket>().Any());
        }

        private static readonly Game18NConstString[] RewardMessages =
        [
            Game18NConstString.QuestRewardGold, Game18NConstString.QuestRewardItem, Game18NConstString.QuestRewardExperience,
            Game18NConstString.QuestRewardReputation, Game18NConstString.QuestRewardLevelUp,
        ];

        private List<SayiPacket> RewardLines() =>
            Session.LastPackets.OfType<SayiPacket>().Where(p => RewardMessages.Contains(p.Message)).ToList();

        private SayiPacket Line(Game18NConstString message, byte argumentType, params object[] arguments)
        {
            var line = new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = Character.CharacterId,
                Type = SayColorType.Yellow,
                Message = message,
                ArgumentType = argumentType,
            };
            foreach (var argument in arguments)
            {
                line.Game18NArguments.Add(argument);
            }

            return line;
        }

        [TestMethod]
        public async Task AQuestWithoutPrizesOpensNoWindow()
        {
            await GiveAsync();

            Assert.IsFalse(Session.LastPackets.OfType<QrPacket>().Any());
        }
    }
}
