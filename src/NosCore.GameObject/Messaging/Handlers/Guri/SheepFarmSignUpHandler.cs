//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.SheepFarmService;

namespace NosCore.GameObject.Messaging.Handlers.Guri
{
    [UsedImplicitly]
    [OnGuri(SheepFarmService.JoinAnswer)]
    public sealed class SheepFarmSignUpHandler(ISheepFarmService sheepFarmService)
    {
        [UsedImplicitly]
        public Task Handle(GuriPacketReceivedEvent evt) => sheepFarmService.SignUpAsync(evt.ClientSession);
    }
}
