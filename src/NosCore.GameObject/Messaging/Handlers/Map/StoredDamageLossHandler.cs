//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using JetBrains.Annotations;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.Messaging.Handlers.Map
{
    // The card that holds a skill's stored damage ends when its bearer moves to another map.
    [UsedImplicitly]
    public sealed class StoredDamageLossHandler(IBuffService buffService)
    {
        [UsedImplicitly]
        public Task Handle(MapInstanceEnteredEvent evt) =>
            ReferenceEquals(evt.MapInstance, evt.LeftMapInstance)
                ? Task.CompletedTask
                : buffService.RemoveEffectAsync(evt.ClientSession.Character, BCardEffect.BearSpiritNextSkillDamageFromStored);
    }
}
