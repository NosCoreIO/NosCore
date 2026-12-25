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
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using SkillPurchase = NosCore.GameObject.Services.SkillService.SkillPurchase;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Quicklist;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD.Steps;

namespace NosCore.GameObject.Tests.Services.SkillService
{
    [TestClass]
    public class SkillPurchaseTests
    {
        private TestWorld World;
        private NosCore.GameObject.Services.SkillService.SkillService _service;
        private ClientSession _session;
        private RememberingSkillDao _dao;

        private static readonly SkillDto Beginner = new()
            { SkillVNum = 20, SkillType = 0, CastId = 0, Price = 480, MinimumAdventurerLevel = 4 };
        private static readonly SkillDto Advanced = new()
            { SkillVNum = 21, SkillType = 0, CastId = 0, Price = 22500, MinimumAdventurerLevel = 25 };
        private static readonly SkillDto SwordsmanOnly = new()
            { SkillVNum = 70, SkillType = 0, CastId = 3, Price = 100, MinimumSwordmanLevel = 10 };
        private static readonly SkillDto PvpDamageBoost = new()
            { SkillVNum = 88, SkillType = 0, CastId = 19, Price = 500, MinimumAdventurerLevel = 10, MinimumLevelIsChampionLevel = true };
        private static readonly SkillDto Slash = new()
            { SkillVNum = 220, SkillType = 1, Class = 1, CastId = 0, LevelMinimum = 0 };
        private static readonly SkillDto StrongSlash = new()
            { SkillVNum = 310, SkillType = 2, Class = 1, CastId = 0, UpgradeSkill = 220, LevelMinimum = 10, Price = 11700 };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.Class = CharacterClassType.Swordsman;
            _session.Character.Level = 30;
            _session.Character.JobLevel = 20;
            _session.Character.Gold = 100_000;
            _dao = new RememberingSkillDao();
            var skills = new List<SkillDto> { Beginner, Advanced, SwordsmanOnly, PvpDamageBoost, Slash, StrongSlash,
                SlashUpgrade(311, 1), SlashUpgrade(312, 1), SlashUpgrade(313, 2) };
            _service = new NosCore.GameObject.Services.SkillService.SkillService(_dao, skills, new NosCore.GameObject.Services.SkillService.SkillCatalog(skills),
                new Mock<IBattleStatsProvider>().Object,
                World.Create<NosCore.GameObject.Services.ExperienceService.LevelService>(), new NosCore.Algorithm.SkillPointService.SkillPointService(),
                World.Create<SkillCastService>());
        }

        private void Know(SkillDto skill) =>
            _session.Character.Skills[skill.SkillVNum] = new CharacterSkill { SkillVNum = skill.SkillVNum, Skill = skill };

        private Game18NConstString? LastMessage() => _session.GetLastPacket<MsgiPacket>()?.Message;

        [TestMethod]
        public void WithheldSkillPointsAreNotAvailable()
        {
            var points = new NosCore.Algorithm.SkillPointService.SkillPointService();
            _session.Character.JobLevel = 80;
            Assert.AreEqual(200, _session.Character.RemainingSkillPoints(points));

            _session.Character.WithheldSkillPoints = 60;

            Assert.AreEqual(140, _session.Character.RemainingSkillPoints(points));
        }

        [TestMethod]
        public async Task APassiveIsLearnedAndPaidFor()
        {
            await _service.BuyAsync(_session.Character, Beginner);

            Assert.IsTrue(_session.Character.Skills.ContainsKey(20));
            Assert.AreEqual(100_000 - 480, _session.Character.Gold);
            await _service.SaveAsync(_session.Character);
            Assert.AreEqual(1, _dao.Rows.Count(r => r.SkillVNum == 20));
            TheChatSaysASkillWasLearned();
        }

