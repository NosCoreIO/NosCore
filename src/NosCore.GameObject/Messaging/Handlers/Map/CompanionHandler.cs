//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Messaging.Handlers.Map
{
    [UsedImplicitly]
    public sealed class CompanionHandler(ICompanionService companions)
    {
        [UsedImplicitly]
        public async Task Handle(MapInstanceEnteredEvent evt)
        {
            if (evt.PlayerHasLeft)
            {
                return;
            }

            var character = evt.ClientSession.Character;
            if (evt.LeftMapInstance != evt.MapInstance)
            {
                await companions.DismissAsync(character, evt.LeftMapInstance);
            }

            await companions.CallAsync(character);
        }
    }
}
