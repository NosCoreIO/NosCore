//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using NosCore.GameObject.Ecs;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

// Lifecycle for buff/debuff cards attached to an entity. Applying the same CardId twice
// refreshes the duration rather than stacking, which matches how the original client
// renders the UI (one icon per card id).
public interface IBuffService
{
    Task ApplyAsync(IAliveEntity target, CardDto card, IReadOnlyList<BCardDto> bCards, IAliveEntity? caster, int overrideDuration = -1);

    // Stays until removed, through death included, and shows in the static buff bar.
    Task ApplyPermanentAsync(PlayerComponentBundle target, CardDto card, IReadOnlyList<BCardDto> bCards);

    // Shows in the static buff bar with its time left and survives death, until it runs out.
    Task ApplyStaticAsync(PlayerComponentBundle target, CardDto card, IReadOnlyList<BCardDto> bCards, Duration duration, short? itemVNum = null);

    // The same buff without telling the client, for a character that has not entered the world yet.
    void RestoreStatic(PlayerComponentBundle target, CardDto card, IReadOnlyList<BCardDto> bCards, Duration duration, short? itemVNum = null);

    // Fills the static buff bar with every timed static buff and the time each has left.
    Task ShowStaticAsync(PlayerComponentBundle target);

    // Skips the cards a skill gives its own caster; InflictCasterCardsAsync applies those.
    Task InflictCardsAsync(IAliveEntity target, IAliveEntity? caster,
        IReadOnlyList<BCardDto> skillBCards);

    Task InflictCasterCardsAsync(IAliveEntity caster, IReadOnlyList<BCardDto> skillBCards);

    // The HP and MP a skill that strikes nobody gives or takes, on its recipient or, with onCaster, on its caster.
    Task ChangeBarsBySkillAsync(IAliveEntity target, IAliveEntity caster, IReadOnlyList<BCardDto> skillBCards, bool onCaster);

    Task RemoveAsync(IAliveEntity target, short cardId);

    // Takes one cooldown-free use off a buff that grants them, ending the buff on its last one.
    Task<bool> SpendCooldownFreeUseAsync(IAliveEntity target, IReadOnlySet<short> exceptCards);

    Task RemoveBadAsync(IAliveEntity target, byte maxLevel);

    // Ends the cards of that kind up to maxLevel; a static good card stays.
    Task RemoveUpToLevelAsync(IAliveEntity target, BuffType buffType, int maxLevel);

    Task RemoveWhereAsync(IAliveEntity target, Func<BuffInstance, CardDto, bool> removes);

    // Ends up to count bad cards at or below maxLevel, picked at random.
    Task RemoveSomeBadAsync(IAliveEntity target, int count, int maxLevel);

    // 57/21: each hit taken may strip one random debuff up to the card's level.
    Task ShakeOffDebuffAsync(IAliveEntity target);

    // Ends every buff that carries the effect.
    Task RemoveEffectAsync(IAliveEntity target, BCardEffect effect);

    // Rolls, for each ally within 5 cells of the bearer, the card a line gives to the alliance.
    Task SpreadToAlliesAsync(IAliveEntity bearer, BCardDto bCard);

    // Counts the damage an enemy did to the target, by a blow, a reflection or a share of another's, for the 55/11
    // cards: one ends once it has taken its thousands, and the card that follows it starts.
    Task CountDamageTakenAsync(IAliveEntity target, int damage);

    // Counts a hit that took HP off the target, for the cards that end after enough of them.
    Task CountHitTakenAsync(IAliveEntity target, int damage);

    // Adds three seconds to each running card whose line of this effect rolls under its chance, at most as many
    // times as the line says.
    Task ProlongAsync(IAliveEntity target, BCardEffect effect);

    // A miss does not use up a card that ends after so many attacks.
    Task CountAttackMadeAsync(IAliveEntity attacker, bool landed = true);

    // A player killed by another player: the cards they wore move the killer's HP by a share of what the killer is missing.
    Task ApplyKillerHpCardsAsync(IAliveEntity victim, IAliveEntity killer);

    // Leaves out buffs that have run out, even if the life tick has not swept them away yet.
    IReadOnlyCollection<BuffInstance> GetActiveBuffs(IAliveEntity target);

    /// <summary>Whether the target holds that card, or a card of its group at its level or higher.</summary>
    bool HoldsCardAtLeast(IAliveEntity target, short cardId);

    Task ClearAsync(IAliveEntity target);

    // Same as ClearAsync, but the bearer reads "Buff lifted" for each card.
    Task LiftAllAsync(IAliveEntity target);

    Task LiftAsync(IAliveEntity target, short cardId);

    bool HasBuff(IAliveEntity target, short cardId);

    // Whether a buff that has not yet run out carries the effect, even if the life tick has
    // not swept the expired ones away yet.
    bool HasEffect(IAliveEntity target, BCardEffect effect);

    // Gives or takes the HP and MP the cards name once, without leaving a buff behind.
    Task ApplyOnceAsync(IAliveEntity target, IReadOnlyList<BCardDto> bCards);

    // The HP the caster's buffs take each time it casts a skill.
    Task ApplyCastingEffectsAsync(IAliveEntity caster, int mpSpent = 0, bool attackSkill = false);

    // Drops buffs whose ExpiresAt is past `now` and takes their icons down itself.
    Task<IReadOnlyList<BuffInstance>> TickAsync(IAliveEntity target);
}
