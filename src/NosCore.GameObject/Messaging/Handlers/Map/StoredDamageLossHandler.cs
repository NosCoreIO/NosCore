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
    // The card that holds a skill's stored damage ends when its bearer moves to another map.
    [UsedImplicitly]
    public sealed class StoredDamageLossHandler(IBuffService buffService)
    {
        [UsedImplicitly]
        public async Task Handle(MapInstanceEnteredEvent evt)
        {
            if (ReferenceEquals(evt.MapInstance, evt.LeftMapInstance))
            {
                return;
            }

            foreach (var effect in StoredDamage.Spending)
            {
                await buffService.RemoveEffectAsync(evt.ClientSession.Character, effect);
            }
        }
    }
}
