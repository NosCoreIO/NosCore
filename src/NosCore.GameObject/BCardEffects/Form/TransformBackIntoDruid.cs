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

// The client draws the brown bear form for as long as a card holding the transform line is on the
// character, so leaving the form means taking that card off.
[HandlesBCard(BCardEffect.SummonSkillTransformBackIntoDruid)]
public sealed class TransformBackIntoDruid(IBuffService buffService, ICardCatalog cardCatalog) : IBCardLandingEffect
{
    public Task Handle(BCardLandedEvent evt) =>
        buffService.RemoveWhereAsync(evt.Target, (_, card) =>
            cardCatalog.GetCardBCards(card.CardId).Any(b => b.Effect() == BCardEffect.SummonSkillTransformIntoBrownBear));
}
