//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Moq;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    internal static class RealSupport
    {
        // For a test that names who is struck itself, but lets the real rules say who is helped.
        public static Mock<ITargetResolver> WithRealSupport(this Mock<ITargetResolver> resolver, TestWorld world)
        {
            var real = new TargetResolver(world.SessionRegistry);
            resolver.Setup(r => r.CanSupport(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>()))
                .Returns<IAliveEntity, IAliveEntity>(real.CanSupport);
            resolver.Setup(r => r.ResolveSupported(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<MapInstance>(), It.IsAny<SkillInfo>()))
                .Returns<IAliveEntity, IAliveEntity, MapInstance, SkillInfo>(real.ResolveSupported);
            return resolver;
        }
    }
}
