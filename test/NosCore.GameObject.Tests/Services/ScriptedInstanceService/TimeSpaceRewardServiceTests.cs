//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.TimeSpaces;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService
{
    [TestClass]
    public class TimeSpaceRewardServiceTests
    {
        private const short Bonus = 1013;
        private const short Special = 1015;
        private const short Drawn = 1012;
        private const short SoundFlower = 1087;
        private const long FamilyId = 7;

        private TestWorld World;
        private ClientSession _session;
        private ScriptedInstanceDefinition _definition;
        private ScriptedInstanceRun _run;
        private Mock<IScriptedInstanceService> _instances;
        private Mock<IFamilyContributionService> _families;
        private readonly List<short> _delivered = [];
        private Mock<ISoundFlowerService> _flowers;
        private bool _opened;
        private bool _chestShownBeforeTheFlower;

        private sealed class Script : InstanceScript
        {
            public bool? Wins { get; init; }

            public Script(ScriptedInstanceDefinition definition) => Definition = definition;

            public override void OnFirstEnter(IInstanceRun run)
            {
                if (Wins == true)
                {
                    run.Succeed();
                }
                else if (Wins == false)
                {
                    run.Fail();
                }
            }
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.WorldConfiguration.Value.MaxGoldAmount = 1_000_000;
            _session = await World.CreateSessionAsync();
            _definition = InstanceDefinitionBuilder.Named(1, "timespace", "timespace")
                .ForLevels(20, 99)
                .WithGold(500)
                .WithReputation(30)
                .WithFamilyExperience(200)
                .WithReward(Bonus, 2)
                .WithReward(SoundFlower, 1)
                .WithSpecialReward(Special, 1)
                .WithDraw(Drawn, 3)
                .Build();
            World.ItemList.Add(new ItemDto { Type = NoscorePocketType.Main, VNum = SoundFlower, Effect = ItemEffectType.SoundFlower });
            World.UseReal<IItemCatalog, ItemCatalog>();
            _instances = World.Freeze<Mock<IScriptedInstanceService>>();
            _families = World.Freeze<Mock<IFamilyContributionService>>();
            _flowers = World.Freeze<Mock<ISoundFlowerService>>();
            _flowers.Setup(f => f.OfferFlowerQuestAsync(It.IsAny<PlayerComponentBundle>()))
                .Callback(() => _chestShownBeforeTheFlower |= _session.LastPackets.OfType<RepayPacket>().Any())
                .Returns(Task.CompletedTask);
            World.UseReal<ITimeSpaceClearRewardService, TimeSpaceClearRewardService>();
            World.Inject(new Lazy<ITimeSpaceRewardService>(World.Create<TimeSpaceRewardService>));
            var delivery = World.Freeze<Mock<IItemDeliveryService>>();
            delivery.Setup(d => d.DeliverAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<IItemInstance>(),
                    It.IsAny<ItemOverflow>(), null))
                .Callback((PlayerComponentBundle _, IItemInstance item, ItemOverflow _, IPacket? _) => _delivered.Add(item.ItemVNum))
                .ReturnsAsync(DeliveryResult.Inventory);
        }

        [TestMethod]
        public async Task AWonTimeSpacePaysAsItEnds()
        {
            await new Spec("Winning a time-space pays its reputation and gold at once, with the mission reward line")
                .WhenAsync(TheTimeSpaceWasWon)
                .Then(ThePlayerShouldHave_Gold_Reputation, 500L, 30L)
                .And(TheReputationThenTheMissionRewardOf_GoldShouldBeAnnouncedBeforeTheScore, 500L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClearingATimeSpaceAgainPaysAFifthOfItsReputation()
        {
            await new Spec("A time-space the player has already cleared pays a fifth of its reputation")
                .Given(TheTimeSpaceWasClearedBefore)
                .WhenAsync(TheTimeSpaceWasWon)
                .Then(ThePlayerShouldHave_Gold_Reputation, 500L, 6L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClearingATimeSpaceAgainAtTooHighALevelPaysNoReputation()
        {
            await new Spec("A player whose level costs them points earns no reputation from a repeat clear")
                .Given(TheTimeSpaceWasClearedBefore)
                .And(ThePlayerIsLevel_, (byte)80)
                .WhenAsync(TheTimeSpaceWasWon)
                .Then(ThePlayerShouldHave_Gold_Reputation, 500L, 0L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheChestGivesItsItems()
        {
            await new Spec("Opening the chest of a won time-space gives its items and nothing more")
                .GivenAsync(TheTimeSpaceWasWon)
                .WhenAsync(ThePlayerOpensTheChest)
                .Then(TheChestShouldOpen)
                .And(ThePlayerShouldReceiveTheBonusSpecialAndDrawnItems)
                .And(TheChestShouldShowWhatWasWon)
                .And(ThePlayerShouldHave_Gold_Reputation, 500L, 30L)
                .And(NoGoldShouldComeWithTheChest)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASoundFlowerGoesToTheQuestWindowAndNotToTheBag()
        {
            await new Spec("The Sound Flower a stone lists waits in the quest window before the chest is shown, and the chest never holds it")
                .GivenAsync(TheTimeSpaceWasWon)
                .WhenAsync(ThePlayerOpensTheChest)
                .Then(TheEntranceListsTheSoundFlower)
                .And(NoSoundFlowerShouldBeGiven)
                .And(TheFlowerShouldBeOffered_TimesBeforeTheChest, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALoserModeWinOffersNoSoundFlower()
        {
            await new Spec("A time-space won in Loser Mode leaves no Sound Flower")
                .GivenAsync(TheTimeSpaceWasWonInLoserMode)
                .WhenAsync(ThePlayerOpensTheChest)
                .Then(TheFlowerShouldBeOffered_TimesBeforeTheChest, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATimeSpaceWithoutASoundFlowerOffersNone()
        {
            await new Spec("A time-space whose stone lists no Sound Flower leaves none")
                .Given(TheStoneListsNoSoundFlower)
                .AndAsync(TheTimeSpaceWasWon)
                .WhenAsync(ThePlayerOpensTheChest)
                .Then(TheFlowerShouldBeOffered_TimesBeforeTheChest, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUndrawnRewardIsHandedOverOnTheWayOut()
        {
            await new Spec("Winners have two minutes to draw their reward; one still undrawn is given as they are sent home")
                .GivenAsync(TheTimeSpaceWasWon)
                .WhenAsync(_SecondsPass, 119)
                .Then(TheChestShouldNotOpen)
                .AndAsync(_SecondsPass, 1)
                .Then(ThePlayerShouldReceiveTheBonusSpecialAndDrawnItems)
                .And(TheChestShouldShowWhatWasWon)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUndrawnRewardIsHandedOverToAPlayerWhoseConnectionDrops()
        {
            await new Spec("A player whose connection drops before they opened the chest of a won time-space still gets what it held")
                .GivenAsync(TheTimeSpaceWasWon)
                .WhenAsync(ThePlayersConnectionDrops)
                .Then(ThePlayerShouldReceiveTheBonusSpecialAndDrawnItems)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALoserModeWinGivesOnlyTheSpecialItem()
        {
            await new Spec("A time-space won in Loser Mode pays its special item and nothing else")
                .Given(ThePlayerIsInAFamily)
                .AndAsync(TheTimeSpaceWasWonInLoserMode)
                .WhenAsync(_SecondsPass, 120)
                .Then(ThePlayerShouldReceiveOnlyTheSpecialItem)
                .And(ThePlayerShouldHave_Gold_Reputation, 0L, 0L)
                .And(NoFamilyShouldEarnExperience)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ClearingATimeSpaceAgainGivesNoSpecialItem()
        {
            await new Spec("The special item comes with the first clear only; a repeat gives the bonus and drawn items")
                .Given(TheTimeSpaceWasClearedBefore)
                .AndAsync(TheTimeSpaceWasWon)
                .WhenAsync(ThePlayerOpensTheChest)
                .Then(ThePlayerShouldReceiveOnlyTheBonusAndDrawnItems)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFirstClearStillGivesItsSpecialItemOnceItIsRecorded()
        {
            await new Spec("The clear is recorded before the reward is drawn, and a first clear still gives its special item")
                .GivenAsync(TheTimeSpaceWasWon)
                .And(TheTimeSpaceWasClearedBefore)
                .WhenAsync(ThePlayerOpensTheChest)
                .Then(ThePlayerShouldReceiveTheBonusSpecialAndDrawnItems)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADrawnRewardIsNotGivenAgainOnTheWayOut()
        {
            await new Spec("A player who has drawn their reward gets nothing more as they are sent home")
                .GivenAsync(TheTimeSpaceWasWon)
                .AndAsync(ThePlayerOpensTheChest)
                .WhenAsync(_SecondsPass, 120)
                .Then(ThePlayerShouldReceiveTheBonusSpecialAndDrawnItems)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALostTimeSpaceGivesNothingOnTheWayOut()
        {
            await new Spec("Players sent home from a lost time-space get nothing of its reward")
                .GivenAsync(TheTimeSpaceWasLost)
                .WhenAsync(_SecondsPass, 120)
                .Then(TheChestShouldNotOpen)
                .ExecuteAsync();
        }

        // The full bag is not refused: the parcel arrives instead.
        [TestMethod]
        public async Task AFullBagStillShowsTheChestAndSendsTheItemsOn()
        {
            await new Spec("A player whose bag is full still opens the chest, sees what was won, and gets the items by parcel")
                .Given(TheBagIsFull)
                .AndAsync(TheTimeSpaceWasWon)
                .WhenAsync(ThePlayerOpensTheChest)
                .Then(TheChestShouldOpen)
                .And(ThePlayerShouldReceiveTheBonusSpecialAndDrawnItems)
                .And(TheChestShouldShowWhatWasWon)
                .And(NoRewardShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFullParcelBoxStillTakesTheSpecialItem()
        {
            await new Spec("When the bag and the parcel box are both full, the special item, given only once, is still posted and the chest shows it alone")
                .Given(TheBagAndTheParcelBoxAreFull)
                .AndAsync(TheTimeSpaceWasWon)
                .WhenAsync(ThePlayerOpensTheChest)
                .Then(TheChestShouldOpen)
                .And(TheChestShouldShowOnlyTheSpecialItem)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChestAskedForBeforeTheWinIsSettledStaysClosed()
        {
            await new Spec("A chest asked for between the win and its ending stays closed, and opens in full afterwards")
                .GivenAsync(TheTimeSpaceIsEntered)
                .And(TheTimeSpaceIsWonButNotYetEnded)
                .WhenAsync(ThePlayerOpensTheChest)
                .Then(TheChestShouldNotOpen)
                .AndAsync(_SecondsPass, 1)
                .AndAsync(ThePlayerOpensTheChest)
                .And(ThePlayerShouldReceiveTheBonusSpecialAndDrawnItems)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFamilyMemberEarnsTheFamilyItsExperience()
        {
            await new Spec("Winning a time-space gives the player's family its family experience")
                .Given(ThePlayerIsInAFamily)
                .WhenAsync(TheTimeSpaceWasWon)
                .Then(TheFamilyShouldEarn_Experience, 200)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWithoutAFamilyEarnsNoFamilyExperience()
        {
            await new Spec("A player in no family earns no family experience from a win")
                .WhenAsync(TheTimeSpaceWasWon)
                .Then(NoFamilyShouldEarnExperience)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheChestOpensOnce()
        {
            await new Spec("A second click on the chest gives nothing more")
                .GivenAsync(TheTimeSpaceWasWon)
                .AndAsync(ThePlayerOpensTheChest)
                .WhenAsync(ThePlayerOpensTheChest)
                .Then(TheChestShouldNotOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedTimeSpacePaysNothing()
        {
            await new Spec("A time-space that ended in failure pays nothing and has no chest")
                .GivenAsync(TheTimeSpaceWasLost)
                .WhenAsync(ThePlayerOpensTheChest)
                .Then(TheChestShouldNotOpen)
                .And(ThePlayerShouldHave_Gold_Reputation, 0L, 0L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NoChestOutsideATimeSpace()
        {
            await new Spec("A player who is in no time-space has no chest to open")
                .WhenAsync(ThePlayerOpensTheChest)
                .Then(TheChestShouldNotOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GoldStopsAtTheLimit()
        {
            await new Spec("A win's gold never takes the player past the gold limit")
                .Given(ThePlayerHolds_Gold, 999_800L)
                .WhenAsync(TheTimeSpaceWasWon)
                .Then(ThePlayerShouldHave_Gold_Reputation, 1_000_000L, 30L)
                .ExecuteAsync();
        }

        [TestMethod]
        public void TheEntrancePanelListsTheChest()
        {
            var rbr = new GameObject.Services.ScriptedInstanceService.ScriptedInstance { Logic = new Script(_definition) }.GenerateRbr();

            Assert.AreEqual(Drawn, rbr.DrawRewards?[0]?.ItemId);
            Assert.AreEqual((short?)3, rbr.DrawRewards?[0]?.Quantity);
            Assert.IsNull(rbr.DrawRewards?[1]?.ItemId);
            Assert.AreEqual(Special, rbr.SpecialRewards?[0]?.ItemId);
            Assert.AreEqual(Bonus, rbr.BonusRewards?[0]?.ItemId);
            Assert.AreEqual((short?)2, rbr.BonusRewards?[0]?.Quantity);
        }

        private async Task _SecondsPass(int seconds)
        {
            World.Clock.AdvanceSeconds(seconds);
            await _run.TickAsync();
        }

        private void TheTimeSpaceWasClearedBefore() => _session.Character.CompletedTimeSpaces = [_definition.Id];

        private void ThePlayerIsLevel_(byte level) => _session.Character.Level = level;

        private Task TheTimeSpaceWasWon() => EndAsync(wins: true);

        private Task TheTimeSpaceWasWonInLoserMode() => EndAsync(wins: true, inLoserMode: true);

        private Task TheTimeSpaceIsEntered() => EndAsync(wins: null);

        private void TheTimeSpaceIsWonButNotYetEnded() => _run.Succeed();

        private Task TheTimeSpaceWasLost() => EndAsync(wins: false);

        private async Task EndAsync(bool? wins, bool inLoserMode = false)
        {
            var room = World.CreateTimeSpaceRoom();
            var script = new Script(_definition) { Wins = wins };
            _run = World.CreateInstanceRun(
                World.CreateTimeSpaceRunHost(new GameObject.Services.ScriptedInstanceService.ScriptedInstance { ScriptedInstanceId = 1, MapId = 1, Logic = script }),
                script,
                new Dictionary<int, MapInstance> { [1] = room });
            _run.IsLoserMode = inLoserMode;
            GameObject.Services.MapChangeService.MapChangeService.MovePlayer(_session, _session.Character.MapInstance, room, null, null);
            World.SessionRegistry.UpdateCharacter(_session.Channel?.Id ?? string.Empty, _session.Character.CharacterId, room.MapInstanceId);
            _instances.Setup(s => s.GetRun(room.MapInstanceId)).Returns(_run);
            _session.LastPackets.Clear();
            await _run.StartAsync();
        }

        private void ThePlayerIsInAFamily()
        {
            _session.Character.Family = new Family { FamilyId = FamilyId };
        }

        private void TheFamilyShouldEarn_Experience(int experience)
        {
            var characterId = _session.Character.CharacterId;
            var name = _session.Character.Name;
            _families.Verify(f => f.ExperienceEarnedAsync(FamilyId, characterId, name, experience, false), Times.Once);
        }

        private void NoFamilyShouldEarnExperience()
        {
            _families.Verify(f => f.ExperienceEarnedAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<string>(),
                It.IsAny<int>(), It.IsAny<bool>()), Times.Never);
        }

        // The delivery service sends what does not fit to the parcel box and says it did not fit.
        private void TheBagIsFull() =>
            World.Freeze<Mock<IItemDeliveryService>>()
                .Setup(d => d.DeliverAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<IItemInstance>(),
                    It.IsAny<ItemOverflow>(), null))
                .Callback((PlayerComponentBundle _, IItemInstance item, ItemOverflow _, IPacket? _) => _delivered.Add(item.ItemVNum))
                .ReturnsAsync(DeliveryResult.ParcelBox);

        private void TheBagAndTheParcelBoxAreFull() =>
            World.Freeze<Mock<IItemDeliveryService>>()
                .Setup(d => d.DeliverAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<IItemInstance>(),
                    It.IsAny<ItemOverflow>(), null))
                .ReturnsAsync((PlayerComponentBundle _, IItemInstance _, ItemOverflow overflow, IPacket? _) =>
                    overflow == ItemOverflow.AlwaysParcel ? DeliveryResult.ParcelBox : DeliveryResult.Refused);

        private void TheChestShouldShowOnlyTheSpecialItem()
        {
            var repay = _session.LastPackets.OfType<RepayPacket>().Single();
            Assert.IsNull(repay.BonusRewards.Single().ItemId);
            Assert.AreEqual(Special, repay.SpecialRewards.Single().ItemId);
            Assert.IsNull(repay.DrawnReward.ItemId);
        }

        private void NoRewardShouldBeRefused() =>
            Assert.IsFalse(_session.LastPackets.OfType<NosCore.Packets.ServerPackets.UI.InfoiPacket>().Any());

        private void ThePlayerHolds_Gold(long gold)
        {
            _session.Character.Gold = gold;
        }

        private Task ThePlayersConnectionDrops() =>
            new TimeSpaceChestDisconnectHandler(World.Create<TimeSpaceRewardService>()).HandleDisconnectAsync(_session);

        private async Task ThePlayerOpensTheChest()
        {
            _session.LastPackets.Clear();
            _opened = await World.Create<TimeSpaceRewardService>().OpenChestAsync(_session);
        }

        private void TheChestShouldOpen()
        {
            Assert.IsTrue(_opened);
        }

        private void TheChestShouldNotOpen()
        {
            Assert.IsFalse(_opened);
            Assert.IsFalse(_session.LastPackets.OfType<RepayPacket>().Any());
        }

        private void TheReputationThenTheMissionRewardOf_GoldShouldBeAnnouncedBeforeTheScore(long gold)
        {
            var packets = _session.LastPackets.ToList();
            var reputation = packets.FindIndex(p => p is SayiPacket { Message: Game18NConstString.ReputationIncreased });
            var reward = packets.FindIndex(p => p is SayiPacket { Message: Game18NConstString.RewardForCompletion });
            var score = packets.FindIndex(p => p is ScorePacket);
            Assert.IsTrue(reputation >= 0 && reputation < reward && reward < score);
            PacketAssert.AreEqual(new SayiPacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.CharacterId,
                Type = SayColorType.Yellow,
                Message = Game18NConstString.RewardForCompletion,
                ArgumentType = 4,
                Game18NArguments = { gold }
            }, packets[reward]);
            Assert.IsFalse(packets.OfType<SayiPacket>().Any(p => p.Message == Game18NConstString.EarnedReputationAndReward));
        }

        private void NoGoldShouldComeWithTheChest() =>
            Assert.IsFalse(_session.LastPackets.OfType<SayiPacket>().Any(p => p.Message == Game18NConstString.RewardForCompletion));

        private void ThePlayerShouldHave_Gold_Reputation(long gold, long reputation)
        {
            Assert.AreEqual(gold, _session.Character.Gold);
            Assert.AreEqual(reputation, _session.Character.Reputation);
        }

        private void TheEntranceListsTheSoundFlower() =>
            Assert.AreEqual(SoundFlower, new GameObject.Services.ScriptedInstanceService.ScriptedInstance { Logic = new Script(_definition) }
                .GenerateRbr().BonusRewards?[1]?.ItemId);

        private void NoSoundFlowerShouldBeGiven()
        {
            CollectionAssert.DoesNotContain(_delivered, SoundFlower);
            Assert.IsFalse(_session.LastPackets.OfType<RepayPacket>().Single().BonusRewards.Any(r => r.ItemId == SoundFlower));
        }

        private void TheFlowerShouldBeOffered_TimesBeforeTheChest(int times)
        {
            _flowers.Verify(f => f.OfferFlowerQuestAsync(It.IsAny<PlayerComponentBundle>()), Times.Exactly(times));
            Assert.IsFalse(_chestShownBeforeTheFlower);
        }

        private void TheStoneListsNoSoundFlower() =>
            _definition = InstanceDefinitionBuilder.Named(1, "timespace", "timespace").ForLevels(20, 99).WithReward(Bonus, 2).Build();

        private void ThePlayerShouldReceiveOnlyTheSpecialItem()
        {
            CollectionAssert.AreEqual(new[] { Special }, _delivered);
            var repay = _session.LastPackets.OfType<RepayPacket>().Single();
            Assert.IsFalse(repay.BonusRewards.Any(r => r.ItemId != null));
            Assert.AreEqual(Special, repay.SpecialRewards.Single().ItemId);
            Assert.IsNull(repay.DrawnReward.ItemId);
        }

        private void ThePlayerShouldReceiveOnlyTheBonusAndDrawnItems()
        {
            CollectionAssert.AreEquivalent(new[] { Bonus, Drawn }, _delivered);
            Assert.IsFalse(_session.LastPackets.OfType<RepayPacket>().Single().SpecialRewards.Any(r => r.ItemId != null));
        }

        private void ThePlayerShouldReceiveTheBonusSpecialAndDrawnItems()
        {
            CollectionAssert.AreEquivalent(new[] { Bonus, Special, Drawn }, _delivered);
        }

        private void TheChestShouldShowWhatWasWon()
        {
            var repay = _session.LastPackets.OfType<RepayPacket>().Single();
            Assert.AreEqual(Bonus, repay.BonusRewards.Single().ItemId);
            Assert.AreEqual(Special, repay.SpecialRewards.Single().ItemId);
            Assert.AreEqual(Drawn, repay.DrawnReward.ItemId);
            Assert.AreEqual((short)3, repay.DrawnReward.Amount);
        }
    }
}
