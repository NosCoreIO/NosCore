//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.TestSupport
{
    public static class KillCreditEvents
    {
        // Has a kill's credit handled at once by the world's own mate and standing handlers, built at the raise
        // so they see what the test injected after.
        public static void HandleKillCreditsInline(this TestWorld world) =>
            world.Inject(new InlineGameEvents<MonsterKillCreditedEvent>(async credit =>
            {
                await world.Create<MateKillProgressionHandler>().Handle(credit);
                await world.Create<KillStandingHandler>().Handle(credit);
            }).Object);
    }
}
