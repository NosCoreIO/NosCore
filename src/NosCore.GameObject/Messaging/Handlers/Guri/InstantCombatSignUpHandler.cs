//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.InstantCombatService;
using NosCore.GameObject.Services.SheepFarmService;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Messaging.Handlers.Guri
{
    // The Instant Combat and the Sheep Farm raid ask with the same answer; each takes it only while its own
    // sign-up is open.
    [UsedImplicitly]
    [OnGuri(GuriPacketType.EventInWaiting)]
    public sealed class InstantCombatSignUpHandler(IInstantCombatService instantCombatService, ISheepFarmService sheepFarmService)
    {
        [UsedImplicitly]
        public Task Handle(GuriPacketReceivedEvent evt)
        {
            instantCombatService.SignUp(evt.ClientSession);
            return sheepFarmService.SignUpAsync(evt.ClientSession);
        }
    }
}
