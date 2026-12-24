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
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // BCard 38/1 and 38/2 on a monster's CARD row: "Summons %s of %s monsters when MP reaches 0".
    [TestClass]
    public class SummonOnMpDepletedTests
    {
        private const short EggVnum = 797;
        private const short HatchlingVnum = 36;
        private static readonly CardDto ManaDrain = new() { CardId = 228, Duration = 200 };

        private TestWorld World;
        private ClientSession Session;
        private MonsterComponentBundle Egg;
        private int Called;
        private readonly Mock<INpcCombatCatalog> Catalog = new();
        private readonly Mock<IRandomProvider> Random = new();
        private readonly List<NpcMonsterDto> NpcMonsters = new()
        {
            new NpcMonsterDto { NpcMonsterVNum = EggVnum, Level = 10, MaxHp = 5000, MaxMp = 1000 },
            new NpcMonsterDto { NpcMonsterVNum = HatchlingVnum, Level = 3, MaxHp = 50, IsHostile = true, CanWalk = true },
        };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            World.Inject(NpcMonsters);
            World.UseReal<INpcMonsterCatalog, NpcMonsterCatalog>();
            World.Inject<INpcCombatCatalog>(Catalog.Object);
            World.Inject<IRandomProvider>(Random.Object);
            World.UseReal<ISummonService, SummonService>();
            World.Inject(new InlineGameEvents<MpDepletedEvent>(World.Create<SummonOnMpDepletedHandler>().Handle).Object);
        }

        [TestMethod]
        public async Task DrainingTheLastMpOutOfAMonsterSummonsItsMonsters()
        {
            await new Spec("A monster whose CARD row summons 2 monsters when its MP reaches 0 calls them when Mana Drain empties it")
                .Given(AnEggThatSummons_When_, Card(BCardEffect.CountSummon, 2, HatchlingVnum))
                .And(TheEggHas_Mp, 3)
                .WhenAsync(ManaDrainTakes_MpEveryStepFor_Steps, 3, 1)
                .Then(TheEggShouldHave_Mp, 0)
                .And(_HatchlingsShouldBeOnTheMap, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ItsTimeSpaceLearnsHowManyItCalled()
        {
            await new Spec("The monsters it called are reported, so that a time-space's room waits for them")
                .Given(AnEggThatSummons_When_, Card(BCardEffect.CountSummon, 2, HatchlingVnum))
                .WhenAsync(TheEggRunsOutOfMp)
                .Then(_MonstersShouldBeReportedAsCalled, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MpThatIsNotEmptiedSummonsNothing()
        {
            await new Spec("A drain that leaves the monster some MP summons nothing")
                .Given(AnEggThatSummons_When_, Card(BCardEffect.CountSummon, 2, HatchlingVnum))
                .And(TheEggHas_Mp, 4)
                .WhenAsync(ManaDrainTakes_MpEveryStepFor_Steps, 3, 1)
                .Then(TheEggShouldHave_Mp, 1)
                .And(_HatchlingsShouldBeOnTheMap, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonsterAlreadyOutOfMpSummonsOnlyOnce()
        {
            await new Spec("Once its MP is at 0, further drain steps call nobody else")
                .Given(AnEggThatSummons_When_, Card(BCardEffect.CountSummon, 1, HatchlingVnum))
                .And(TheEggHas_Mp, 3)
                .WhenAsync(ManaDrainTakes_MpEveryStepFor_Steps, 3, 3)
                .Then(_HatchlingsShouldBeOnTheMap, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheChanceVariantSummonsOnlyWhenTheRollIsUnderTheChance()
        {
            await new Spec("With 38/2 at 50%, a roll of 49 calls the monster")
                .Given(AnEggThatSummons_When_, Card(BCardEffect.CountSummonChance, 50, HatchlingVnum))
                .And(TheRollIs_, 49)
                .And(TheEggHas_Mp, 3)
                .WhenAsync(ManaDrainTakes_MpEveryStepFor_Steps, 3, 1)
                .Then(_HatchlingsShouldBeOnTheMap, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheChanceVariantSummonsNothingOnAMissedRoll()
        {
            await new Spec("With 38/2 at 50%, a roll of 50 calls nobody")
                .Given(AnEggThatSummons_When_, Card(BCardEffect.CountSummonChance, 50, HatchlingVnum))
                .And(TheRollIs_, 50)
                .And(TheEggHas_Mp, 3)
                .WhenAsync(ManaDrainTakes_MpEveryStepFor_Steps, 3, 1)
                .Then(_HatchlingsShouldBeOnTheMap, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADeathSummonCardDoesNotFireWhenMpRunsOut()
        {
            await new Spec("A card that summons on death is left for the death")
                .Given(AnEggThatSummons_When_, Card(BCardEffect.SummonsSummonUponDeath, 2, HatchlingVnum))
                .And(TheEggHas_Mp, 3)
                .WhenAsync(ManaDrainTakes_MpEveryStepFor_Steps, 3, 1)
                .Then(_HatchlingsShouldBeOnTheMap, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOnHitManaLeechThatEmptiesTheMonsterAlsoSummons()
        {
            await new Spec("A hit that leeches the last of the monster's MP calls its monsters")
                .Given(AnEggThatSummons_When_, Card(BCardEffect.CountSummon, 2, HatchlingVnum))
                .And(TheEggHas_Mp, 3)
                .WhenAsync(AHitLeeches_Mp, 5)
                .Then(TheEggShouldHave_Mp, 0)
                .And(_HatchlingsShouldBeOnTheMap, 2)
                .ExecuteAsync();
        }

        private static BCardDto Card(BCardEffect effect, int first, int second, int third = 0) => new()
        {
            Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second, ThirdData = third,
            NpcMonsterVNum = EggVnum, Slot = 1,
        };

        private void AnEggThatSummons_When_(BCardDto card)
        {
            Catalog.Setup(c => c.GetNpcBCards(EggVnum)).Returns(new[] { card });
            var map = Session.Character.MapInstance;
            Egg = new MonsterComponentBundle(
                map.EcsWorld.CreateMonster(9001, NpcMonsters[0], map, 12, 14, 2, 12, 14, false, true, false), map.EcsWorld);
        }

        private void TheEggHas_Mp(int mp) => Egg.Mp = mp;

        private void TheRollIs_(int roll) => Random.Setup(r => r.Next(0, 100)).Returns(roll);

        private async Task ManaDrainTakes_MpEveryStepFor_Steps(int mp, int steps)
        {
            var buffs = World.Create<BuffService>();
            await buffs.ApplyAsync(Egg, ManaDrain,
                [Card(BCardEffect.DrainAndStealLeechEnemyMp, 100, mp, third: 1)], Session.Character);
            for (var i = 0; i < steps; i++)
            {
                World.Clock.Advance(Duration.FromSeconds(2));
                await buffs.TickAsync(Egg);
            }
        }

        private Task TheEggRunsOutOfMp()
        {
            World.Inject(new InlineGameEvents<MonstersCalledEvent>(evt =>
            {
                Called += evt.Count;
                return Task.CompletedTask;
            }).Object);
            return World.Create<SummonService>().SummonOutOfMpAsync(Egg);
        }

        private void _MonstersShouldBeReportedAsCalled(int count) => Assert.AreEqual(count, Called);

        private Task AHitLeeches_Mp(int mp) => World.Create<DamageLeechService>().DrainAsync(Session.Character, Egg,
            [Card(BCardEffect.DrainAndStealLeechEnemyMp, 100, mp)]);

        private void TheEggShouldHave_Mp(int mp) => Assert.AreEqual(mp, Egg.Mp);

        private void _HatchlingsShouldBeOnTheMap(int count) => Assert.AreEqual(count,
            Session.Character.MapInstance.EnumerateMonsters().Count(m => m.NpcMonster?.NpcMonsterVNum == HatchlingVnum));
    }
}
