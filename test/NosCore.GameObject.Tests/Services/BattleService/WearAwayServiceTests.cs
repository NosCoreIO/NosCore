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
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class WearAwayServiceTests
    {
        private const short SkullVnum = 258;
        private const short FuriousSkullVnum = 255;
        private const short ChickenVnum = 333;
        private const short MiniatureVnum = 416;
        private const short GuardVnum = 2674;

        private TestWorld World;
        private ClientSession Session;
        private MonsterComponentBundle Monster;
        private WearAwayService Service;
        private readonly Mock<INpcCombatCatalog> Catalog = new();
        private readonly List<NpcMonsterDto> NpcMonsters = new()
        {
            new NpcMonsterDto { NpcMonsterVNum = SkullVnum, Level = 66, MaxHp = 4194, MaxMp = 105, DisappearAfterSecondsMana = true },
            new NpcMonsterDto { NpcMonsterVNum = FuriousSkullVnum, Level = 70, MaxHp = 5000, IsHostile = true },
            new NpcMonsterDto { NpcMonsterVNum = ChickenVnum, Level = 1, MaxHp = 100, MaxMp = 105 },
            new NpcMonsterDto { NpcMonsterVNum = MiniatureVnum, Level = 40, MaxHp = 250, MaxMp = 20, LosesHpOverTime = true },
            new NpcMonsterDto { NpcMonsterVNum = GuardVnum, Level = 92, MaxHp = 300, CanWalk = true, RespawnTime = 40, DisappearAfterSeconds = true },
        };

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            World.Inject(NpcMonsters);
            World.UseReal<INpcMonsterCatalog, NpcMonsterCatalog>();
            World.Inject<INpcCombatCatalog>(Catalog.Object);
            World.UseReal<ISummonService, SummonService>();
            Catalog.Setup(c => c.GetNpcBCards(SkullVnum)).Returns(new[]
            {
                new BCardDto
                {
                    Type = BCardEffect.CountSummon.Type(), SubType = BCardEffect.CountSummon.SubType(),
                    FirstData = 1, SecondData = FuriousSkullVnum, NpcMonsterVNum = SkullVnum, Slot = 2,
                },
            });
            Service = World.Create<WearAwayService>();
        }

        [TestMethod]
        public async Task AWeakSkullLosesFiveMpASecond()
        {
            await new Spec("A monster flagged to lose its mana over time loses 5 MP every second")
                .Given(A_On_, SkullVnum, (short)12, (short)14)
                .WhenAsync(_SecondsPass, 4)
                .Then(TheMonsterShouldHave_Mp, 105 - 3 * WearAwayService.ManaPerSecond)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWeakSkullThatRunsDryKillsItselfAndItsSummonTakesItsCell()
        {
            await new Spec("A Weak Skull with 105 MP dies by its own hand after 21 s and a Furious Skull appears on its cell")
                .Given(A_On_, SkullVnum, (short)12, (short)14)
                .WhenAsync(_SecondsPass, 22)
                .Then(TheMonsterShouldBeDead)
                .And(AFuriousSkullShouldStandOn_, (short)12, (short)14)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWeakSkullStillHasMpOneSecondEarlier()
        {
            await new Spec("A Weak Skull with 105 MP is still alive 20 s after it appears")
                .Given(A_On_, SkullVnum, (short)12, (short)14)
                .WhenAsync(_SecondsPass, 21)
                .Then(TheMonsterShouldBeAlive)
                .And(TheMonsterShouldHave_Mp, 5)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOrdinaryMonsterKeepsItsMp()
        {
            await new Spec("A monster that is not flagged keeps its MP")
                .Given(A_On_, ChickenVnum, (short)12, (short)14)
                .WhenAsync(_SecondsPass, 30)
                .Then(TheMonsterShouldHave_Mp, 105)
                .And(TheMonsterShouldBeAlive)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(4, 235, true)]
        [DataRow(50, 5, true)]
        [DataRow(51, 0, false)]
        public async Task AMiniatureLosesFiveHpASecondUntilItDies(int seconds, int hp, bool alive)
        {
            await new Spec("A miniature with 250 HP loses 5 every second and dies by its own hand after 50 s")
                .Given(A_On_, MiniatureVnum, (short)12, (short)14)
                .WhenAsync(_SecondsPass, seconds)
                .Then(TheMonsterShouldHave_HpAndBeAlive_, hp, alive)
                .And(TheMonsterShouldHave_Mp, 20)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMapsOwnRhythmDoesNotStretchTheLoss()
        {
            await new Spec("On a map that ticks every 400 ms a miniature still loses 5 HP a second")
                .Given(A_On_, MiniatureVnum, (short)12, (short)14)
                .WhenAsync(TheMapTicks_Times, 50)
                .Then(TheMonsterShouldHave_HpAndBeAlive_, 150, true)
                .ExecuteAsync();
        }

        // The official Guard is last seen with 2 HP and leaves 85.6 s after it appears.
        [TestMethod]
        [DataRow(true, 10, 265, true)]
        [DataRow(true, 80, 20, true)]
        [DataRow(true, 87, 0, false)]
        [DataRow(false, 87, 300, true)]
        public async Task AnNpcOnATimerThatComesBackAnywhereWearsAwayDespiteItsRegeneration(bool anywhere, int seconds, int hp, bool alive)
        {
            var map = Session.Character.MapInstance;
            map.LoadNpcs([new MapNpcDto { MapNpcId = 17803, VNum = GuardVnum, MapX = 12, MapY = 14, RespawnsAnywhere = anywhere }],
                new NpcMonsterCatalog(NpcMonsters));
            var guard = map.GetNpcById(17803).NotNull();
            var regeneration = new RegenerationSystem();
            regeneration.RegenerateNpcs(map.EcsWorld, World.Clock.GetCurrentInstant());
            for (var second = 0; second < seconds; second++)
            {
                World.Clock.Advance(Duration.FromSeconds(1));
                await Service.TickAsync(map, World.Clock.GetCurrentInstant());
                regeneration.RegenerateNpcs(map.EcsWorld, World.Clock.GetCurrentInstant());
            }

            Assert.AreEqual((hp, alive), (guard.Hp, guard.IsAlive));
        }

        [TestMethod]
        public async Task ALateTickStillTakesHpFromAnNpcOnATimer()
        {
            var map = Session.Character.MapInstance;
            map.LoadNpcs([new MapNpcDto { MapNpcId = 17803, VNum = GuardVnum, MapX = 12, MapY = 14, RespawnsAnywhere = true }],
                new NpcMonsterCatalog(NpcMonsters));
            World.Clock.Advance(Duration.FromSeconds(3));

            await Service.TickAsync(map, World.Clock.GetCurrentInstant());

            Assert.AreEqual(300 - WearAwayService.HpPerSecond, map.GetNpcById(17803).NotNull().Hp);
        }

        private async Task TheMapTicks_Times(int times)
        {
            var map = Session.Character.MapInstance;
            await Service.TickAsync(map, World.Clock.GetCurrentInstant());
            for (var i = 0; i < times; i++)
            {
                World.Clock.Advance(Duration.FromMilliseconds(400));
                await Service.TickAsync(map, World.Clock.GetCurrentInstant());
            }
        }

        private void TheMonsterShouldHave_HpAndBeAlive_(int hp, bool alive) => Assert.AreEqual((hp, alive), (Monster.Hp, Monster.IsAlive));

        private void A_On_(short vnum, short x, short y)
        {
            var map = Session.Character.MapInstance;
            Monster = map.SpawnMonster(NpcMonsters.Single(n => n.NpcMonsterVNum == vnum), x, y, false);
        }

        private async Task _SecondsPass(int seconds)
        {
            var map = Session.Character.MapInstance;
            await Service.TickAsync(map, World.Clock.GetCurrentInstant());
            for (var i = 1; i < seconds; i++)
            {
                World.Clock.Advance(Duration.FromSeconds(1));
                await Service.TickAsync(map, World.Clock.GetCurrentInstant());
            }
        }

        private void TheMonsterShouldHave_Mp(int mp) => Assert.AreEqual(mp, Monster.Mp);

        private void TheMonsterShouldBeDead() => Assert.IsFalse(Monster.IsAlive);

        private void TheMonsterShouldBeAlive() => Assert.IsTrue(Monster.IsAlive);

        private void AFuriousSkullShouldStandOn_(short x, short y)
        {
            var summoned = Session.Character.MapInstance.EnumerateMonsters().Single(m => m.NpcMonster?.NpcMonsterVNum == FuriousSkullVnum);
            Assert.AreEqual((x, y), (summoned.PositionX, summoned.PositionY));
        }
    }
}
