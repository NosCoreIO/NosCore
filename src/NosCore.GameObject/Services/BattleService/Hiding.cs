//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.Packets.Enumerations;

namespace NosCore.GameObject.Services.BattleService;

// The effects that hide their bearer, whichever card brings them.
public static class Hiding
{
    private static readonly IReadOnlyList<BCardEffect> Effects =
    [
        BCardEffect.SpecialActionsHide,
        BCardEffect.FalconSkillHide,
        BCardEffect.FourthGlacernonFamilyRaidInvisibleEvenWhenAttacked,
    ];

    public static bool Hides(BCardEffect effect) => Effects.Contains(effect);

    public static bool IsHidden(this IBuffService buffs, IAliveEntity bearer) =>
        Effects.Any(effect => buffs.HasEffect(bearer, effect));

    public static Task RevealAsync(this IBuffService buffs, IAliveEntity bearer) => EndAsync(buffs, bearer, Effects);

    public static async Task RevealAttackerAsync(this IBuffService buffs, IAliveEntity attacker)
    {
        var hidden = buffs.IsHidden(attacker);
        await buffs.RevealAsync(attacker);
        if (hidden)
        {
            await ReadAsync(attacker, Game18NConstString.HidingCancelAfterAttacking);
        }
    }

    // Only "Sneak in" ends when its bearer is struck. The text of 56/51 rules it out, and Ambush (69/21) outlasts a blow.
    public static async Task RevealStruckAsync(this IBuffService buffs, IAliveEntity struck)
    {
        if (!buffs.HasEffect(struck, BCardEffect.SpecialActionsHide))
        {
            return;
        }

        await EndAsync(buffs, struck, [BCardEffect.SpecialActionsHide]);
        await ReadAsync(struck, Game18NConstString.HidingCancelAfterBeingAttacked);
    }

    private static async Task EndAsync(IBuffService buffs, IAliveEntity bearer, IReadOnlyList<BCardEffect> effects)
    {
        foreach (var effect in effects)
        {
            await buffs.RemoveEffectAsync(bearer, effect);
        }
    }

    private static Task ReadAsync(IAliveEntity bearer, Game18NConstString line) => bearer is PlayerComponentBundle player
        ? player.SendPacketAsync(player.GenerateSayi(SayColorType.Yellow, line))
        : Task.CompletedTask;
}
