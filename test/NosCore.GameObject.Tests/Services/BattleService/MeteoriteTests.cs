//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // Meteor Storm carries type 83 subtype 4 with 5, scaled and divided by level: ten meteorites plus one per
    // five levels, of two kinds drawn by weight, each falling once with the one skill it owns.
    [TestClass]
    public class MeteoriteTests
    {
        private const short MeteorStorm = 1331;
        private const short FirstMeteorite = 2352;
        private const short SecondMeteorite = 2353;
        private const short FirstStrike = 1336;
        private const short SecondStrike = 1337;
        private const short AimX = 2;
        private const short AimY = 2;

        private TestWorld World;
        private ClientSession _session;
        private MapInstance _map;
        private Mock<IRandomProvider> _random;
        private Mock<IBattleService> _battle;
        private MonsterComponentBundle _meteorite;

        private PlayerComponentBundle Player => _session.Character;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _map = Player.MapInstance;
            var player = Player;
            player.Level = 76;

            World.Inject(new List<NpcMonsterDto>
            {
                new() { NpcMonsterVNum = FirstMeteorite, MaxHp = 100, Level = 99, IsHostile = true, DisappearAfterHitting = true },
                new() { NpcMonsterVNum = SecondMeteorite, MaxHp = 100, Level = 99, IsHostile = true, DisappearAfterHitting = true },
            });
            World.UseReal<INpcMonsterCatalog, NpcMonsterCatalog>();
            World.Inject(new List<NpcMonsterSkillDto>
            {
                new() { NpcMonsterSkillId = 1, NpcMonsterVNum = FirstMeteorite, SkillVNum = FirstStrike },
                new() { NpcMonsterSkillId = 2, NpcMonsterVNum = SecondMeteorite, SkillVNum = SecondStrike },
            });
            World.UseReal<INpcCombatCatalog, NpcCombatCatalog>();
            World.Inject(new List<SkillDto>
            {
                new() { SkillVNum = FirstStrike, CastEffect = -1, TargetRange = 1 },
                new() { SkillVNum = SecondStrike, CastEffect = -1, TargetRange = 2 },
            });
            World.UseReal<ISkillCatalog, SkillCatalog>();
            World.Inject(new List<SkillSummonDto>
            {
                new() { SkillSummonId = 1, SkillVNum = MeteorStorm, NpcMonsterVNum = FirstMeteorite, Weight = 7 },
                new() { SkillSummonId = 2, SkillVNum = MeteorStorm, NpcMonsterVNum = SecondMeteorite, Weight = 3 },
            });
            _random = World.Freeze<Mock<IRandomProvider>>();
            _random.Setup(r => r.Next(1, 6)).Returns(3);
            _random.Setup(r => r.Next(0, 2)).Returns(1);
            _random.Setup(r => r.Next(1150, 8101)).Returns(2000);
            World.UseReal<ISummonService, SummonService>();
            _battle = new Mock<IBattleService>();
        }

        [TestMethod]
        public async Task TheStormDropsTenMeteoritesAndOnePerFiveLevels()
        {
            await new Spec("A level 76 caster drops 25 meteorites around the aimed cell, on its side")
                .Given(TheWeightRollIs_, 2)
                .WhenAsync(ThePlayerCastsTheStorm)
                .Then(_MeteoritesShouldHaveLanded, 25)
                .And(TheMeteoritesShouldStandOffTheAimedRowAndColumn)
                .And(TheMeteoritesShouldFightForThePlayer)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheKindIsDrawnByWeight()
        {
            await new Spec("A weight roll past the first kind's seven draws the second kind, which falls with its own skill")
                .Given(TheWeightRollIs_, 7)
                .WhenAsync(ThePlayerCastsTheStorm)
                .Then(EveryMeteoriteShouldBe_FallingWith_, SecondMeteorite, SecondStrike)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillWithoutTheCardDropsNothing()
        {
            await new Spec("A skill aimed at a cell without the meteorite card drops nothing")
                .WhenAsync(ThePlayerCastsASkillWithoutTheCard)
                .Then(_MeteoritesShouldHaveLanded, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMeteoriteStaysStillUntilItsTime()
        {
            await new Spec("A meteorite does nothing until its fall time comes")
                .GivenAsync(AMeteoriteLanded)
                .WhenAsync(TheMeteoriteTakesItsTurn)
                .Then(TheMeteoriteShouldNotHaveStruck)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMeteoriteStrikesAroundItselfWhenItFalls()
        {
            await new Spec("Two seconds after landing the meteorite strikes around itself with its own skill")
                .GivenAsync(AMeteoriteLanded)
                .And(_MillisecondsPass, 2000)
                .WhenAsync(TheMeteoriteTakesItsTurn)
                .Then(TheMeteoriteShouldHaveStruckWith_, FirstStrike)
                .ExecuteAsync();
        }

        private void TheWeightRollIs_(int roll) => _random.Setup(r => r.Next(0, 10)).Returns(roll);

        private Task ThePlayerCastsTheStorm() => World.Create<ISummonService>().DropMeteoritesAsync(Player, MeteorStorm,
            new[]
            {
                new BCardDto
                {
                    Type = BCardType.CardType.MeteoriteTeleport, SubType = 41, FirstData = 5, IsLevelScaled = true,
                    IsLevelDivided = true, AppliesToCaster = true,
                },
            }, AimX, AimY);

        private Task ThePlayerCastsASkillWithoutTheCard() =>
            World.Create<ISummonService>().DropMeteoritesAsync(Player, MeteorStorm, [], AimX, AimY);

        private async Task AMeteoriteLanded()
        {
            TheWeightRollIs_(0);
            await ThePlayerCastsTheStorm();
            _meteorite = Meteorites().First();
        }

        private void _MillisecondsPass(int milliseconds) => World.Clock.Advance(Duration.FromMilliseconds(milliseconds));

        private Task TheMeteoriteTakesItsTurn() => new MonsterAi(_battle.Object, World.Create<AggroService>(),
            World.Create<GameObject.Services.PathfindingService.PathfindingService>(), World.SessionRegistry,
            World.DistanceCalculator, World.Create<INpcCombatCatalog>(), new Mock<IRandomProvider>().Object,
            new Mock<IMonsterChatterService>().Object, World.Clock, World.Create<ISkillCatalog>(),
            World.Create<BuffService>(), NullLogger<MonsterAi>.Instance, new Mock<ILogLanguageLocalizer<LogLanguageKey>>().Object)
            .TickAsync(_meteorite);

        private List<MonsterComponentBundle> Meteorites() => _map.EnumerateMonsters()
            .Where(m => m.VNum is FirstMeteorite or SecondMeteorite).ToList();

        private void _MeteoritesShouldHaveLanded(int count) => Assert.AreEqual(count, Meteorites().Count);

        private void TheMeteoritesShouldStandOffTheAimedRowAndColumn() =>
            Assert.IsTrue(Meteorites().All(m => m.PositionX != AimX && m.PositionY != AimY
                && System.Math.Abs(m.PositionX - AimX) <= 5 && System.Math.Abs(m.PositionY - AimY) <= 5));

        private void TheMeteoritesShouldFightForThePlayer() =>
            Assert.IsTrue(Meteorites().All(m => m.FightsForPlayers() && m.CreditedHandle() == Player.Entity));

        private void EveryMeteoriteShouldBe_FallingWith_(short vnum, short skill) =>
            Assert.IsTrue(Meteorites().All(m => m.VNum == vnum
                && _map.EcsWorld.TryGetComponent<FallingMeteoriteComponent>(m.Entity)?.SkillVNum == skill));

        private void TheMeteoriteShouldNotHaveStruck() =>
            _battle.Verify(b => b.StrikeAroundItselfAsync(It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()), Times.Never);

        private void TheMeteoriteShouldHaveStruckWith_(short skill) =>
            _battle.Verify(b => b.StrikeAroundItselfAsync(_meteorite, It.Is<HitArguments>(a => a.Skill != null && a.Skill.SkillVNum == skill)),
                Times.Once);
    }
}
