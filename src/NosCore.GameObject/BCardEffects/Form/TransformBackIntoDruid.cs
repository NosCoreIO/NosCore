//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.BCardEffects.Form;

[HandlesBCard(BCardEffect.SummonSkillTransformBackIntoDruid)]
public sealed class TransformBackIntoDruid(IBuffService buffService, ICardCatalog cardCatalog) : IBCardLandingEffect
{
    public Task Handle(BCardLandedEvent evt) =>
        buffService.RemoveWhereAsync(evt.Target, (_, card) =>
            cardCatalog.GetCardBCards(card.CardId).Any(b => b.Effect() == BCardEffect.SummonSkillTransformIntoBrownBear));
}
