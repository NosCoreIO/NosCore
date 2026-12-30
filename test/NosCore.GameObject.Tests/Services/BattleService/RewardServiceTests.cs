//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.Data.Enumerations.Buff;
using NosCore.Algorithm.MateExperienceService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Algorithm.DropRarityService;
using NosCore.GameObject.Services.MateService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Arch.Core;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.ExperienceShareService;
using NosCore.Algorithm.LevelPenaltyService;
using NosCore.Algorithm.LowLevelBoostService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.KillRewards;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Tests.TestSupport;
using NosCore.Instances.Abstractions;
using NosCore.Tests.Shared;
using NodaTime;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.UI;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class RewardServiceTests
    {
        private TestWorld World;
        private const short GoldVNum = 1046;
        private const long OfflineCharacterId = 999_999;
        private const short DroppableVNum = 1012;
        private const short RingVNum = 9100;

        private ClientSession _first;
        private ClientSession _second;
        private MapInstance _map;
        private Mock<IExperienceProgressionService> _experience;
        private Mock<INpcCombatCatalog> _catalog;
        private RewardService _service;
        private Mock<IEquipmentStatsService> _equipment;
        private Mock<IDropRarityService> _dropRarity;
        private MonsterComponentBundle _monster;
        private Mock<IScriptedInstanceService> _instances;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.ItemList.Add(new ItemDto { Type = NoscorePocketType.Main, VNum = GoldVNum, Effect = ItemEffectType.Gold });
            World.ItemList.Add(new ItemDto { Type = NoscorePocketType.Equipment, VNum = RingVNum, ItemType = ItemType.Jewelery });
            _first = await World.CreateSessionAsync();
            _second = await World.CreateSessionAsync();
            _map = World.GetBaseMap(0);
            _experience = new Mock<IExperienceProgressionService>();
            _catalog = new Mock<INpcCombatCatalog>();
            _catalog.Setup(c => c.GetGoldMultiplier(It.IsAny<short>())).Returns(1);
            _catalog.Setup(c => c.GivesChampionExperience(It.IsAny<short>())).Returns(true);
            _catalog.Setup(c => c.GetMapDrops(It.IsAny<short>())).Returns(new List<DropDto>());
            _catalog.Setup(c => c.GetDrops(It.IsAny<short>())).Returns(new List<DropDto>());
            World.Inject(_catalog.Object);
            World.Inject(_experience.Object);
            World.UseReal<IGroupLootService, GroupLootService>();
            World.UseReal<IItemCatalog, ItemCatalog>();
            World.UseReal<IMateProgressionService, MateProgressionService>();
            World.UseReal<IBuffService, BuffService>();
            World.UseReal<IQuestDropService, QuestDropService>();
            World.UseReal<IItemDeliveryService, ItemDeliveryService>();
            _equipment = World.Freeze<Mock<IEquipmentStatsService>>();
            _equipment.Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None);
            World.HandleKillCreditsInline();
            _dropRarity = World.Freeze<Mock<IDropRarityService>>();
            _dropRarity.Setup(d => d.RollRange).Returns(100);
            _instances = World.Freeze<Mock<IScriptedInstanceService>>();
            _service = World.Create<RewardService>();

            var template = new NpcMonsterDto
            {
                NpcMonsterVNum = 1, Level = 10, MaxHp = 100, MaxMp = 50, Xp = 1000, JobXp = 100,
            };
            _map.LoadMonsters(
                new List<MapMonsterDto> { new() { MapMonsterId = 200, MapId = 0, MapX = 5, MapY = 4, VNum = 1 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { template }));
            _monster = _map.EnumerateMonsters().Single();
        }

        private Dictionary<Entity, int> Damage(int firstShare, int secondShare) => new()
        {
            [_first.Character.Entity] = firstShare,
            [_second.Character.Entity] = secondShare,
        };

        private void MonsterDrops(short vnum, int chance) =>
            _catalog.Setup(c => c.GetDrops(1)).Returns(new List<DropDto>
            {
                new() { VNum = vnum, Amount = 1, DropChance = chance, MonsterVNum = 1 },
            });

        [TestMethod]
        public async Task TheLastBlowEarnsTheWholeKillHoweverLittleOfTheDamageItWas()
        {
            var firstId = _first.Character.VisualId;
            var secondId = _second.Character.VisualId;
            foreach (var character in new[] { _first.Character, _second.Character })
            {
                character.Level = 10;
                character.JobLevel = 25;
            }

            // Level 10 earns the low-level boost: twice the experience and three times the job experience.
            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 99));

            _experience.Verify(e => e.AddExperienceAsync(
                It.Is<PlayerComponentBundle>(p => p.VisualId == firstId), 2000, 300, 0, 0, It.IsAny<int>()), Times.Once);
            _experience.Verify(e => e.AddExperienceAsync(It.Is<PlayerComponentBundle>(p => p.VisualId == secondId),
                It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int>()), Times.Never);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task AKillInALoserModeRunIsWorthNothing(bool isLoserMode)
        {
            MonsterDrops(DroppableVNum, 1_000_000);
            var run = World.CreateInstanceRun(new Mock<IInstanceRunHost>().Object, new Mock<InstanceScript>().Object,
                new Dictionary<int, MapInstance> { [1] = _map });
            run.IsLoserMode = isLoserMode;
            _instances.Setup(s => s.GetRun(_map.MapInstanceId)).Returns(run);

            await _service.DistributeAsync(_monster, _first.Character, Damage(100, 0));

            Assert.AreEqual(isLoserMode, _map.MapItemCount == 0);
            _experience.Verify(e => e.AddExperienceAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<long>(), It.IsAny<long>(),
                It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int>()), isLoserMode ? Times.Never : Times.Once);
        }

        [TestMethod]
        public async Task APlayerWhoDidNotLandTheFirstBlowGetsAThirdOfTheExperience()
        {
            var firstId = _first.Character.VisualId;
            var secondId = _second.Character.VisualId;
            foreach (var character in new[] { _first.Character, _second.Character })
            {
                character.Level = 10;
                character.JobLevel = 25;
            }

            await _service.DistributeAsync(_monster, _second.Character, Damage(30, 70), _first.Character.CharacterId);

            _experience.Verify(e => e.AddExperienceAsync(It.Is<PlayerComponentBundle>(p => p.VisualId == firstId),
                It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int>()), Times.Never);
            _experience.Verify(e => e.AddExperienceAsync(
                It.Is<PlayerComponentBundle>(p => p.VisualId == secondId), 666, 300, 0, 0, It.IsAny<int>()), Times.Once);
            PacketAssert.AreEqual(_second.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.NotFirstAttaquantExperienceReduced),
                _second.LastPackets.OfType<SayiPacket>().Single());
            Assert.IsFalse(_first.LastPackets.OfType<SayiPacket>().Any());
        }

        [TestMethod]
        public async Task ARaidMemberEarnsOnlyTheirOwnKillsAndTheFirstBlowRuleSilently()
        {
            var firstId = _first.Character.VisualId;
            var secondId = _second.Character.VisualId;
            foreach (var character in new[] { _first.Character, _second.Character })
            {
                character.Level = 10;
                character.JobLevel = 25;
            }

            var team = new Group(GroupType.Team, World.SessionGroupFactory);
            _first.Character.JoinGroup(team);
            _second.Character.JoinGroup(team);

            await _service.DistributeAsync(_monster, _second.Character, Damage(30, 70), _first.Character.CharacterId);

            _experience.Verify(e => e.AddExperienceAsync(It.Is<PlayerComponentBundle>(p => p.VisualId == firstId),
                It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int>()), Times.Never);
            _experience.Verify(e => e.AddExperienceAsync(
                It.Is<PlayerComponentBundle>(p => p.VisualId == secondId), 666, 300, 0, 0, It.IsAny<int>()), Times.Once);
            Assert.IsFalse(_second.LastPackets.OfType<SayiPacket>().Any());
        }

        [TestMethod]
        public async Task WhenNoPlayersSideLandsTheLastBlowTheTopDamageDealerEarnsTheKill()
        {
            var firstId = _first.Character.VisualId;
            var secondId = _second.Character.VisualId;
            foreach (var character in new[] { _first.Character, _second.Character })
            {
                character.Level = 10;
                character.JobLevel = 25;
            }

            await _service.DistributeAsync(_monster, null, Damage(30, 70));

            _experience.Verify(e => e.AddExperienceAsync(It.Is<PlayerComponentBundle>(p => p.VisualId == firstId),
                It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int>()), Times.Never);
            _experience.Verify(e => e.AddExperienceAsync(
                It.Is<PlayerComponentBundle>(p => p.VisualId == secondId), 2000, 300, 0, 0, It.IsAny<int>()), Times.Once);
        }

        [TestMethod]
        public async Task TheFirstBlowOfAPartyMemberCountsForTheWholeParty()
        {
            var party = new Group(GroupType.Group, World.SessionGroupFactory);
            _first.Character.JoinGroup(party);
            _second.Character.JoinGroup(party);

            await _service.DistributeAsync(_monster, _first.Character, Damage(30, 70), _first.Character.CharacterId);

            Assert.IsFalse(_first.LastPackets.Concat(_second.LastPackets).OfType<SayiPacket>()
                .Any(p => p.Message == Game18NConstString.NotFirstAttaquantExperienceReduced));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task AMemberWhoStruckFirstCountsAsAStrangerOnceOnAnotherMap(bool elsewhere)
        {
            BothPlayersAreInAParty();
            if (elsewhere)
            {
                await World.MapChangeService.ChangeMapInstanceAsync(_first, World.GetBaseMap(TestWorld.ShopMapId).MapInstanceId, 1, 1);
            }

            await _service.DistributeAsync(_monster, _second.Character,
                new Dictionary<Entity, int> { [_second.Character.Entity] = 100 }, _first.Character.CharacterId);

            Assert.AreEqual(elsewhere, _second.LastPackets.OfType<SayiPacket>()
                .Any(p => p.Message == Game18NConstString.NotFirstAttaquantExperienceReduced));
        }

        [TestMethod]
        public async Task APartyAStrangerBeatToTheFirstBlowSplitsAThirdAndOnlyTheFinisherIsTold()
        {
            var firstId = _first.Character.VisualId;
            BothPlayersAreInAParty();
            foreach (var character in new[] { _first.Character, _second.Character })
            {
                character.Level = 10;
                character.JobLevel = 25;
            }

            await _service.DistributeAsync(_monster, _second.Character, Damage(50, 50), _first.Character.CharacterId + 1000);

            // A sixth of the kill, doubled for a low-level character.
            _experience.Verify(e => e.AddExperienceAsync(
                It.Is<PlayerComponentBundle>(p => p.VisualId == firstId), 332, 150, 0, 0, It.IsAny<int>()), Times.Once);
            Assert.IsFalse(_first.LastPackets.OfType<SayiPacket>().Any());
            Assert.AreEqual(1, _second.LastPackets.OfType<SayiPacket>()
                .Count(p => p.Message == Game18NConstString.NotFirstAttaquantExperienceReduced));
        }

        [TestMethod]
        public async Task SpecialistExperienceShrinksWithTheLevelGapLikeJobExperience()
        {
            var firstId = _first.Character.VisualId;
            _first.Character.Level = 30;
            _first.Character.JobLevel = 25;
            WearSpecialist(_first, spLevel: 30);

            await _service.DistributeAsync(_monster, _first.Character,
                new Dictionary<Entity, int> { [_first.Character.Entity] = 100 }, _first.Character.CharacterId);

            // Twenty levels above the monster keeps a tenth: 100 job experience becomes 10, halved for the wearer.
            _experience.Verify(e => e.AddExperienceAsync(
                It.Is<PlayerComponentBundle>(p => p.VisualId == firstId), 100, 5, 0, 10, It.IsAny<int>()), Times.Once);
        }

        [TestMethod]
        public async Task TheMapsExperienceRateRaisesSpecialistAndHeroExperience()
        {
            var firstId = _first.Character.VisualId;
            _first.Character.Level = 10;
            _first.Character.JobLevel = 25;
            _first.Character.HeroLevel = 1;
            _monster.NpcMonster.HeroXp = 50;
            _map.XpRate = 2;
            WearSpecialist(_first, spLevel: 30);

            await _service.DistributeAsync(_monster, _first.Character,
                new Dictionary<Entity, int> { [_first.Character.Entity] = 100 }, _first.Character.CharacterId);

            _experience.Verify(e => e.AddExperienceAsync(
                It.Is<PlayerComponentBundle>(p => p.VisualId == firstId), 4000, 300, 100, 200, It.IsAny<int>()), Times.Once);
        }

        [TestMethod]
        public async Task HeroExperienceShrinksWithTheLevelGap()
        {
            var firstId = _first.Character.VisualId;
            _first.Character.Level = 30;
            _first.Character.HeroLevel = 1;
            _monster.NpcMonster.HeroXp = 50;

            await _service.DistributeAsync(_monster, _first.Character,
                new Dictionary<Entity, int> { [_first.Character.Entity] = 100 }, _first.Character.CharacterId);

            _experience.Verify(e => e.AddExperienceAsync(
                It.Is<PlayerComponentBundle>(p => p.VisualId == firstId), 100, It.IsAny<long>(), 5, 0, It.IsAny<int>()), Times.Once);
        }

        [TestMethod]
        public async Task AMemberWithMoreChampionLevelsTakesMoreOfThePartysKill()
        {
            var firstId = _first.Character.VisualId;
            var secondId = _second.Character.VisualId;
            BothPlayersAreInAParty();
            foreach (var character in new[] { _first.Character, _second.Character })
            {
                character.Level = 90;
                character.JobLevel = 25;
            }

            _first.Character.HeroLevel = 60;
            _monster.NpcMonster.Level = 90;

            await _service.DistributeAsync(_monster, _first.Character,
                new Dictionary<Entity, int> { [_first.Character.Entity] = 100 }, _first.Character.CharacterId);

            // 90 + 60 / 2 against 90.
            _experience.Verify(e => e.AddExperienceAsync(It.Is<PlayerComponentBundle>(p => p.VisualId == firstId),
                571, 57, It.IsAny<long>(), 0, It.IsAny<int>()), Times.Once);
            _experience.Verify(e => e.AddExperienceAsync(It.Is<PlayerComponentBundle>(p => p.VisualId == secondId),
                428, 42, It.IsAny<long>(), 0, It.IsAny<int>()), Times.Once);
        }

        [TestMethod]
        public async Task ADeadPartyMemberEarnsNoExperience()
        {
            BothPlayersAreInAParty();
            _second.Character.Hp = 0;

            await _service.DistributeAsync(_monster, _first.Character,
                new Dictionary<Entity, int> { [_first.Character.Entity] = 100 }, _first.Character.CharacterId);

            TheFirstPlayerShouldEarnExperience();
            var secondId = _second.Character.VisualId;
            _experience.Verify(e => e.AddExperienceAsync(It.Is<PlayerComponentBundle>(p => p.VisualId == secondId),
                It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int>()), Times.Never);
        }

        [TestMethod]
        public async Task AMaxedSpecialistCardLeavesItsWearersJobExperienceWhole()
        {
            var firstId = _first.Character.VisualId;
            _first.Character.Level = 10;
            _first.Character.JobLevel = 25;
            WearSpecialist(_first, spLevel: 99);

            await _service.DistributeAsync(_monster, _first.Character,
                new Dictionary<Entity, int> { [_first.Character.Entity] = 100 }, _first.Character.CharacterId);

            _experience.Verify(e => e.AddExperienceAsync(
                It.Is<PlayerComponentBundle>(p => p.VisualId == firstId), 2000, 300, 0, 100, It.IsAny<int>()), Times.Once);
        }

        private void WearSpecialist(ClientSession session, byte spLevel)
        {
            var card = World.InventoryService
                .AddItemToPocket(session.Character, InventoryItemInstance.Create(World.GenerateItemProvider().Create(912, 1), session.Character.CharacterId))
                .NotNull().First();
            card.Type = NoscorePocketType.Wear;
            card.Slot = (byte)EquipmentType.Sp;
            ((SpecialistInstance)card.ItemInstance).SpLevel = spLevel;
            session.Character.Transform();
        }

        [TestMethod]
        public async Task AMonsterKillGivesNoReputation()
        {
            await new Spec("A monster kill gives no reputation")
                .Given(BothPlayersStartWith_Reputation, 1000L)
                .WhenAsync(BothPlayersKillTheMonster)
                .Then(BothPlayersShouldHave_Reputation, 1000L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABlockExpPenaltyKeepsTheKillsExperienceFromItsAccountOnly()
        {
            await new Spec("A BlockExp penalty keeps the kill's experience from its account only")
                .GivenAsync(TheFirstPlayersAccountHasA_Penalty, PenaltyType.BlockExp)
                .And(BothPlayersAreInAParty)
                .WhenAsync(BothPlayersKillTheMonster)
                .Then(TheFirstPlayerShouldEarnNoExperience)
                .And(TheSecondPlayerShouldEarnExperience)
                .ExecuteAsync();
        }

        private void BothPlayersStartWith_Reputation(long reputation)
        {
            _first.Character.Reputation = reputation;
            _second.Character.Reputation = reputation;
        }

        private Task TheFirstPlayersAccountHasA_Penalty(PenaltyType penalty) =>
            World.Create<IPenaltyService>().GiveAsync(_first.Account.AccountId, penalty,
                World.Clock.GetCurrentInstant().Plus(Duration.FromHours(1)), "test", "moderator");

        private Task BothPlayersKillTheMonster() => _service.DistributeAsync(_monster, _first.Character, Damage(50, 50));

        private void BothPlayersShouldHave_Reputation(long reputation)
        {
            Assert.AreEqual(reputation, _first.Character.Reputation);
            Assert.AreEqual(reputation, _second.Character.Reputation);
        }

        private void TheFirstPlayerShouldEarnNoExperience()
        {
            var firstId = _first.Character.VisualId;
            _experience.Verify(e => e.AddExperienceAsync(It.Is<PlayerComponentBundle>(p => p.VisualId == firstId),
                It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int>()), Times.Never);
        }

        private void TheSecondPlayerShouldEarnExperience()
        {
            var secondId = _second.Character.VisualId;
            _experience.Verify(e => e.AddExperienceAsync(It.Is<PlayerComponentBundle>(p => p.VisualId == secondId),
                It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int>()), Times.Once);
        }

        [TestMethod]
        public async Task ARiderOfAMountThatForbidsPartyExperienceEarnsNoneInAParty()
        {
            await new Spec("A rider of a mount that forbids party experience earns none in a party")
                .Given(TheFirstPlayerRidesAMountThatForbidsPartyExperience_, true)
                .And(BothPlayersAreInAParty)
                .WhenAsync(BothPlayersKillTheMonster)
                .Then(TheFirstPlayerShouldEarnNoExperience)
                .And(TheSecondPlayerShouldEarnExperience)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARiderOfAMountThatForbidsPartyExperienceStillEarnsItAlone()
        {
            await new Spec("A rider of a mount that forbids party experience still earns it alone")
                .Given(TheFirstPlayerRidesAMountThatForbidsPartyExperience_, true)
                .WhenAsync(BothPlayersKillTheMonster)
                .Then(TheFirstPlayerShouldEarnExperience)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARiderOfAnOrdinaryMountEarnsExperienceInAParty()
        {
            await new Spec("A rider of an ordinary mount earns experience in a party")
                .Given(TheFirstPlayerRidesAMountThatForbidsPartyExperience_, false)
                .And(BothPlayersAreInAParty)
                .WhenAsync(BothPlayersKillTheMonster)
                .Then(TheFirstPlayerShouldEarnExperience)
                .ExecuteAsync();
        }

        private void TheFirstPlayerRidesAMountThatForbidsPartyExperience_(bool forbids)
        {
            const short mountVNum = 13415;
            World.ItemList.Add(new ItemDto
            {
                VNum = mountVNum, Type = NoscorePocketType.Mount, Speed = 24, Morph = 3758,
                NoPartyExperienceWhileRidden = forbids,
            });
            _service = World.Create<RewardService>();
            _first.Character.Mount();
            _first.Character.VehicleVNum = mountVNum;
        }

        private void BothPlayersAreInAParty()
        {
            var party = new Group(GroupType.Group, World.SessionGroupFactory);
            _first.Character.JoinGroup(party);
            _second.Character.JoinGroup(party);
        }

        private void TheFirstPlayerShouldEarnExperience()
        {
            var firstId = _first.Character.VisualId;
            _experience.Verify(e => e.AddExperienceAsync(It.Is<PlayerComponentBundle>(p => p.VisualId == firstId),
                It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int>()), Times.Once);
        }

        [TestMethod]
        public async Task TheHitsOnAPlayerSentHomeByTheirFallAreForgotten()
        {
            _first.Character.HitList[_monster.Entity] = 5;
            _first.Character.FirstHitCharacterId = OfflineCharacterId;
            var mapTheyFellOn = new MapExecutor();

            await mapTheyFellOn.RunHandlerAsync(() => _service.DistributeAsync(_first.Character, _monster, new Dictionary<Entity, int>()));

            Assert.AreEqual(0, _first.Character.HitList.Count);
            Assert.IsNull(_first.Character.FirstHitCharacterId);
        }

        [TestMethod]
        public async Task ANonPlayerInTheHitListEarnsNothing()
        {
            var firstId = _first.Character.VisualId;
            var damage = Damage(50, 10);
            damage[_monster.Entity] = 100;

            await _service.DistributeAsync(_monster, null, damage);

            _experience.Verify(e => e.AddExperienceAsync(It.Is<PlayerComponentBundle>(p => p.VisualId == firstId),
                It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int>()), Times.Once);
            _experience.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task ADropWithACertainChanceLandsWhereTheMonsterFell()
        {
            MonsterDrops(DroppableVNum, chance: ItemKillLoot.DropChanceScale);

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            var drops = _map.GetMapItemBundles().Where(i => i.VNum == DroppableVNum).ToList();
            Assert.AreEqual(1, drops.Count);
            Assert.AreEqual((short)5, drops[0].PositionX);
            Assert.AreEqual((short)4, drops[0].PositionY);
        }

        [TestMethod]
        public async Task ADroppedWeaponLandsWithTheRarityItRolled()
        {
            _dropRarity.Setup(d => d.GetRarity(It.IsAny<double>())).Returns(-1);
            MonsterDrops(1, chance: ItemKillLoot.DropChanceScale);

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            var drop = _map.GetMapItemBundles().Single(i => i.VNum == 1);
            Assert.AreEqual((sbyte)-1, ((WearableInstance?)drop.ItemInstance)?.Rare);
        }

        [TestMethod]
        public async Task ADroppedRingRollsNoRarity()
        {
            MonsterDrops(RingVNum, chance: ItemKillLoot.DropChanceScale);

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            _dropRarity.Verify(d => d.GetRarity(It.IsAny<double>()), Times.Never);
        }

        [TestMethod]
        public async Task AMapDropCanFallFromAnyMonsterOfTheMap()
        {
            _catalog.Setup(c => c.GetMapDrops(_map.Map.MapId)).Returns(new List<DropDto>
            {
                new() { VNum = DroppableVNum, Amount = 1, DropChance = ItemKillLoot.DropChanceScale, MapTypeId = MapTypeType.Act1 },
            });

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            Assert.AreEqual(1, _map.GetMapItemBundles().Count(i => i.VNum == DroppableVNum));
        }

        [TestMethod]
        public async Task AMonsterOnlyAMapNpcFoughtLeavesNothingBehind()
        {
            MonsterDrops(DroppableVNum, chance: ItemKillLoot.DropChanceScale);
            _map.LoadNpcs(new List<MapNpcDto> { new() { MapNpcId = 300, MapId = 0, MapX = 5, MapY = 5, VNum = 2 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 2 } }));
            var soldier = _map.EnumerateNpcs().Single();

            await _service.DistributeAsync(_monster, soldier, new Dictionary<Entity, int> { [soldier.Entity] = 100 });

            Assert.AreEqual(0, _map.GetMapItemBundles().Count());
        }

        [TestMethod]
        public async Task AMonsterAPlayerHelpedAMapNpcKillStillDrops()
        {
            MonsterDrops(DroppableVNum, chance: ItemKillLoot.DropChanceScale);
            _map.LoadNpcs(new List<MapNpcDto> { new() { MapNpcId = 300, MapId = 0, MapX = 5, MapY = 5, VNum = 2 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { new() { NpcMonsterVNum = 2 } }));
            var soldier = _map.EnumerateNpcs().Single();

            await _service.DistributeAsync(_monster, soldier,
                new Dictionary<Entity, int> { [soldier.Entity] = 99, [_first.Character.Entity] = 1 });

            Assert.AreEqual(1, _map.GetMapItemBundles().Count(i => i.VNum == DroppableVNum));
        }

        [TestMethod]
        public async Task ADropWithNoChanceNeverLands()
        {
            MonsterDrops(DroppableVNum, chance: 0);

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            Assert.IsFalse(_map.GetMapItemBundles().Any(i => i.VNum == DroppableVNum));
        }

        [TestMethod]
        public async Task ARollJustUnderTheDropChanceDrops()
        {
            MonsterDrops(DroppableVNum, chance: 2000);
            World.Random.Setup(r => r.Next(0, ItemKillLoot.DropChanceScale)).Returns(1999);

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            Assert.IsTrue(_map.GetMapItemBundles().Any(i => i.VNum == DroppableVNum));
        }

        [TestMethod]
        public async Task AChanceAboveATenthIsNotACertainDrop()
        {
            MonsterDrops(DroppableVNum, chance: 14000);
            World.Random.Setup(r => r.Next(0, ItemKillLoot.DropChanceScale)).Returns(20000);

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            Assert.IsFalse(_map.GetMapItemBundles().Any(i => i.VNum == DroppableVNum));
        }

        [TestMethod]
        public async Task ARollAtTheDropChanceDropsNothing()
        {
            MonsterDrops(DroppableVNum, chance: 2000);
            World.Random.Setup(r => r.Next(0, ItemKillLoot.DropChanceScale)).Returns(2000);

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            Assert.IsFalse(_map.GetMapItemBundles().Any(i => i.VNum == DroppableVNum));
        }

        [TestMethod]
        [DataRow(10, false, true, 4_999, 1)]
        [DataRow(10, false, true, 5_000, 0)]
        [DataRow(10, true, false, 4_999, 1)]
        [DataRow(10, true, true, 0, 0)]
        [DataRow(40, true, true, 399, 1)]
        [DataRow(40, true, true, 400, 0)]
        public async Task ALowLevelMonsterDropsGoldOnlyWhenItDoesNotChase(int level, bool hostile, bool walks, int roll, int piles)
        {
            _monster.NpcMonster.Level = (byte)level;
            _monster.NpcMonster.IsHostile = hostile;
            _monster.NpcMonster.CanWalk = walks;
            World.Random.Setup(r => r.Next(0, 10_000)).Returns(roll);

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            Assert.AreEqual(piles, _map.GetMapItemBundles().Count(i => i.VNum == GoldVNum));
        }

        [TestMethod]
        [DataRow(19, 4_999, 1)]
        [DataRow(20, 3_499, 1)]
        [DataRow(20, 3_500, 0)]
        [DataRow(25, 999, 1)]
        [DataRow(25, 1_000, 0)]
        [DataRow(29, 0, 0)]
        public async Task AMonsterFarBelowTheKillerPaysGoldMoreRarelyAndThenNever(int killerLevel, int roll, int piles)
        {
            _first.Character.Level = (byte)killerLevel;
            World.Random.Setup(r => r.Next(0, 10_000)).Returns(roll);

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            Assert.AreEqual(piles, _map.GetMapItemBundles().Count(i => i.VNum == GoldVNum));
        }

        [TestMethod]
        [DataRow(10, 15, 9_999, true, true)]
        [DataRow(10, 16, 4_999, true, true)]
        [DataRow(10, 16, 5_000, false, true)]
        [DataRow(10, 29, 2_499, true, false)]
        [DataRow(10, 29, 2_500, false, false)]
        [DataRow(40, 99, 9_999, true, true)]
        public async Task ALowLevelMonsterFarBelowTheKillerDropsFewerItems(int level, int killerLevel, int roll, bool ownItem, bool mapItem)
        {
            _monster.NpcMonster.Level = (byte)level;
            _first.Character.Level = (byte)killerLevel;
            MonsterDrops(DroppableVNum, chance: 10_000);
            _catalog.Setup(c => c.GetMapDrops(_map.Map.MapId)).Returns(new List<DropDto>
            {
                new() { VNum = RingVNum, Amount = 1, DropChance = 10_000, MapTypeId = MapTypeType.Act1 },
            });
            World.Random.Setup(r => r.Next(0, ItemKillLoot.DropChanceScale)).Returns(roll);

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            Assert.AreEqual(ownItem, _map.GetMapItemBundles().Any(i => i.VNum == DroppableVNum));
            Assert.AreEqual(mapItem, _map.GetMapItemBundles().Any(i => i.VNum == RingVNum));
        }

        [TestMethod]
        public async Task GoldIsMultipliedOnAMapWhoseTypeSetsAMultiplier()
        {
            _catalog.Setup(c => c.GetGoldMultiplier(_map.Map.MapId)).Returns(5);

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            var gold = _map.GetMapItemBundles().Single(i => i.VNum == GoldVNum);
            Assert.IsTrue(gold.Amount is >= 200 and <= 600 && gold.Amount % 5 == 0, $"got {gold.Amount}");
        }

        [TestMethod]
        public async Task GoldFallsWithinTheMonstersLevelBand()
        {
            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            var gold = _map.GetMapItemBundles().Single(i => i.VNum == GoldVNum);
            Assert.IsTrue(gold.Amount is >= 40 and <= 120, $"level 10 pays 6..12 per level, got {gold.Amount}");
        }

        [TestMethod]
        public async Task ACertainDoubleDropChanceDropsTheItemTwice()
        {
            MonsterDrops(DroppableVNum, chance: ItemKillLoot.DropChanceScale);
            Wear(new BCardDto { Type = BCardType.CardType.DropAndTriggerChance, SubType = 11, FirstData = 100 });

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            Assert.AreEqual(2, _map.GetMapItemBundles().Count(i => i.VNum == DroppableVNum));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task AFailedPartyNoticeCannotHideTheDropsOrCostTheBonusItem(bool share)
        {
            BothPlayersAreInAParty();
            _first.Character.GroupSharing = share;
            MonsterDrops(DroppableVNum, chance: ItemKillLoot.DropChanceScale);
            Wear(new BCardDto { Type = BCardType.CardType.DropAndTriggerChance, SubType = 11, FirstData = 100 });
            var alreadyShown = new List<int>();
            var sender = new Mock<IPacketSender>();
            sender.Setup(s => s.SendPacketAsync(It.Is<Sayi2Packet>(p => p.Message == Game18NConstString.GroupPriority)))
                .Callback(() => alreadyShown.Add(_map.LastPackets.OfType<DropPacket>().Count()))
                .ThrowsAsync(new TimeoutException());
            _first.Character.Sender = sender.Object;

            await _service.DistributeAsync(_monster, _first.Character, Damage(100, 0));

            var drops = _map.LastPackets.OfType<DropPacket>().ToArray();
            CollectionAssert.AreEqual(new[] { DroppableVNum, DroppableVNum, GoldVNum }, drops.Select(d => d.VNum).ToArray());
            CollectionAssert.AreEquivalent(_map.GetMapItemBundles().Select(d => d.VisualId).ToArray(), drops.Select(d => d.VisualId).ToArray());
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, alreadyShown, "each notice precedes its drop");
            Assert.AreEqual(3, _second.LastPackets.OfType<Sayi2Packet>().Count(p => p.Message == Game18NConstString.GroupPriority));
        }

        [TestMethod]
        public async Task ACertainNoDropChanceDropsNothing()
        {
            MonsterDrops(DroppableVNum, chance: ItemKillLoot.DropChanceScale);
            Wear(new BCardDto { Type = BCardType.CardType.DropAndTriggerChance, SubType = 12, FirstData = 100 });

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            Assert.IsFalse(_map.GetMapItemBundles().Any(i => i.VNum is DroppableVNum or GoldVNum));
        }

        private void Wear(params BCardDto[] bCards)
        {
            var wearer = _first.Character.VisualId;
            _equipment.Setup(e => e.Resolve(It.Is<IAliveEntity>(a => a.VisualId == wearer)))
                .Returns(EquipmentStats.None with { BCards = bCards });
        }

        [TestMethod]
        public async Task TheFirstHitterOwnsTheDropAndTheGold()
        {
            MonsterDrops(DroppableVNum, chance: ItemKillLoot.DropChanceScale);

            await _service.DistributeAsync(_monster, _second.Character, Damage(1, 99), _first.Character.CharacterId);

            Assert.AreEqual(_first.Character.CharacterId, _map.GetMapItemBundles().Single(i => i.VNum == DroppableVNum).OwnerId);
            Assert.AreEqual(_first.Character.CharacterId, _map.GetMapItemBundles().Single(i => i.VNum == GoldVNum).OwnerId);
        }

        [TestMethod]
        public async Task TheTopDamageDealerOwnsTheDropWhenTheFirstHitterIsGone()
        {
            MonsterDrops(DroppableVNum, chance: ItemKillLoot.DropChanceScale);

            await _service.DistributeAsync(_monster, _second.Character,
                new Dictionary<Entity, int> { [_second.Character.Entity] = 100 }, OfflineCharacterId);

            Assert.AreEqual(_second.Character.CharacterId, _map.GetMapItemBundles().Single(i => i.VNum == DroppableVNum).OwnerId);
        }

        [TestMethod]
        public async Task TheFirstHitterStillOnTheMapOwnsTheDropWithoutALaterHit()
        {
            MonsterDrops(DroppableVNum, chance: ItemKillLoot.DropChanceScale);

            await _service.DistributeAsync(_monster, _second.Character,
                new Dictionary<Entity, int> { [_second.Character.Entity] = 100 }, _first.Character.CharacterId);

            Assert.AreEqual(_first.Character.CharacterId, _map.GetMapItemBundles().Single(i => i.VNum == DroppableVNum).OwnerId);
        }

        [TestMethod]
        public async Task TheFirstHittersGearDecidesTheDrops()
        {
            MonsterDrops(DroppableVNum, chance: ItemKillLoot.DropChanceScale);
            Wear(new BCardDto { Type = BCardType.CardType.DropAndTriggerChance, SubType = 12, FirstData = 100 });

            await _service.DistributeAsync(_monster, _second.Character, Damage(1, 99), _first.Character.CharacterId);

            Assert.IsFalse(_map.GetMapItemBundles().Any(i => i.VNum is DroppableVNum or GoldVNum));
        }

        [TestMethod]
        public async Task WithNoFirstHitterOnlyTheTopDamageDealersGearDecidesTheDrops()
        {
            MonsterDrops(DroppableVNum, chance: ItemKillLoot.DropChanceScale);
            Wear(new BCardDto { Type = BCardType.CardType.DropAndTriggerChance, SubType = 12, FirstData = 100 });

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 99));

            Assert.IsTrue(_map.GetMapItemBundles().Any(i => i.VNum == DroppableVNum));
        }

        [TestMethod]
        public async Task WornGoldBonusesAreLeftForThePickUp()
        {
            _equipment.Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None with
            {
                BCards = new[] { new BCardDto { Type = BCardType.CardType.Item, SubType = 51, FirstData = 200 } },
            });

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            var gold = _map.GetMapItemBundles().Single(i => i.VNum == GoldVNum);
            Assert.IsTrue(gold.Amount is >= 40 and <= 120, $"the base 40..120, got {gold.Amount}");
            Assert.AreEqual(200, World.Create<LootBonusService>().GoldBonus(_first.Character, 100));
        }

        [TestMethod]
        public async Task AMonsterThirtyLevelsBelowTheKillerDropsNoGold()
        {
            _first.Character.Level = 40;
            _second.Character.Level = 40;

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            Assert.IsFalse(_map.GetMapItemBundles().Any(i => i.VNum == GoldVNum));
        }

        private MonsterComponentBundle MonsterOfType(MonsterType type)
        {
            _map.LoadMonsters(
                new List<MapMonsterDto> { new() { MapMonsterId = 201, MapId = 0, MapX = 6, MapY = 4, VNum = 3 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto>
                {
                    new() { NpcMonsterVNum = 3, Level = 10, MaxHp = 100, MaxMp = 50, MonsterType = type },
                }));
            _catalog.Setup(c => c.GetDrops(3)).Returns(new List<DropDto>
            {
                new() { VNum = DroppableVNum, Amount = 1, DropChance = ItemKillLoot.DropChanceScale, MonsterVNum = 3 },
            });
            return _map.EnumerateMonsters().Single(m => m.NpcMonster.NpcMonsterVNum == 3);
        }

        [TestMethod]
        public async Task AKillLeavesAtMostFourItems()
        {
            _catalog.Setup(c => c.GetDrops(1)).Returns(Enumerable.Range(0, 6)
                .Select(_ => new DropDto { VNum = DroppableVNum, Amount = 1, DropChance = ItemKillLoot.DropChanceScale, MonsterVNum = 1 })
                .ToList());

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            Assert.AreEqual(4, _map.GetMapItemBundles().Count(i => i.VNum == DroppableVNum));
        }

        [TestMethod]
        public async Task ASpecialMonsterLeavesNothing()
        {
            var special = MonsterOfType(MonsterType.Special);

            await _service.DistributeAsync(special, _first.Character, Damage(1, 1));

            Assert.AreEqual(0, _map.GetMapItemBundles().Count());
        }

        [TestMethod]
        public async Task AnEliteMonsterGivesItsDropToEveryAttackersBag()
        {
            var elite = MonsterOfType(MonsterType.Elite);

            await _service.DistributeAsync(elite, _first.Character, Damage(1, 99));

            Assert.IsFalse(_map.GetMapItemBundles().Any(i => i.VNum == DroppableVNum));
            Assert.AreEqual(1, _first.Character.Inventory.Values.Count(i => i.ItemInstance.ItemVNum == DroppableVNum));
            Assert.AreEqual(1, _second.Character.Inventory.Values.Count(i => i.ItemInstance.ItemVNum == DroppableVNum));
        }

        [TestMethod]
        public async Task AnEliteOnlyAMateFoughtDropsItsLootOnTheGround()
        {
            var elite = MonsterOfType(MonsterType.Elite);
            var pet = TestMates.Pet(_first.Character.CharacterId);
            _first.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(_first.Character, _map, 6, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());

            await _service.DistributeAsync(elite, pet.Entity.NotNull(), new Dictionary<Entity, int> { [pet.Entity.NotNull().Entity] = 100 });

            Assert.AreEqual(1, _map.GetMapItemBundles().Count(i => i.VNum == DroppableVNum));
        }

        [TestMethod]
        [DataRow(false, DisplayName = "The pet's owner collects the item")]
        [DataRow(true, DisplayName = "A party member who did not hit collects it")]
        public async Task AnItemThatFallsForAPartysQuestIsNotDroppedAsOrdinaryLootToo(bool partyMemberCollects)
        {
            MonsterDrops(DroppableVNum, 1_000_000);
            var collector = partyMemberCollects ? _second : _first;
            if (partyMemberCollects)
            {
                var party = new Group(GroupType.Group, World.SessionGroupFactory);
                _first.Character.JoinGroup(party);
                _second.Character.JoinGroup(party);
            }

            collector.Character.Quests.TryAdd(System.Guid.NewGuid(), new CharacterQuest
            {
                QuestId = 1532,
                Quest = new NosCore.GameObject.Services.QuestService.Quest
                {
                    QuestId = 1532, QuestType = QuestType.Collect,
                    QuestObjectives = [new QuestObjectiveDto { QuestObjectiveId = System.Guid.NewGuid(), QuestId = 1532, FirstData = _monster.VNum, SecondData = DroppableVNum, ThirdData = 1, FourthData = 1000 }],
                },
            });
            var pet = TestMates.Pet(_first.Character.CharacterId);
            _first.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(_first.Character, _map, 6, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());

            await _service.DistributeAsync(_monster, pet.Entity.NotNull(), new Dictionary<Entity, int> { [pet.Entity.NotNull().Entity] = 100 });

            Assert.IsFalse(_map.GetMapItemBundles().Any(i => i.VNum == DroppableVNum));
        }

        [TestMethod]
        public async Task AKillOnlyAPetFoughtGivesItsOwnerTheExperience()
        {
            var ownerId = _first.Character.VisualId;
            _first.Character.Level = 10;
            _first.Character.JobLevel = 25;
            var pet = TestMates.Pet(_first.Character.CharacterId);
            _first.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(_first.Character, _map, 6, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());

            await _service.DistributeAsync(_monster, pet.Entity.NotNull(), new Dictionary<Entity, int> { [pet.Entity.NotNull().Entity] = 100 });

            _experience.Verify(e => e.AddExperienceAsync(
                It.Is<PlayerComponentBundle>(p => p.VisualId == ownerId), 2090, 300, 0, 0, It.IsAny<int>()), Times.Once);
        }

        [TestMethod]
        public async Task APetsLastBlowEarnsItsOwnerTheExperience()
        {
            var firstId = _first.Character.VisualId;
            var secondId = _second.Character.VisualId;
            foreach (var character in new[] { _first.Character, _second.Character })
            {
                character.Level = 10;
                character.JobLevel = 25;
            }

            var pet = TestMates.Pet(_first.Character.CharacterId);
            _first.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(_first.Character, _map, 6, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());

            await _service.DistributeAsync(_monster, pet.Entity.NotNull(), new Dictionary<Entity, int>
            {
                [pet.Entity.NotNull().Entity] = 20, [_second.Character.Entity] = 80,
            });

            _experience.Verify(e => e.AddExperienceAsync(
                It.Is<PlayerComponentBundle>(p => p.VisualId == firstId), 2090, 300, 0, 0, It.IsAny<int>()), Times.Once);
            _experience.Verify(e => e.AddExperienceAsync(It.Is<PlayerComponentBundle>(p => p.VisualId == secondId),
                It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int>()), Times.Never);
        }

        [TestMethod]
        public async Task InGlacernonEveryAttackerGetsTheDropInTheirBag()
        {
            _map.IsAct4 = true;
            MonsterDrops(DroppableVNum, chance: ItemKillLoot.DropChanceScale);

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 99));

            Assert.IsFalse(_map.GetMapItemBundles().Any(i => i.VNum == DroppableVNum));
            Assert.AreEqual(1, _first.Character.Inventory.Values.Count(i => i.ItemInstance.ItemVNum == DroppableVNum));
            Assert.AreEqual(1, _second.Character.Inventory.Values.Count(i => i.ItemInstance.ItemVNum == DroppableVNum));
        }

        [TestMethod]
        public async Task InGlacernonEachAttackersWeaponRollsItsOwnRarity()
        {
            _map.IsAct4 = true;
            _dropRarity.SetupSequence(d => d.GetRarity(It.IsAny<double>())).Returns(-1).Returns(5);
            MonsterDrops(1, chance: ItemKillLoot.DropChanceScale);

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 99));

            CollectionAssert.AreEquivalent(new short[] { -1, 5 }, new[] { _first, _second }
                .Select(s => s.Character.Inventory.Values.Single(i => i.ItemInstance.ItemVNum == 1).ItemInstance.Rare).ToArray());
        }

        [TestMethod]
        public async Task InGlacernonEveryAttackerGetsTheGold()
        {
            _map.IsAct4 = true;
            _first.Character.Gold = 0;
            _second.Character.Gold = 0;

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 99));

            Assert.IsFalse(_map.GetMapItemBundles().Any(i => i.VNum == GoldVNum));
            Assert.IsTrue(_first.Character.Gold is >= 40 and <= 120, $"got {_first.Character.Gold}");
            Assert.AreEqual(_first.Character.Gold, _second.Character.Gold);
        }

        [TestMethod]
        public async Task GoldStopsAtTheCapWithAWarning()
        {
            _map.IsAct4 = true;
            World.WorldConfiguration.Value.MaxGoldAmount = 1_000;
            _first.Character.Gold = 990;
            _second.Character.Gold = 0;

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 99));

            Assert.AreEqual(1_000, _first.Character.Gold);
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = Game18NConstString.MaxGoldReached },
                _first.LastPackets.OfType<MsgiPacket>().Single());
            Assert.IsTrue(_second.Character.Gold is >= 40 and <= 120, $"got {_second.Character.Gold}");
            Assert.IsFalse(_second.LastPackets.OfType<MsgiPacket>().Any());
        }

        [TestMethod]
        public void AGoldPenaltyCardLowersTheGoldEarned()
        {
            _equipment.Setup(e => e.Resolve(It.IsAny<IAliveEntity>())).Returns(EquipmentStats.None with
            {
                BCards = new[]
                {
                    new BCardDto
                    {
                        Type = BCardEffect.ItemIncreaseEarnedGoldNegated.Type(),
                        SubType = BCardEffect.ItemIncreaseEarnedGoldNegated.SubType(),
                        FirstData = 30,
                    },
                },
            });

            Assert.AreEqual(-30, World.Create<LootBonusService>().GoldBonus(_first.Character, 100));
        }

        [TestMethod]
        [DataRow(MapInstanceType.RaidInstance)]
        [DataRow(MapInstanceType.ArenaInstance)]
        [DataRow(MapInstanceType.TimeSpaceInstance)]
        public async Task NoGoldDropsOutsideTheOpenWorld(MapInstanceType type)
        {
            _map.MapInstanceType = type;

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            Assert.IsFalse(_map.GetMapItemBundles().Any(i => i.VNum == GoldVNum));
        }

        [TestMethod]
        public async Task AnInstantCombatMonsterLeavesNothingBehind()
        {
            _map.MapInstanceType = MapInstanceType.InstantCombatInstance;
            MonsterDrops(DroppableVNum, chance: ItemKillLoot.DropChanceScale);

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            Assert.AreEqual(0, _map.MapItemCount);
        }

        [TestMethod]
        public async Task NothingIsRewardedWhenNobodyDamagedTheMonster()
        {
            MonsterDrops(DroppableVNum, chance: ItemKillLoot.DropChanceScale);

            await _service.DistributeAsync(_monster, _first.Character, new Dictionary<Entity, int>());

            Assert.AreEqual(0, _map.MapItemCount);
            _experience.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task TheHitListIsClearedOnceTheRewardsAreGiven()
        {
            _monster.HitList[_first.Character.Entity] = 10;

            await _service.DistributeAsync(_monster, _first.Character, Damage(1, 1));

            Assert.AreEqual(0, _monster.HitList.Count);
        }
    }
}
