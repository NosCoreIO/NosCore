//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Ecs.Ticks;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Ecs.Ticks
{
    [TestClass]
    public class MapTickFactoryTests
    {
        private TestWorld World;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
        }

        [TestMethod]
        public void TicksRunInTheirDeclaredOrder()
        {
            var schedule = World.Create<MapTickFactory>().Create();

            CollectionAssert.AreEqual(new[] { typeof(NpcExpiryTick), typeof(MapItemDespawnTick), typeof(SignpostTick) },
                schedule.Always.Select(t => t.GetType()).ToArray());
            CollectionAssert.AreEqual(new[]
                {
                    typeof(SummonTick), typeof(MonsterModeTick), typeof(WearAwayTick), typeof(SunWolfTick), typeof(EntityLifeTick), typeof(SpecialistGaugeTick), typeof(FishingTick), typeof(BuffTick), typeof(PlayerUpkeepTick), typeof(MateUpkeepTick),
                    typeof(RegenerationTick),
                    typeof(DigestionTick), typeof(MateRevivalTick), typeof(MateLoyaltyTick), typeof(StoryTeleportTick), typeof(SkillResetTick),
                    typeof(FollowUpSkillTick), typeof(AmbientEffectTick), typeof(RaidTeamMarkTick), typeof(RespawnTick),
                },
                schedule.Awake.Select(t => t.GetType()).ToArray());
        }

        [TestMethod]
        public void EveryMapGetsTicksOfItsOwn()
        {
            var catalog = World.Create<MapTickFactory>();

            var first = catalog.Create();
            var second = catalog.Create();

            Assert.IsFalse(first.Always.Concat(first.Awake).Intersect(second.Always.Concat(second.Awake)).Any());
        }

        [TestMethod]
        public void EveryTickIsScheduledOnce()
        {
            var schedule = World.Create<MapTickFactory>().Create();
            var declared = typeof(IMapTick).Assembly.GetTypes()
                .Where(t => Attribute.IsDefined(t, typeof(MapTickAttribute)))
                .ToHashSet();

            CollectionAssert.AreEquivalent(declared.ToArray(), schedule.Always.Concat(schedule.Awake).Select(t => t.GetType()).ToArray());
        }
    }
}
