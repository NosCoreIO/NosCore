//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MateService;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    // A hidden player stays on the map but the other clients stop drawing them; their own client draws
    // them see-through. A half hidden one is drawn, and only those more than five cells away lose sight of them.
    [UsedImplicitly]
    public sealed class HiddenHandler(IBuffService buffService, IClock clock, IPartnerSkillCatalog partnerSkillCatalog)
    {
        [UsedImplicitly]
        public Task Handle(HiddenChangedEvent evt)
        {
            if (evt.Target is not PlayerComponentBundle player || player.MapInstance == null)
            {
                return Task.CompletedTask;
            }

            var hiding = buffService.HidingOf(player);
            if (player.Camouflage == hiding)
            {
                return Task.CompletedTask;
            }

            return player.SetHidingAsync(hiding, clock.GetCurrentInstant(), partnerSkillCatalog);
        }
    }
}
