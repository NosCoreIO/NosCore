//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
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

    public const BCardEffect HalfHides = BCardEffect.QuestInvisibleBeyondFiveSpaces;

    public static bool Hides(BCardEffect effect) => Effects.Contains(effect);

    public static bool IsHidden(this IBuffService buffs, IAliveEntity bearer) =>
        Effects.Any(effect => buffs.HasEffect(bearer, effect));

    // Darkness carries both effects, and the traces show its bearer half hidden.
    public static CamouflageType HidingOf(this IBuffService buffs, IAliveEntity bearer) =>
        buffs.HasEffect(bearer, HalfHides) ? CamouflageType.Attacking
        : buffs.IsHidden(bearer) ? CamouflageType.Hidden
        : CamouflageType.Shown;

    public static Task RevealAsync(this IBuffService buffs, IAliveEntity bearer) => EndAsync(buffs, bearer, Effects);

    public static async Task RevealAttackerAsync(this IBuffService buffs, IAliveEntity attacker)
    {
        var hidden = buffs.IsHidden(attacker);
        var produced = AfterAnAmbush(buffs, attacker);
        await buffs.RevealAsync(attacker);
        if (produced.Count > 0)
        {
            await buffs.InflictCasterCardsAsync(attacker, produced);
        }

        if (hidden)
        {
            await ReadAsync(attacker, Game18NConstString.HidingCancelAfterAttacking);
        }
    }

    // The cards an attack out of an ambush, or during the raid that follows it, brings its attacker.
    private static List<BCardDto> AfterAnAmbush(IBuffService buffs, IAliveEntity attacker) =>
        buffs.HasEffect(attacker, BCardEffect.FalconSkillHide) || buffs.HasEffect(attacker, BCardEffect.FalconSkillAmbush)
            ? buffs.GetActiveBuffs(attacker).SelectMany(buff => buff.BCards)
                .Where(card => card.Effect() is BCardEffect.SniperAttackProduceChance or BCardEffect.FearSkillProduceWhenAmbushe)
                .Select(card => new BCardDto
                {
                    Type = BCardEffect.BuffChanceCausing.Type(), SubType = BCardEffect.BuffChanceCausing.SubType(),
                    FirstData = card.FirstData, SecondData = card.SecondData, AppliesToCaster = true,
                })
                .ToList()
            : [];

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
