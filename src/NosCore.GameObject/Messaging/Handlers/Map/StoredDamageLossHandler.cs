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
    // What a skill stored, and the card that would spend it, are lost when their bearer moves to another map.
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

            var character = evt.ClientSession.Character;
            character.StoredDamage = 0;
            foreach (var effect in StoredDamage.Spending)
            {
                await buffService.RemoveEffectAsync(character, effect);
            }
        }
    }
}
