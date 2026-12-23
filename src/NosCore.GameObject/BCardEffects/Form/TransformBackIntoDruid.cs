//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;

namespace NosCore.GameObject.BCardEffects.Form;

[HandlesBCard(BCardEffect.SummonSkillTransformBackIntoDruid)]
public sealed class TransformBackIntoDruid(IBuffService buffService) : IBCardLandingEffect
{
    public async Task Handle(BCardLandedEvent evt)
    {
        await buffService.RemoveEffectAsync(evt.Target, BCardEffect.TransformChance);
        await buffService.RemoveEffectAsync(evt.Target, BCardEffect.SummonSkillTransformIntoBrownBear);
    }
}
