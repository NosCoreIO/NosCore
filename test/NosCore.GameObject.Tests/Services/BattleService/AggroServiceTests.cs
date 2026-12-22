//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NodaTime;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.BattleService;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class AggroServiceTests
    {
        private TestWorld World;

        [TestInitialize]
        public async Task SetupAsync() => World = await TestWorld.CreateAsync();

        [TestMethod]
        public async Task AMonsterTargetsTheCharacterThatHurtIt()
        {
            var session = await World.CreateSessionAsync();
            var service = World.Create<AggroService>();
            var mob = World.SpawnMonster();

            service.AddThreat(mob, session.Character, 50);
            var snapshot = service.Current(mob);

            Assert.IsTrue(snapshot.HasTarget);
            Assert.AreEqual(VisualType.Player, snapshot.TargetVisualType);
            Assert.AreEqual(session.Character.VisualId, snapshot.TargetVisualId);
        }

        [TestMethod]
        public async Task AHitWithoutDamageGivesNoTarget()
        {
            var session = await World.CreateSessionAsync();
            var service = World.Create<AggroService>();
            var mob = World.SpawnMonster();

            service.AddThreat(mob, session.Character, 0);

            Assert.IsFalse(service.Current(mob).HasTarget);
        }

        [TestMethod]
        public async Task AMonsterStillHittingItsTargetKeepsItPastTheLeash()
        {
            var session = await World.CreateSessionAsync();
            var service = World.Create<AggroService>();
            var mob = World.SpawnMonster();
            service.AddThreat(mob, session.Character, 1);

            World.Clock.Advance(Duration.FromSeconds(15));
            service.KeepFighting(mob, session.Character.VisualType, session.Character.VisualId);
            World.Clock.Advance(Duration.FromSeconds(15));

            Assert.IsTrue(service.Current(mob).HasTarget);
        }

        [TestMethod]
        public async Task AMonsterThatStopsHittingItsTargetLetsItGoAfterTheLeash()
        {
            var session = await World.CreateSessionAsync();
            var service = World.Create<AggroService>();
            var mob = World.SpawnMonster();
            service.AddThreat(mob, session.Character, 1);

            World.Clock.Advance(Duration.FromSeconds(21));

            Assert.IsFalse(service.Current(mob).HasTarget);
        }

        [TestMethod]
        public async Task HittingSomeoneElseDoesNotKeepTheTarget()
        {
            var session = await World.CreateSessionAsync();
            var other = await World.CreateSessionAsync();
            var service = World.Create<AggroService>();
            var mob = World.SpawnMonster();
            service.AddThreat(mob, session.Character, 1);

            World.Clock.Advance(Duration.FromSeconds(15));
            service.KeepFighting(mob, other.Character.VisualType, other.Character.VisualId);
            World.Clock.Advance(Duration.FromSeconds(15));

            Assert.IsFalse(service.Current(mob).HasTarget);
        }

        [TestMethod]
        public async Task AnExpiredTargetIsNotRevivedByAHit()
        {
            var session = await World.CreateSessionAsync();
            var service = World.Create<AggroService>();
            var mob = World.SpawnMonster();
            service.AddThreat(mob, session.Character, 1);

            World.Clock.Advance(Duration.FromSeconds(21));
            service.KeepFighting(mob, session.Character.VisualType, session.Character.VisualId);

            Assert.IsFalse(service.Current(mob).HasTarget);
        }
    }
}
