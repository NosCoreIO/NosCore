//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService.KillRewards;

namespace NosCore.GameObject.Messaging.Handlers.Battle
{
    [UsedImplicitly]
    public sealed class PartyKillExperienceHandler(IKillExperienceService experience)
    {
        [UsedImplicitly]
        public Task Handle(PartyKillExperienceElsewhereEvent evt) =>
            experience.AwardMemberAsync(evt.Character, evt.Mob, evt.Share, evt.LandedFirst);
    }
}
