//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.BattleService.KillRewards;
using NosCore.GameObject.Messaging.Events;
using System;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Interaction;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NodaTime;
using NosCore.Algorithm.MateExperienceService;
using NosCore.GameObject.Services.MateService;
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
using NosCore.Algorithm.SpExperienceService;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.CharacterRankingService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Tests.TestSupport;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Tests.Shared;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Visibility;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class RewardExperienceTests
    {
        private TestWorld World;
        private ClientSession _session;
        private MonsterComponentBundle _monster;
        private RewardService _service;
        private BuffService _buffs;
        private readonly Dictionary<long, (long Xp, long JobXp)> _awarded = new();
        private readonly Dictionary<long, long> _heroAwarded = new();
        private readonly Dictionary<long, long> _spAwarded = new();
        private readonly Dictionary<long, int> _fairyAwarded = new();
        private bool _givesChampionExperience = true;
        private readonly TaskCompletionSource<PartyKillExperienceElsewhereEvent> _handed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            var map = _session.Character.MapInstance;
            var creature = new NpcMonsterDto
            {
                NpcMonsterVNum = 333, Level = 30, MaxHp = 100, Xp = 1000, JobXp = 100, HeroXp = 200,
            };
            _monster = new MonsterComponentBundle(
                map.EcsWorld.CreateMonster(9001, creature, map, 12, 14, 2, 12, 14, false, true, false), map.EcsWorld);

            var progression = new Mock<IExperienceProgressionService>();
            progression.Setup(p => p.AddExperienceAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<long>(),
                    It.IsAny<long>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<int>()))
                .Callback((PlayerComponentBundle player, long xp, long jobXp, long heroXp, long spXp, int fairyXp) =>
                {
                    _awarded[player.CharacterId] = (xp, jobXp);
                    _heroAwarded[player.CharacterId] = heroXp;
                    _spAwarded[player.CharacterId] = spXp;
                    _fairyAwarded[player.CharacterId] = fairyXp;
                })
                .Returns(Task.CompletedTask);
            var catalog = new Mock<INpcCombatCatalog>();
            catalog.Setup(c => c.GetMapDrops(It.IsAny<short>())).Returns(new List<DropDto>());
            catalog.Setup(c => c.GetGoldMultiplier(It.IsAny<short>())).Returns(1);
            catalog.Setup(c => c.GivesChampionExperience(It.IsAny<short>())).Returns(() => _givesChampionExperience);
            catalog.Setup(c => c.GetDrops(It.IsAny<short>())).Returns(new List<DropDto>());
            _buffs = World.Create<BuffService>();
            World.Inject(catalog.Object);
            World.Inject(progression.Object);
            World.UseReal<IGroupLootService, GroupLootService>();
            World.UseReal<IMateStatsService, MateStatsService>();
            World.UseReal<IMateProgressionService, MateProgressionService>();
            World.Inject<IBuffService>(_buffs);
            World.HandleKillCreditsInline();
            _service = World.Create<RewardService>();
        }

        [TestMethod]
        public async Task ASoloKillGivesTheWholeExperience()
        {
            _session.Character.Level = 30;
            _session.Character.JobLevel = 30;

            await KillAsync((_session, 100));

            Assert.AreEqual((1000L, 100L), _awarded[_session.Character.CharacterId]);
        }

        [TestMethod]
        public async Task ABlockedAccountEarnsNoExperience()
        {
            _session.Character.Level = 30;
            _session.Character.JobLevel = 30;
            await World.Create<IPenaltyService>().GiveAsync(_session.Account.AccountId, PenaltyType.BlockExp,
                World.Clock.GetCurrentInstant().Plus(Duration.FromMinutes(30)), "", "Moderator");

            await KillAsync((_session, 100));

            Assert.IsFalse(_awarded.ContainsKey(_session.Character.CharacterId));
        }

        [TestMethod]
        public async Task TheCoupleBuffAddsFivePercent()
        {
            _session.Character.Level = 30;
            _session.Character.JobLevel = 30;
            await _buffs.ApplyPermanentAsync(_session.Character, new CardDto { CardId = 319 },
                [new BCardDto { Type = BCardType.CardType.Item, SubType = 11, FirstData = 5, CardId = 319 }]);

            await KillAsync((_session, 100));

            Assert.AreEqual((1050L, 105L), _awarded[_session.Character.CharacterId]);
        }

        [TestMethod]
        public async Task TartHapendamsMartialArtsDoublesTheExperienceAndTheJobExperience()
        {
            _session.Character.Level = 30;
            _session.Character.JobLevel = 30;
            await _buffs.ApplyAsync(_session.Character, new CardDto { CardId = 684, Duration = 30000 },
                [new BCardDto { Type = BCardType.CardType.StanceAndExperience, SubType = 41, FirstData = 100, CardId = 684 }],
                _session.Character);

            await KillAsync((_session, 100));

            Assert.AreEqual((2000L, 200L), _awarded[_session.Character.CharacterId]);
        }

        [TestMethod]
        public async Task TheOwnersExperienceBonusStaysOutOfThePetsShare()
        {
            _session.Character.Level = 30;
            WearBCards(new BCardDto { Type = BCardType.CardType.Item, SubType = 11, FirstData = 100 });
            var pet = TestMates.Pet(_session.Character.CharacterId, level: 10);
            _session.Character.Mates[pet.MateTransportId] = pet;

            await KillAsync((_session, 100));

            Assert.AreEqual((2090L, 200L), _awarded[_session.Character.CharacterId]);
            Assert.AreEqual(55, pet.Experience);
        }

        [TestMethod]
        public async Task WornGearWithAnExperienceBonusRaisesTheExperience()
        {
            _session.Character.Level = 30;
            _session.Character.JobLevel = 30;
            WearBCards(new BCardDto { Type = BCardType.CardType.Item, SubType = 11, FirstData = 10 });

            await KillAsync((_session, 100));

            Assert.AreEqual((1100L, 110L), _awarded[_session.Character.CharacterId]);
        }

        [TestMethod]
        public async Task AJobExperienceBonusRaisesOnlyTheJobExperience()
        {
            _session.Character.Level = 30;
            _session.Character.JobLevel = 30;
            WearBCards(new BCardDto { Type = BCardType.CardType.DamageToAreaAndExperience, SubType = 41, FirstData = 10 });

            await KillAsync((_session, 100));

            Assert.AreEqual((1000L, 110L), _awarded[_session.Character.CharacterId]);
        }

        [TestMethod]
        public async Task AHeroExperienceBonusRaisesTheHeroExperience()
        {
            _session.Character.Level = 30;
            _session.Character.JobLevel = 30;
            WearBCards(new BCardDto { Type = BCardType.CardType.FameAndHeroXp, SubType = 21, FirstData = 15 });

            await KillAsync((_session, 100));

            Assert.AreEqual(230L, _heroAwarded[_session.Character.CharacterId]);
            Assert.AreEqual((1000L, 100L), _awarded[_session.Character.CharacterId]);
        }

        [TestMethod]
        [DataRow((byte)20, 100L)]
        [DataRow((byte)0, 200L)]
        public async Task ChampionExperienceShrinksWithTheChampionLevelGap(byte monsterHeroLevel, long expected)
        {
            _session.Character.Level = 30;
            _session.Character.JobLevel = 30;
            _session.Character.HeroLevel = 27;
            _monster.NpcMonster.HeroLevel = monsterHeroLevel;

            await KillAsync((_session, 100));

            Assert.AreEqual(expected, _heroAwarded[_session.Character.CharacterId]);
            Assert.AreEqual((1000L, 100L), _awarded[_session.Character.CharacterId]);
        }

        [TestMethod]
        public async Task AMapWithoutChampionExperienceGivesOnlyTheOtherKinds()
        {
            _givesChampionExperience = false;
            _session.Character.Level = 30;
            _session.Character.JobLevel = 30;

            await KillAsync((_session, 100));

            Assert.AreEqual(0L, _heroAwarded[_session.Character.CharacterId]);
            Assert.AreEqual((1000L, 100L), _awarded[_session.Character.CharacterId]);
        }

        [TestMethod]
        public async Task AnExperienceBonusMultipliesTheHeroExperienceBonus()
        {
            _session.Character.Level = 30;
            _session.Character.JobLevel = 30;
            WearBCards(new BCardDto { Type = BCardType.CardType.Item, SubType = 11, FirstData = 10 },
                new BCardDto { Type = BCardType.CardType.FameAndHeroXp, SubType = 21, FirstData = 50 });

            await KillAsync((_session, 100));

            Assert.AreEqual(330L, _heroAwarded[_session.Character.CharacterId]);
            Assert.AreEqual((1100L, 110L), _awarded[_session.Character.CharacterId]);
        }

        [TestMethod]
        public async Task AKillThatKeepsTheReputationIconShowsTheOthersNothing()
        {
            _session.Character.Level = 30;
            _session.Character.JobLevel = 30;
            _session.Character.Reputation = 200;
            _session.Character.MapInstance.LastPackets.Clear();

            await KillAsync((_session, 100));

            Assert.IsFalse(_session.Character.MapInstance.LastPackets.OfType<InPacket>().Any());
        }

        [TestMethod]
        public async Task ALowLevelCharacterEarnsTheBoost()
        {
            _session.Character.Level = 5;
            _session.Character.JobLevel = 15;

            await KillAsync((_session, 100));

            // Level 5 against a level 30 monster loses nothing to the level gap, so only the
            // level 5 boosts apply: three times the experience and three times the job experience.
            Assert.AreEqual((3000L, 300L), _awarded[_session.Character.CharacterId]);
        }

        [TestMethod]
        public async Task ALevelTenCharacterKillingALevelOneMonsterLosesPartOfBothExperiencesToTheGapAndKeepsTheBoosts()
        {
            var map = _session.Character.MapInstance;
            var creature = new NpcMonsterDto
            {
                NpcMonsterVNum = 24, Level = 1, MaxHp = 100, Xp = 60, JobXp = 120,
            };
            _monster = new MonsterComponentBundle(
                map.EcsWorld.CreateMonster(9002, creature, map, 12, 14, 2, 12, 14, false, true, false), map.EcsWorld);
            _session.Character.Level = 10;
            _session.Character.JobLevel = 1;

            await KillAsync((_session, 100));

            Assert.AreEqual((36L, 108L), _awarded[_session.Character.CharacterId]);
        }

        [TestMethod]
        public async Task TheJobExperienceBoostFollowsTheCharacterLevelNotTheJobLevel()
        {
            _session.Character.Level = 30;
            _session.Character.JobLevel = 3;

            await KillAsync((_session, 100));

            Assert.AreEqual((1000L, 100L), _awarded[_session.Character.CharacterId]);
        }

        [TestMethod]
        [DataRow(false, (byte)40, 100L)]
        [DataRow(true, (byte)40, 1000L)]
        [DataRow(true, (byte)42, 700L)]
        [DataRow(true, (byte)45, 100L)]
        public async Task TheLevelGapStartsLaterFromActSixOn(bool act6OrLater, byte level, long expected)
        {
            _session.Character.Level = level;
            _session.Character.MapInstance.IsAct6OrLater = act6OrLater;

            await KillAsync((_session, 100));

            Assert.AreEqual(expected, _awarded[_session.Character.CharacterId].Item1);
        }

        [TestMethod]
        public async Task TheJobExperienceLosesTheSameShareToTheLevelGap()
        {
            _session.Character.Level = 40;
            _session.Character.JobLevel = 40;

            await KillAsync((_session, 100));

            Assert.AreEqual((100L, 10L), _awarded[_session.Character.CharacterId]);
        }

        [TestMethod]
        [DataRow((byte)69, (byte)0, 10L)]
        [DataRow((byte)69, (byte)1, 10L)]
        [DataRow((byte)70, (byte)0, 100L)]
        [DataRow((byte)70, (byte)1, 100L)]
        public async Task AMonsterOfLevelSeventyOrMoreKeepsItsWholeJobExperience(byte monsterLevel, byte heroLevel, long jobExperience)
        {
            _monster.NpcMonster.Level = monsterLevel;
            _session.Character.Level = 90;
            _session.Character.JobLevel = 40;
            _session.Character.HeroLevel = heroLevel;

            await KillAsync((_session, 100));

            Assert.AreEqual((100L, jobExperience), _awarded[_session.Character.CharacterId]);
        }

        [TestMethod]
        public async Task GroupMembersSplitTheKillByLevel()
        {
            var other = await World.CreateSessionAsync();
            JoinGroup(_session, other);
            _session.Character.Level = 30;
            _session.Character.JobLevel = 30;
            other.Character.Level = 33;
            other.Character.JobLevel = 33;

            await KillAsync((_session, 90), (other, 10));

            Assert.AreEqual((476L, 47L), _awarded[_session.Character.CharacterId]);
            Assert.AreEqual((523L, 52L), _awarded[other.Character.CharacterId]);
        }

        [TestMethod]
        [DataRow(89, 11, 0, 500L, 50L)]
        [DataRow(33, 33, 34, 700L, 70L)]
        [DataRow(90, 10, 0, 333L, 33L)]
        [DataRow(50, 0, 50, 500L, 50L)]
        public async Task MembersWhoEachDealATenthOfTheHpAndMoreRaiseThePartysExperience(int first, int second, int third,
            long experience, long jobExperience)
        {
            var sessions = new[] { _session, await World.CreateSessionAsync(), await World.CreateSessionAsync() };
            JoinGroup(sessions);
            foreach (var member in sessions)
            {
                member.Character.Level = 30;
                member.Character.JobLevel = 30;
            }

            await KillAsync((sessions[0], first), (sessions[1], second), (sessions[2], third));

            foreach (var member in sessions)
            {
                Assert.AreEqual((experience, jobExperience), _awarded[member.Character.CharacterId]);
            }
        }

        [TestMethod]
        public async Task AMemberInAnotherRoomOfTheTimeSpaceEarnsTheirShare()
        {
            var elsewhere = await CreateMemberElsewhereAsync(sameTimeSpace: true);

            await KillAsync((_session, 100));

            Assert.AreEqual((500L, 50L), _awarded[_session.Character.CharacterId]);
            var handed = await _handed.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.AreEqual((elsewhere.Character.CharacterId, 0.5, true), (handed.Character.CharacterId, handed.Share, handed.LandedFirst));
            await World.Create<KillExperienceService>().AwardMemberAsync(handed.Character, handed.Mob, handed.Share, handed.LandedFirst);
            Assert.AreEqual((500L, 50L), _awarded[elsewhere.Character.CharacterId]);
        }

        [TestMethod]
        public async Task AFallenMemberInAnotherRoomOfTheTimeSpaceTakesTheirShareButEarnsNothing()
        {
            var elsewhere = await CreateMemberElsewhereAsync(sameTimeSpace: true);
            elsewhere.Character.Hp = 0;

            await KillAsync((_session, 100));

            Assert.AreEqual((500L, 50L), _awarded[_session.Character.CharacterId]);
            await Assert.ThrowsExactlyAsync<TimeoutException>(() => _handed.Task.WaitAsync(TimeSpan.FromMilliseconds(200)));
        }

        [TestMethod]
        public async Task AMemberOutsideTheTimeSpaceNeitherCountsNorEarns()
        {
            await CreateMemberElsewhereAsync(sameTimeSpace: false);

            await KillAsync((_session, 100));

            Assert.AreEqual((1000L, 100L), _awarded[_session.Character.CharacterId]);
            await Assert.ThrowsExactlyAsync<TimeoutException>(() => _handed.Task.WaitAsync(TimeSpan.FromMilliseconds(200)));
        }

        [TestMethod]
        public async Task EqualLevelsSplitTheKillEvenly()
        {
            var second = await World.CreateSessionAsync();
            var third = await World.CreateSessionAsync();
            JoinGroup(_session, second, third);
            foreach (var member in new[] { _session, second, third })
            {
                member.Character.Level = 30;
                member.Character.JobLevel = 30;
            }

            await KillAsync((_session, 100));

            Assert.AreEqual((333L, 33L), _awarded[third.Character.CharacterId]);
        }

        [TestMethod]
        public async Task AWornSpecialistTakesItsShareOfTheJobExperience()
        {
            _session.Character.Level = 30;
            _session.Character.JobLevel = 30;
            var sp = World.Freeze<Mock<ISpExperienceService>>();
            sp.Setup(s => s.GetKillMultiplier(It.IsAny<byte>())).Returns(2);
            sp.Setup(s => s.GetJobExperienceDivisor(It.IsAny<byte>())).Returns(4);
            _service = World.Create<RewardService>();
            WearSpecialist();
            _session.Character.Transform();

            await KillAsync((_session, 100));

            Assert.AreEqual(200L, _spAwarded[_session.Character.CharacterId]);
            Assert.AreEqual((1000L, 25L), _awarded[_session.Character.CharacterId]);
        }

        [TestMethod]
        public async Task AnAnglerCardLearnsNothingFromMonsters()
        {
            _session.Character.Level = 30;
            WearSpecialist();
            _session.Character.Transform();
            _session.Character.Skills.TryAdd(797, new CharacterSkill { SkillVNum = 797, Skill = new SkillDto { SkillVNum = 797, Trigger = SkillTrigger.CastLine } });

            await KillAsync((_session, 100));

            Assert.AreEqual(0L, _spAwarded[_session.Character.CharacterId]);
        }

        [TestMethod]
        [DataRow(false, (byte)0, MapInstanceType.BaseMapInstance, false, 1)]
        [DataRow(true, (byte)0, MapInstanceType.BaseMapInstance, false, 0)]
        [DataRow(true, (byte)8, MapInstanceType.BaseMapInstance, false, 0)]
        [DataRow(true, (byte)9, MapInstanceType.BaseMapInstance, false, 1)]
        [DataRow(true, (byte)10, MapInstanceType.BaseMapInstance, false, 1)]
        [DataRow(true, (byte)0, MapInstanceType.RaidInstance, false, 0)]
        [DataRow(true, (byte)0, MapInstanceType.RaidInstance, true, 1)]
        public async Task ASteamDroneOnlyLearnsInActsNineAndTenAndInHardcoreRaids(bool isSteamDrone, byte act,
            MapInstanceType mapType, bool isHardcore, int experience)
        {
            _session.Character.Level = 30;
            _session.Character.MapInstance.ExpansionAct = act;
            _session.Character.MapInstance.MapInstanceType = mapType;
            _session.Character.Group.IsHardcore = isHardcore;
            _session.Character.Hold(new WearableInstance(new Item
            {
                VNum = 8672, Type = NoscorePocketType.Equipment, EquipmentSlot = EquipmentType.Fairy, IsHeroic = isSteamDrone,
            }, NullLogger<WearableInstance>.Instance, World.LogLanguageLocalizer) { Amount = 1 }, NoscorePocketType.Wear, (short)EquipmentType.Fairy);

            await KillAsync((_session, 100));

            Assert.AreEqual(experience, _fairyAwarded[_session.Character.CharacterId]);
        }

        [TestMethod]
        public async Task ASpecialistInTheBagEarnsNothing()
        {
            _session.Character.Level = 30;
            _session.Character.JobLevel = 30;
            WearSpecialist();

            await KillAsync((_session, 100));

            Assert.AreEqual(0L, _spAwarded[_session.Character.CharacterId]);
            Assert.AreEqual((1000L, 100L), _awarded[_session.Character.CharacterId]);
        }

        [TestMethod]
        public async Task EverySecondKillOfAStrongerMonsterRaisesDignity()
        {
            _session.Character.Level = 25;
            _session.Character.Dignity = 50;

            await KillAsync((_session, 100));
            Assert.AreEqual(50, _session.Character.Dignity);

            await KillAsync((_session, 100));
            Assert.AreEqual(51, _session.Character.Dignity);
            PacketAssert.AreEqual(_session.Character.GenerateSayi(SayColorType.Red, Game18NConstString.DignityIncreased, 4, (short)1),
                _session.LastPackets.OfType<SayiPacket>().Single(p => p.Message == Game18NConstString.DignityIncreased));
        }

        [TestMethod]
        [DataRow((short)80)]
        [DataRow((short)120)]
        public async Task KillsStopAtTheImportedDignityMaximum(short maximum)
        {
            var player = _session.Character;
            player.Level = 25;
            player.Dignity = (short)(maximum - 1);
            player.Ladders = new LadderCatalog([], ClientLadders.DignityLevels(maximum));

            await KillAsync((_session, 100));
            await KillAsync((_session, 100));
            await KillAsync((_session, 100));

            Assert.AreEqual(maximum, player.Dignity);
            Assert.IsFalse(player.DignityHalfPoint);
            Assert.AreEqual(maximum, _session.LastPackets.OfType<FdPacket>().Single().Dignity);
        }

        [TestMethod]
        public async Task WithoutADignityMaximumKillsEarnNoHalfPoint()
        {
            _session.Character.Level = 25;
            _session.Character.Dignity = 50;
            _session.Character.Ladders = new LadderCatalog([], ClientLadders.DignityLevels(null));

            await KillAsync((_session, 100));

            Assert.AreEqual(50, _session.Character.Dignity);
            Assert.IsFalse(_session.Character.DignityHalfPoint);
            Assert.IsEmpty(_session.LastPackets.OfType<FdPacket>());
        }

        [TestMethod]
        [DataRow((byte)20, (short)50)]
        [DataRow((byte)30, (short)50)]
        [DataRow((byte)25, (short)100)]
        public async Task DignityStaysOnAWeakMonsterOrAFullBar(byte level, short dignity)
        {
            _session.Character.Level = level;
            _session.Character.Dignity = dignity;

            await KillAsync((_session, 100));
            await KillAsync((_session, 100));

            Assert.AreEqual(dignity, _session.Character.Dignity);
        }

        [TestMethod]
        public async Task TheSoulstoneBlessingGivesTheWornSpecialistHalfAsMuchAgain()
        {
            _session.Character.Level = 30;
            _session.Character.JobLevel = 30;
            WearSpecialist();
            _session.Character.Form = FormState.Specialist;
            var card = new CardDto { CardId = 146, Duration = 6001, SpecialistExperienceBonus = 50 };
            var cards = World.Freeze<Mock<ICardCatalog>>();
            cards.Setup(c => c.GetCard(146)).Returns(card);
            _service = World.Create<RewardService>();
            await KillAsync((_session, 100));
            var plain = (_spAwarded[_session.Character.CharacterId], _awarded[_session.Character.CharacterId]);

            await _buffs.ApplyStaticAsync(_session.Character, card, [], Duration.FromHours(1));
            await KillAsync((_session, 100));

            Assert.IsTrue(plain.Item1 > 0);
            Assert.AreEqual((plain.Item1 * 3 / 2, plain.Item2), (_spAwarded[_session.Character.CharacterId], _awarded[_session.Character.CharacterId]));
        }

        private void WearSpecialist()
        {
            var card = new SpecialistInstance(new Item
            {
                VNum = 901, Type = NoscorePocketType.Equipment, ItemType = ItemType.Specialist,
            }) { SpLevel = 20 };
            _session.Character.Hold(card, NoscorePocketType.Wear, (short)EquipmentType.Sp);
        }

        private void JoinGroup(params ClientSession[] members)
        {
            var group = new Group(GroupType.Group, World.SessionGroupFactory);
            foreach (var member in members)
            {
                member.Character.JoinGroup(group);
            }
        }

        private async Task<ClientSession> CreateMemberElsewhereAsync(bool sameTimeSpace)
        {
            var member = await World.CreateSessionAsync();
            JoinGroup(_session, member);
            foreach (var character in new[] { _session.Character, member.Character })
            {
                character.Level = 30;
                character.JobLevel = 30;
            }

            var here = _session.Character.MapInstanceId;
            var other = World.GetBaseMap(TestWorld.ShopMapId).MapInstanceId;
            await World.MapChangeService.ChangeMapInstanceAsync(member, other, 1, 1);
            World.Freeze<Mock<IScriptedInstanceService>>()
                .Setup(s => s.AreInOneRun(here, other)).Returns(sameTimeSpace);
            World.Inject(new InlineGameEvents<PartyKillExperienceElsewhereEvent>(handed =>
            {
                _handed.TrySetResult(handed);
                return Task.CompletedTask;
            }).Object);
            World.UseReal<IKillExperienceService, KillExperienceService>();
            _service = World.Create<RewardService>();
            return member;
        }

        private void WearBCards(params BCardDto[] bCards)
        {
            var equipment = new Mock<IEquipmentStatsService>();
            equipment.Setup(e => e.Resolve(It.IsAny<NosCore.GameObject.Ecs.Interfaces.IAliveEntity>()))
                .Returns(EquipmentStats.None with { BCards = bCards });
            World.Inject(equipment.Object);
            _service = World.Create<RewardService>();
        }

        private Task KillAsync(params (ClientSession Session, int Damage)[] hits)
        {
            var snapshot = new Dictionary<Entity, int>();
            foreach (var (session, damage) in hits)
            {
                snapshot[session.Character.Entity] = damage;
            }

            return _service.DistributeAsync(_monster, null, snapshot);
        }
    }
}
