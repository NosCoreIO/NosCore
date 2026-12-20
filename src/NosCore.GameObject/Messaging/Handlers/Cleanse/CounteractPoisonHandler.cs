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

namespace NosCore.GameObject.Messaging.Handlers.Cleanse
{
    // Strips the toxic debuffs up to SecondData's level. Every skill carrying it has 3 as its first
    // value, which nothing explains yet.
    [UsedImplicitly]
    [OnBCardEffect(BCardEffect.BuffCounteractPoison)]
    public sealed class CounteractPoisonHandler(IBuffService buffService)
    {
        [UsedImplicitly]
        public Task Handle(BCardLandedEvent evt) =>
            buffService.RemoveWhereAsync(evt.Target, (buff, card) =>
                buff.BuffType == BuffType.Bad && card.Kind == CardKind.Toxic && card.Level <= evt.BCard.SecondData);
    }
}
