//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Networking;

namespace NosCore.GameObject.BCardEffects.Form;

[HandlesBCard(BCardEffect.HaetaeStance)]
public sealed class TransformBackIntoHaetae(IBuffService buffService) : IBCardLandingEffect
{
    private const int TransformationEffect = 196;

    public async Task Handle(BCardLandedEvent evt)
    {
        if (evt.Target is not PlayerComponentBundle player || player.Stance != SpecialistStance.Dragon)
        {
            return;
        }

        await buffService.RemoveEffectAsync(player, BCardEffect.DragonStance);
        await player.MapInstance.SendPacketAsync(player.GenerateEff(TransformationEffect));
    }
}
