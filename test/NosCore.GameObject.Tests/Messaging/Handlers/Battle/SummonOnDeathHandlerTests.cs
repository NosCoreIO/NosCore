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
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Ecs.Extensions;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Battle
{
    [TestClass]
    public class SummonOnDeathHandlerTests
    {
        private const short PodVnum = 45;
        private const short PiiVnum = 36;

        private TestWorld World;
        private MapInstance _map;
        private readonly Mock<INpcCombatCatalog> _catalog = new();
        private readonly Mock<IRandomProvider> _random = new();
        private readonly List<NpcMonsterDto> _npcMonsters = new()
        {
            new NpcMonsterDto { NpcMonsterVNum = PodVnum, MaxHp = 100, Level = 5, IsHostile = true, CanWalk = true },
            new NpcMonsterDto { NpcMonsterVNum = PiiVnum, MaxHp = 50, Level = 3, IsHostile = true, CanWalk = true },
        };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _map = World.GetBaseMap(0);
            _map.LoadMonsters(
                new List<MapMonsterDto> { new() { MapMonsterId = 200, MapId = 0, MapX = 4, MapY = 2, VNum = PodVnum } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(_npcMonsters));
        }

        [TestMethod]
        public async Task ADeathSummonCardSpawnsItsMonstersWhereTheBearerDied()
        {
            DeathCards(new BCardDto { Type = BCardType.CardType.Summons, SubType = 11, FirstData = 2, SecondData = PiiVnum });

            await Handler().Handle(new EntityDiedEvent(Pod(), null));

            var summoned = _map.EnumerateMonsters().Where(m => m.NpcMonster?.NpcMonsterVNum == PiiVnum).ToList();
            Assert.AreEqual(2, summoned.Count);
            Assert.IsTrue(summoned.All(m => m.PositionX == 4 && m.PositionY == 2));
        }

        [TestMethod]
        public async Task AChanceSummonOnlySpawnsWhenTheRollIsUnderTheChance()
        {
            DeathCards(new BCardDto { Type = BCardType.CardType.Summons, SubType = 12, FirstData = 20, SecondData = PiiVnum });

            _random.Setup(r => r.Next(0, 100)).Returns(20);
            await Handler().Handle(new EntityDiedEvent(Pod(), null));
            Assert.AreEqual(1, _map.EnumerateMonsters().Count());

            _random.Setup(r => r.Next(0, 100)).Returns(19);
            await Handler().Handle(new EntityDiedEvent(Pod(), null));
            Assert.AreEqual(2, _map.EnumerateMonsters().Count());
        }

        [TestMethod]
        public async Task ASkillSummonCardSpawnsItsMonstersOnTheCaster()
        {
            await Summons().SummonAsync(Pod(),
                new[] { new BCardDto { Type = BCardType.CardType.Summons, SubType = 21, FirstData = 3, SecondData = PiiVnum } });

            var summoned = _map.EnumerateMonsters().Where(m => m.NpcMonster?.NpcMonsterVNum == PiiVnum).ToList();
            Assert.AreEqual(3, summoned.Count);
            Assert.IsTrue(summoned.All(m => m.PositionX == 4 && m.PositionY == 2));
        }

        [TestMethod]
        public async Task ASummonSkillCallsEachAddOnItsOwnRoll()
        {
            _random.SetupSequence(r => r.Next(0, 100)).Returns(69).Returns(70);

            await Summons().SummonAsync(Pod(), new[]
            {
                new BCardDto { Type = BCardType.CardType.SummonSkill, SubType = 11, FirstData = 70, SecondData = PiiVnum },
                new BCardDto { Type = BCardType.CardType.SummonSkill, SubType = 21, FirstData = 70, SecondData = PodVnum },
            });

            Assert.AreEqual(1, _map.EnumerateMonsters().Count(m => m.NpcMonster?.NpcMonsterVNum == PiiVnum));
            Assert.AreEqual(1, _map.EnumerateMonsters().Count(m => m.NpcMonster?.NpcMonsterVNum == PodVnum));
        }

        [TestMethod]
        public async Task ASecondSummonSkillCardAlsoCallsItsAdd()
        {
            _random.Setup(r => r.Next(0, 100)).Returns(0);

            await Summons().SummonAsync(Pod(),
                new[] { new BCardDto { Type = BCardType.CardType.SummonSkill, SubType = 21, FirstData = 100, SecondData = PiiVnum } });

            Assert.AreEqual(1, _map.EnumerateMonsters().Count(m => m.NpcMonster?.NpcMonsterVNum == PiiVnum));
        }

        [TestMethod]
        public async Task ASummonAmongTheAlwaysActiveCardsDoesNotFireOnDeath()
        {
            DeathCards(new BCardDto { Type = BCardType.CardType.Summons, SubType = 21, FirstData = 1, SecondData = PiiVnum, Slot = 0 });

            await Handler().Handle(new EntityDiedEvent(Pod(), null));

            Assert.AreEqual(0, _map.EnumerateMonsters().Count(m => m.NpcMonster?.NpcMonsterVNum == PiiVnum));
        }

        [TestMethod]
        public async Task AMonsterThatCallsWhenItAttacksCallsAHostileOneInsteadOfStriking()
        {
            DeathCards(new BCardDto { Type = BCardType.CardType.Summons, SubType = 21, FirstData = 1, SecondData = PiiVnum, Slot = 0 });

            Assert.IsTrue(await Summons().SummonInsteadOfStrikingAsync(Pod()));

            Assert.IsTrue(_map.EnumerateMonsters().Single(m => m.NpcMonster?.NpcMonsterVNum == PiiVnum).IsHostile);
        }

        [TestMethod]
        public async Task AMonsterInAModeOfDirectDamageStrikes()
        {
            DeathCards(new BCardDto { Type = BCardType.CardType.Summons, SubType = 21, FirstData = 1, SecondData = PiiVnum, Slot = 0 });
            _catalog.Setup(c => c.GetModeBCards(PodVnum)).Returns(new[]
            {
                new BCardDto { Type = BCardEffect.ModeDirectDamage.Type(), SubType = BCardEffect.ModeDirectDamage.SubType(), FirstData = 1 },
            });
            var pod = Pod();
            pod.Morph = 482;

            Assert.IsFalse(await Summons().SummonInsteadOfStrikingAsync(pod));

            Assert.AreEqual(1, _map.EnumerateMonsters().Count());
        }

        [TestMethod]
        public async Task ABeehiveSendsBeesWhenItIsHit()
        {
            _random.SetupSequence(r => r.Next(0, 100)).Returns(39).Returns(40);
            var bees = new BCardDto
            {
                NpcMonsterVNum = PodVnum, Type = BCardType.CardType.Summons, SubType = 22, FirstData = 40, SecondData = PiiVnum,
            };

            await Summons().SummonOnDefenceAsync(Pod(), new[] { bees });
            await Summons().SummonOnDefenceAsync(Pod(), new[] { bees });

            Assert.AreEqual(1, _map.EnumerateMonsters().Count(m => m.NpcMonster?.NpcMonsterVNum == PiiVnum));
        }

        [TestMethod]
        public async Task SummonsSpreadOverWalkableCellsAroundTheSource()
        {
            _random.SetupSequence(r => r.Next(-3, 4)).Returns(2).Returns(2).Returns(-3).Returns(0);

            await Summons().SummonAsync(Pod(),
                new[] { new BCardDto { Type = BCardType.CardType.Summons, SubType = 21, FirstData = 2, SecondData = PiiVnum } });

            var cells = _map.EnumerateMonsters().Where(m => m.NpcMonster?.NpcMonsterVNum == PiiVnum)
                .Select(m => (m.PositionX, m.PositionY)).OrderBy(c => c).ToList();
            CollectionAssert.AreEqual(new[] { ((short)4, (short)2), ((short)6, (short)4) }, cells);
        }

        [TestMethod]
        public async Task AScriptSetsHowFarAMonstersSummonsMayAppear()
        {
            var caster = Pod();
            caster.SummonSpread = 1;
            _random.SetupSequence(r => r.Next(-1, 2)).Returns(1).Returns(-1);

            await Summons().SummonAsync(caster,
                new[] { new BCardDto { Type = BCardType.CardType.Summons, SubType = 21, FirstData = 1, SecondData = PiiVnum } });

            var summoned = _map.EnumerateMonsters().Single(m => m.NpcMonster?.NpcMonsterVNum == PiiVnum);
            Assert.AreEqual(((short)5, (short)1), (summoned.PositionX, summoned.PositionY));
        }

        [TestMethod]
        public async Task OtherDeathCardsSummonNothing()
        {
            DeathCards(new BCardDto { Type = BCardType.CardType.SpecialEffects, SubType = 11, FirstData = 10 });

            await Handler().Handle(new EntityDiedEvent(Pod(), null));

            Assert.AreEqual(1, _map.EnumerateMonsters().Count());
        }

        [TestMethod]
        public async Task AMonsterHitWithADefenceSummonCardCallsOneOrTwoMonsters()
        {
            DeathCards(
                new BCardDto { Type = BCardEffect.SummonMonsterOnDefence.Type(), SubType = BCardEffect.SummonMonsterOnDefence.SubType(), FirstData = 10, SecondData = PiiVnum },
                new BCardDto { Type = BCardEffect.SummonTwoMonstersOnDefence.Type(), SubType = BCardEffect.SummonTwoMonstersOnDefence.SubType(), FirstData = 5, SecondData = PiiVnum });
            _random.SetupSequence(r => r.Next(0, 100)).Returns(9).Returns(5);

            await DefenceHandler().Handle(new EntityDamagedEvent(Pod(), Pod(), 10, false, 90, 100));

            Assert.AreEqual(1, _map.EnumerateMonsters().Count(m => m.NpcMonster?.NpcMonsterVNum == PiiVnum));

            _random.SetupSequence(r => r.Next(0, 100)).Returns(50).Returns(4);
            await DefenceHandler().Handle(new EntityDamagedEvent(Pod(), Pod(), 10, false, 80, 90));

            Assert.AreEqual(3, _map.EnumerateMonsters().Count(m => m.NpcMonster?.NpcMonsterVNum == PiiVnum));
        }

        [TestMethod]
        public async Task AKillingBlowSummonsNothingOnDefence()
        {
            DeathCards(new BCardDto { Type = BCardEffect.SummonMonsterOnDefence.Type(), SubType = BCardEffect.SummonMonsterOnDefence.SubType(), FirstData = 100, SecondData = PiiVnum });

            await DefenceHandler().Handle(new EntityDamagedEvent(Pod(), Pod(), 100, true, 0, 100));

            Assert.AreEqual(1, _map.EnumerateMonsters().Count());
        }

        [TestMethod]
        public async Task ArmourWithADefenceSummonCardCallsAMonsterOnTheWearersSideForTwentySeconds()
        {
            var session = await World.CreateSessionAsync();
            session.Character.Level = 60;
            var wearer = session.Character;
            wearer.BuffState().NotNull()[1] = new BuffInstance(1, BuffType.Good, null, Instant.MinValue, Instant.MaxValue,
                [new BCardDto { Type = BCardEffect.SummonMonsterOnDefence.Type(), SubType = BCardEffect.SummonMonsterOnDefence.SubType(), FirstData = 2, SecondData = PiiVnum }]);
            _random.SetupSequence(r => r.Next(0, 100)).Returns(2).Returns(1);

            await DefenceHandler().Handle(new EntityDamagedEvent(Pod(), wearer, 10, false, 90, 100));
            Assert.IsFalse(Helpers(wearer).Any());

            await DefenceHandler().Handle(new EntityDamagedEvent(Pod(), wearer, 10, false, 80, 90));

            var helper = Helpers(wearer).Single();
            Assert.IsTrue(helper.FightsForPlayers());
            Assert.AreEqual(60, helper.Level);
            Assert.AreEqual(World.Clock.GetCurrentInstant() + Duration.FromSeconds(20), helper.Summon()?.DisappearsAt);
        }

        private static List<MonsterComponentBundle> Helpers(PlayerComponentBundle wearer) =>
            wearer.MapInstance.EnumerateMonsters().Where(m => m.NpcMonster?.NpcMonsterVNum == PiiVnum).ToList();

        private SummonOnDefenceHandler DefenceHandler()
        {
            var summons = Summons();
            World.Inject<ILastingEffectService>(World.Create<LastingEffectService>());
            World.Inject<IBuffService>(World.Create<BuffService>());
            return new(summons, World.Create<HeldEffectService>());
        }

        private SummonOnDeathHandler Handler() => new(_catalog.Object, Summons());

        private SummonService Summons()
        {
            World.Inject<INpcMonsterCatalog>(new NpcMonsterCatalog(_npcMonsters));
            World.Inject<INpcCombatCatalog>(_catalog.Object);
            World.Inject<IRandomProvider>(_random.Object);
            return World.Create<SummonService>();
        }

        private MonsterComponentBundle Pod() => _map.EnumerateMonsters().Single(m => m.NpcMonster?.NpcMonsterVNum == PodVnum);

        private void DeathCards(params BCardDto[] cards) =>
            _catalog.Setup(c => c.GetNpcBCards(PodVnum)).Returns(cards);
    }
}
