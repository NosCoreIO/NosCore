//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.MateService;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    [UsedImplicitly]
    public sealed class MateKillProgressionHandler(IMateProgressionService mateProgression)
    {
        [UsedImplicitly]
        public async Task Handle(MonsterKillCreditedEvent evt)
        {
            await mateProgression.AddKillExperienceAsync(evt.Character, evt.KillExperience);
            await mateProgression.AddAgilityAsync(evt.Character, evt.Monster.Level);
        }
    }
}