        [TestMethod]
        public async Task ABoughtSkillShowsItsIconAndRefreshesTheQuickBar()
        {
            await _service.BuyAsync(_session.Character, Slash);

            PacketAssert.AreEqual(new IconPacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.VisualId,
                IconType = 0,
                IconParameter = Slash.SkillVNum
            }, _session.LastPackets.OfType<IconPacket>().Single());
            Assert.AreEqual(2, _session.LastPackets.OfType<QSlotPacket>().Count());
            TheChatSaysASkillWasLearned();
        }

        [TestMethod]
        public async Task ARefusedPurchaseShowsNoIcon()
        {
            _session.Character.Gold = 0;

            await _service.BuyAsync(_session.Character, Beginner);

            Assert.IsFalse(_session.LastPackets.OfType<IconPacket>().Any());
            Assert.IsFalse(_session.LastPackets.OfType<SayiPacket>().Any());
        }

        private void TheChatSaysASkillWasLearned()
        {
            PacketAssert.AreEqual(_session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.SkillLearned),
                _session.LastPackets.OfType<SayiPacket>().Single());
            Assert.IsFalse(_session.LastPackets.OfType<MsgiPacket>().Any(m => m.Message == Game18NConstString.SkillLearned));
        }

        [TestMethod]
        public async Task ALearnedPassiveRefreshesTheSheet()
        {
            await _service.BuyAsync(_session.Character, Beginner);

            Assert.AreEqual(1, _session.LastPackets.OfType<ScPacket>().Count());
        }

        [TestMethod]
        public async Task ARefusedPassiveChangesNoStat()
        {
            _session.Character.Gold = 0;

            await _service.BuyAsync(_session.Character, Beginner);

            Assert.IsFalse(_session.LastPackets.OfType<ScPacket>().Any());
        }

        [TestMethod]
        public async Task AStrongerPassiveReplacesTheWeakerOfItsKind()
        {
            await _service.BuyAsync(_session.Character, Beginner);
            await _service.BuyAsync(_session.Character, Advanced);

            CollectionAssert.AreEqual(new short[] { 21 }, _session.Character.Skills.Keys.Where(k => k < 200).ToList());
            await _service.SaveAsync(_session.Character);
            CollectionAssert.AreEqual(new short[] { 21 }, _dao.Rows.Select(r => r.SkillVNum).ToList());
        }

        [TestMethod]
        public async Task AWeakerPassiveIsRefusedOnceTheStrongerIsKnown()
        {
            Know(Advanced);

            await _service.BuyAsync(_session.Character, Beginner);

            Assert.IsFalse(_session.Character.Skills.ContainsKey(20));
            Assert.AreEqual(Game18NConstString.YouAlreadyKnowABetterSkill, LastMessage());
        }

        [TestMethod]
        public async Task APassiveNeedsItsLevel()
        {
            _session.Character.Level = 24;

            await _service.BuyAsync(_session.Character, Advanced);

            Assert.IsFalse(_session.Character.Skills.ContainsKey(21));
            Assert.AreEqual(100_000, _session.Character.Gold);
            Assert.AreEqual(Game18NConstString.YouCanNotLearnThat, LastMessage());
        }

        [TestMethod]
        public async Task AChampionPassiveNeedsTheChampionLevel()
        {
            _session.Character.HeroLevel = 9;

            await _service.BuyAsync(_session.Character, PvpDamageBoost);

            Assert.IsFalse(_session.Character.Skills.ContainsKey(88));
            Assert.AreEqual(100_000, _session.Character.Gold);
            Assert.AreEqual(Game18NConstString.HerolevelTooLowToLearnSkill, LastMessage());
        }

        [TestMethod]
        public async Task AChampionPassiveIsLearnedAtTheChampionLevel()
        {
            _session.Character.Level = 1;
            _session.Character.HeroLevel = 10;

            await _service.BuyAsync(_session.Character, PvpDamageBoost);

            Assert.IsTrue(_session.Character.Skills.ContainsKey(88));
            Assert.AreEqual(99_500, _session.Character.Gold);
        }

        [TestMethod]
        public async Task ABookTeachesItsPassiveForFree()
        {
            _session.Character.HeroLevel = 10;

            Assert.IsTrue(await _service.LearnFromBookAsync(_session.Character, 88, 0));

            Assert.IsTrue(_session.Character.Skills.ContainsKey(88));
            Assert.AreEqual(100_000, _session.Character.Gold);
            Assert.AreEqual(Game18NConstString.SkillLearned, LastMessage());
        }

        [TestMethod]
        public async Task ABookIsRefusedBelowTheChampionLevel()
        {
            _session.Character.HeroLevel = 9;

            Assert.IsFalse(await _service.LearnFromBookAsync(_session.Character, 88, 0));

            Assert.IsFalse(_session.Character.Skills.ContainsKey(88));
            Assert.AreEqual(Game18NConstString.HerolevelTooLowToLearnSkill, LastMessage());
        }

        [TestMethod]
        public async Task ABookThatAsksForMoreThanItsSkillIsRefusedBelowItsOwnLevel()
        {
            _session.Character.HeroLevel = 10;

            Assert.IsFalse(await _service.LearnFromBookAsync(_session.Character, 88, 11));

            Assert.IsFalse(_session.Character.Skills.ContainsKey(88));
            Assert.AreEqual(Game18NConstString.HerolevelTooLowToLearnSkill, LastMessage());
        }

        [TestMethod]
        public async Task ABookTeachesAtItsOwnLevel()
        {
            _session.Character.HeroLevel = 11;

            Assert.IsTrue(await _service.LearnFromBookAsync(_session.Character, 88, 11));

            Assert.IsTrue(_session.Character.Skills.ContainsKey(88));
        }

        [TestMethod]
        public async Task ABookCannotTeachAClassSkill()
        {
            Assert.IsFalse(await _service.LearnFromBookAsync(_session.Character, 220, 0));

            Assert.IsFalse(_session.Character.Skills.ContainsKey(220));
        }

        [TestMethod]
        public async Task AClassPassiveUsesItsClassLevel()
        {
            await _service.BuyAsync(_session.Character, SwordsmanOnly);
            Assert.IsTrue(_session.Character.Skills.ContainsKey(70));

            _session.Character.Skills.Clear();
            _session.Character.Class = CharacterClassType.Archer;
            await _service.BuyAsync(_session.Character, SwordsmanOnly);
            Assert.IsFalse(_session.Character.Skills.ContainsKey(70));
        }

        [TestMethod]
        public async Task ASkillCostsItsPrice()
        {
            _session.Character.Gold = 479;

            await _service.BuyAsync(_session.Character, Beginner);

            Assert.IsFalse(_session.Character.Skills.ContainsKey(20));
            Assert.AreEqual(479, _session.Character.Gold);
            Assert.AreEqual(Game18NConstString.NotEnoughGold, LastMessage());
        }

        [TestMethod]
        public async Task AKnownSkillIsNotSoldTwice()
        {
            Know(Beginner);

            await _service.BuyAsync(_session.Character, Beginner);

            Assert.AreEqual(100_000, _session.Character.Gold);
            Assert.AreEqual(Game18NConstString.YouAlreadyKnowThisSkill, LastMessage());
        }

        [TestMethod]
        public async Task AnUpgradeNeedsItsBaseSkill()
        {
            await _service.BuyAsync(_session.Character, StrongSlash);
            Assert.AreEqual(Game18NConstString.YouNeedBaseSkill, LastMessage());

            Know(Slash);
            await _service.BuyAsync(_session.Character, StrongSlash);
            Assert.IsTrue(_session.Character.Skills.ContainsKey(310));
        }

        [TestMethod]
        public async Task ASkillGivenAtCreationLeavesTheCpForOthers()
        {
            var given = new SkillDto { SkillVNum = 220, SkillType = 1, Class = 1, CastId = 0, CpCost = 80 };
            _session.Character.Skills[given.SkillVNum] = new CharacterSkill { SkillVNum = given.SkillVNum, Skill = given, IsStarterSkill = true };

            await _service.BuyAsync(_session.Character, Costing(80));

            Assert.IsTrue(_session.Character.Skills.ContainsKey(310));
        }

        [TestMethod]
        public async Task AClassSkillNeedsTheCpLeft()
        {
            // A job level 20 Swordsman has 80 CP; the known Slash spends 10 of them.
            Know(new SkillDto { SkillVNum = 220, SkillType = 1, Class = 1, CastId = 0, CpCost = 10 });

            await _service.BuyAsync(_session.Character, Costing(71));
            Assert.IsFalse(_session.Character.Skills.ContainsKey(310));
            Assert.AreEqual(Game18NConstString.NotEnoughCp, LastMessage());

            await _service.BuyAsync(_session.Character, Costing(70));
            Assert.IsTrue(_session.Character.Skills.ContainsKey(310));
        }

        private static SkillDto Costing(byte cp) => new()
            { SkillVNum = 310, SkillType = 2, Class = 1, CastId = 0, UpgradeSkill = 220, LevelMinimum = 10, Price = 11700, CpCost = cp };

        [TestMethod]
        public async Task APassiveCostsNoCp()
        {
            _session.Character.JobLevel = 1;

            await _service.BuyAsync(_session.Character,
                new SkillDto { SkillVNum = 20, SkillType = 0, CastId = 0, Price = 480, MinimumAdventurerLevel = 4, CpCost = 50 });

            Assert.IsTrue(_session.Character.Skills.ContainsKey(20));
        }

        [TestMethod]
        public async Task NoSkillIsSoldWhileAKnownSkillCoolsDown()
        {
            _session.Character.Skills[Slash.SkillVNum] = new CharacterSkill
            {
                SkillVNum = Slash.SkillVNum,
                Skill = new SkillDto { SkillVNum = 220, SkillType = 1, Class = 1, CastId = 0, Cooldown = 100 },
                LastUse = World.Clock.GetCurrentInstant()
            };

            await _service.BuyAsync(_session.Character, Beginner);

            Assert.IsFalse(_session.Character.Skills.ContainsKey(20));
            Assert.AreEqual(100_000, _session.Character.Gold);
            Assert.AreEqual(Game18NConstString.CanNotLearnSkillOnCooldown, LastMessage());
        }

        [TestMethod]
        public async Task NoSkillIsSoldWhileACastWindsUp()
        {
            _session.Character.CastEndsAt = World.Clock.GetCurrentInstant().Plus(NodaTime.Duration.FromSeconds(1));

            await _service.BuyAsync(_session.Character, Beginner);

            Assert.IsFalse(_session.Character.Skills.ContainsKey(20));
            Assert.AreEqual(Game18NConstString.CanNotLearnSkillWhileCasting, LastMessage());
        }

        [TestMethod]
        public async Task ABookIgnoresCooldowns()
        {
            _session.Character.HeroLevel = 10;
            _session.Character.Skills[Slash.SkillVNum] = new CharacterSkill
            {
                SkillVNum = Slash.SkillVNum,
                Skill = new SkillDto { SkillVNum = 220, SkillType = 1, Class = 1, CastId = 0, Cooldown = 100 },
                LastUse = World.Clock.GetCurrentInstant()
            };

            Assert.IsTrue(await _service.LearnFromBookAsync(_session.Character, 88, 0));
        }

        private static SkillDto SlashUpgrade(short vnum, short upgradeType, byte cp = 0) => new()
        {
            SkillVNum = vnum, SkillType = 2, Class = 1, CastId = 0, UpgradeSkill = 220, UpgradeType = upgradeType,
            LevelMinimum = 10, Price = 1000, CpCost = cp
        };

        [TestMethod]
        public async Task ASecondUpgradeOfTheSameKindWaitsForTheReplaceAnswer()
        {
            Know(Slash);
            Know(SlashUpgrade(311, 1));

            Assert.AreEqual(SkillPurchase.AsksToReplace, await _service.BuyAsync(_session.Character, SlashUpgrade(312, 1)));

            Assert.IsTrue(_session.Character.Skills.ContainsKey(311));
            Assert.IsFalse(_session.Character.Skills.ContainsKey(312));
            Assert.AreEqual(100_000, _session.Character.Gold);
        }

        [TestMethod]
        public async Task AnAgreedReplacementForgetsTheOldUpgrade()
        {
            Know(Slash);
            await _service.BuyAsync(_session.Character, SlashUpgrade(311, 1));

            Assert.AreEqual(SkillPurchase.Learned, await _service.BuyAsync(_session.Character, SlashUpgrade(312, 1), replace: true));

            Assert.IsFalse(_session.Character.Skills.ContainsKey(311));
            Assert.IsTrue(_session.Character.Skills.ContainsKey(312));
            Assert.AreEqual(100_000 - 2000, _session.Character.Gold);
        }

        [TestMethod]
        public async Task UpgradesOfDifferentKindsAreKeptTogether()
        {
            Know(Slash);
            Know(SlashUpgrade(311, 1));

            Assert.AreEqual(SkillPurchase.Learned, await _service.BuyAsync(_session.Character, SlashUpgrade(313, 2)));

            Assert.IsTrue(_session.Character.Skills.ContainsKey(311));
            Assert.IsTrue(_session.Character.Skills.ContainsKey(313));
        }

        [TestMethod]
        public async Task TheReplacedUpgradeGivesItsCpBack()
        {
            // 80 CP at job level 20: the known upgrade spends 75 of them.
            Know(Slash);
            Know(SlashUpgrade(311, 1, cp: 75));

            Assert.AreEqual(SkillPurchase.Learned,
                await _service.BuyAsync(_session.Character, SlashUpgrade(312, 1, cp: 80), replace: true));
        }

        [TestMethod]
        public async Task AnotherClassSkillCannotBeBought()
        {
            _session.Character.Class = CharacterClassType.Archer;

            await _service.BuyAsync(_session.Character, Slash);

            Assert.IsFalse(_session.Character.Skills.ContainsKey(220));
            Assert.AreEqual(Game18NConstString.YouCanNotLearnThat, LastMessage());
        }
    }
}
