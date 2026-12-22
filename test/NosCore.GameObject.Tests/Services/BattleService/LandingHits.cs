//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using Moq;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    public static class LandingHits
    {
        // Every skill strikes only the entity it was aimed at, every hit lands, and every entity has blank stats.
        public static Mock<IHitQueue> EveryHitLands(this TestWorld world, Action<HitRequest>? onHit = null,
            int damage = 10, SuPacketHitMode mode = SuPacketHitMode.SuccessAttack)
        {
            world.Freeze<Mock<ITargetResolver>>()
                .Setup(r => r.Resolve(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<SkillInfo>()))
                .Returns<IAliveEntity, IAliveEntity, SkillInfo>((_, target, _) => new[] { target });
            var queue = world.Freeze<Mock<IHitQueue>>();
            queue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .Callback<HitRequest>(r => onHit?.Invoke(r))
                .ReturnsAsync(new HitOutcome(HitStatus.Landed, damage, mode, false));
            world.Freeze<Mock<IBattleStatsProvider>>()
                .Setup(s => s.GetStats(It.IsAny<IAliveEntity>()))
                .Returns(new CombatStats());
            return queue;
        }
    }
}
