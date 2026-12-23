//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Moq;
using NosCore.Algorithm.RuneCarvingService;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.RuneService;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    public static class RuneMock
    {
        public static IRuneEffectService Effects() => new RuneEffectService(new RuneCarvingService(), new CardCatalog([], [], []));

        public static IRunePowerService Powerless()
        {
            var powers = new Mock<IRunePowerService>();
            powers.Setup(p => p.Roll(It.IsAny<IAliveEntity>())).Returns(RunePowerHit.None);
            powers.Setup(p => p.GetKnockBacks(It.IsAny<IAliveEntity>())).Returns([]);
            return powers.Object;
        }
    }
}
