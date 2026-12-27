//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;

namespace NosCore.GameObject.Services.BattleService.Model;

// A buff/debuff currently attached to an entity. CardDto is the design-time description;
// BCards are the resolved stat modifiers applied while the buff is active.
public sealed record BuffInstance(
    short CardId,
    BuffType BuffType,
    IAliveEntity? Caster,
    Instant StartedAt,
    Instant ExpiresAt,
    IReadOnlyList<BCardDto> BCards,
    bool Static = false)
{
    private static readonly Duration PulseStep = Duration.FromSeconds(2);
    private const long RhythmSpread = 7_654_321;
    private const int RhythmSteps = 30;
    private static readonly Duration AuraStep = Duration.FromMilliseconds(1500);

    // Every card of one bearer pulses on the bearer's own rhythm, whenever the card landed.
    public Instant RhythmFrom { get; init; } = StartedAt;

    // The periodic BCards have fired for every step up to this instant.
    public Instant PulsedUntil { get; init; } = StartedAt;

    // The area BCards have reached everyone around the bearer for every step up to this instant.
    public Instant AuraPulsedUntil { get; init; } = StartedAt;

    public bool IsPermanent => ExpiresAt == Instant.MaxValue;

    public bool HasLastingEffect { get; init; }

    // The item whose use started the buff, for the time-left reminders.
    public short? ItemVNum { get; init; }

    // The card's side effects join BCards at SideEffectsAt; a one-off amount among them lands then.
    public IReadOnlyList<BCardDto> PendingSideEffects { get; init; } = [];

    public Instant SideEffectsAt { get; init; }

    public bool SideEffectsDue(Instant now) => PendingSideEffects.Count > 0 && SideEffectsAt <= now;

    public int CooldownFreeUsesSpent { get; init; }

    public int ArmourDamagePrevented { get; init; }

    public int HitsRecovered { get; init; }

    // Uses of 128/51 and 128/52 that have landed, each capped by its card's second value.
    public int LimitedDodgesSpent { get; init; }

    public int LimitedHitsSpent { get; init; }

    // Critical hits the bearer landed while 108/31 lasts.
    public int CriticalHitsLanded { get; init; }

    // Critical hits the bearer took while 11/51 lasts.
    public int CriticalHitsTaken { get; init; }

    public int BadEffectsBlocked { get; init; }

    // Critical hits whose damage 66/51 held down to its cap.
    public int CriticalDamageCapsSpent { get; init; }

    public int HitsTaken { get; init; }

    public int AttacksMade { get; init; }

    public int TimesProlonged { get; init; }

    public long DamageTaken { get; init; }

    // Kept apart from Caster: the client is still shown it after the caster is gone.
    public byte? CasterLevel { get; init; }

    public byte Level { get; init; }

    // An odd number of ticks is never a whole millisecond, so on a clock moved by hand no beat falls on the very
    // instant a card ends, where it would be lost.
    public static Instant RhythmOf(long bearerId) =>
        Instant.FromUnixTimeTicks((bearerId * RhythmSpread % (PulseStep * RhythmSteps).BclCompatibleTicks) | 1);

    // A BCard with ThirdData set fires on every ThirdData-th beat of two seconds while the buff lasts.
    public long PulsesDue(BCardDto bCard, Instant now) => bCard.ThirdData <= 0 ? 0 : Beats(bCard, PulsedUntil, now);

    // How many times the BCard has fired since the buff started.
    public long PulsesFired(BCardDto bCard) => bCard.ThirdData <= 0 ? 0 : Beats(bCard, StartedAt, PulsedUntil);

    private long Beats(BCardDto bCard, Instant after, Instant until)
    {
        var interval = PulseStep.BclCompatibleTicks * bCard.ThirdData;
        return (until - RhythmFrom).BclCompatibleTicks / interval - (after - RhythmFrom).BclCompatibleTicks / interval;
    }

    public static bool IsAura(BCardDto bCard) =>
        bCard.Effect() is BCardEffect.AreaDamageEachSecond or BCardEffect.AreaBuffEachSecond
            or BCardEffect.AreaBuffOnAlliesEachSecond;

    public bool AuraDue(Instant now) =>
        (now - StartedAt).BclCompatibleTicks / AuraStep.BclCompatibleTicks
        > (AuraPulsedUntil - StartedAt).BclCompatibleTicks / AuraStep.BclCompatibleTicks;

    public bool IsDue(Instant now)
    {
        if (ExpiresAt <= now)
        {
            return true;
        }

        if (SideEffectsDue(now))
        {
            return true;
        }

        for (var i = 0; i < BCards.Count; i++)
        {
            if (PulsesDue(BCards[i], now) > 0 || IsAura(BCards[i]) && AuraDue(now))
            {
                return true;
            }
        }

        return false;
    }
}
