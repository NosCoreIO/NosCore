//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NodaTime;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.StaticEntities;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Services.ExtraVitalsService;
using NosCore.GameObject.Services.SkillService;
using NosCore.GameObject.Services.SpecialistGaugeService;
using NosCore.GameObject.Services.BattleService.Model;

namespace NosCore.GameObject.Services.BattleService;

public sealed class SkillCastService(IInventoryService inventoryService, IClock clock, ILastingEffectService lastingEffects, IHeldEffectService heldEffects,
    IBuffService buffService, IRandomProvider random, INpcCombatCatalog catalog, ISpecialistGaugeService specialistGauges, IExtraVitalsService extraVitals)
    : ISkillCastService
{
    private const int ReagentsPerCast = 1;
    private const int MaximumCooldownDecrease = 80;

    // The client counts a cooldown from its own press, so the next one arrives a little before it ends here.
    private static readonly Duration EarlyPress = Duration.FromMilliseconds(300);

    public CharacterSkill? FindLearned(PlayerComponentBundle character, long castId) =>
        SkillResolver.FindLearned(character, castId);

    public SkillCastRefusal Check(PlayerComponentBundle character, CharacterSkill skill, out int mpCost)
    {
        mpCost = 0;
        var now = clock.GetCurrentInstant();
        if (skill.Skill == null || ReadyAt(character, skill) is { } readyAt && readyAt - EarlyPress >= now)
        {
            return SkillCastRefusal.OnCooldown;
        }

        if (!HoldsRequiredBuff(character, skill.Skill))
        {
            return SkillCastRefusal.MissingBuff;
        }

        if (!specialistGauges.HoldsTokensFor(character, skill.Skill))
        {
            return SkillCastRefusal.NotEnoughTokens;
        }

        var decrease = Math.Clamp(lastingEffects.Of(character).Gear.MpConsumptionDecrease, 0, 100);
        var percent = Percent(character, heldEffects.Of(character), BCardEffect.CastingManaForSkillsIncreased, BCardEffect.CastingManaForSkillsDecreased);
        mpCost = (skill.Skill.MpCost + character.UpgradesOf(skill.Skill).Sum(u => u.MpCost)) * (100 - decrease) / 100 * Math.Max(0, 100 + percent) / 100;
        if (buffService.KeepsMp(character))
        {
            mpCost = 0;
        }

        var freed = catalog.GetSkillBCards(skill.Skill.SkillVNum)
            .Where(b => b.Effect() == BCardEffect.MpCostReducedWhileBuffActive && buffService.HasBuff(character, (short)b.SecondData))
            .Sum(b => b.FirstData);
        mpCost = mpCost * Math.Max(0, 100 - freed) / 100;

        if (character.Mp < mpCost - extraVitals.MpCoverage(character, mpCost))
        {
            return SkillCastRefusal.NotEnoughMp;
        }

        if (Firing(character, skill.Skill) is { Ammo: null or 0 } empty
            && character.Inventory.CountItem(empty.Item.AmmunitionVNum) < 1)
        {
            return SkillCastRefusal.NoAmmo;
        }

        return skill.Skill.ItemVNum > 0 && character.Inventory.CountItem(skill.Skill.ItemVNum) < ReagentsPerCast
            ? SkillCastRefusal.MissingItem
            : SkillCastRefusal.None;
    }

    public async Task SpendAsync(PlayerComponentBundle character, CharacterSkill skill, int mpCost)
    {
        var now = clock.GetCurrentInstant();
        // An early press is made up for in the next cooldown, so it never quickens the attacks.
        skill.LastUse = ReadyAt(character, skill) is { } readyAt && readyAt > now ? readyAt : now;
        character.LastSkillUse = now;
        skill.CommittedCooldown = skill.Skill is { } cast ? Cooldown(character, cast.Cooldown, cast.Type) : null;
        var forgiven = skill.IsCooldownForgiven;
        skill.IsCooldownForgiven = false;
        if (skill.Skill is { } used
            && (forgiven
                || used.Kind == SkillKind.Attack && RollsCooldownReset(character)
                || buffService.HasEffect(character, BCardEffect.UsesWithoutCooldown)
                && await buffService.SpendCooldownFreeUseAsync(character, GrantedCards(used))
                || await specialistGauges.BuysCooldownResetAsync(character, used)))
        {
            skill.LastUse = null;
            skill.CommittedCooldown = null;
            character.PendingResets[used.CastId] = now;
        }

        if (skill.Skill is { } reset)
        {
            ResetNamedCooldowns(character, reset, now);
        }

        if (skill.Skill is { ItemVNum: > 0 } withReagent && !KeepsBait(character, withReagent))
        {
            await character.SendPacketsAsync(inventoryService.RemoveItemAmountByVNum(character, withReagent.ItemVNum, ReagentsPerCast));
        }

        if (skill.Skill is { } fired && Firing(character, fired) is { } weapon)
        {
            await ShootAsync(character, weapon);
        }

        var mpSpent = Math.Clamp(mpCost - await extraVitals.CoverMpAsync(character, mpCost), 0, character.Mp);
        if (mpCost > 0)
        {
            character.Mp -= mpSpent;
            await character.SendPacketAsync(character.GenerateStat());
        }

        if (skill.Skill is { } filling)
        {
            await specialistGauges.FillByCastAsync(character, filling);
        }

        await buffService.ApplyCastingEffectsAsync(character, mpSpent, skill.Skill?.Kind == SkillKind.Attack);
    }

    // Buffs that change a cooldown can end before it does, so the length is fixed when the skill is cast.
    private bool KeepsBait(PlayerComponentBundle character, SkillDto skill) => skill.Trigger == SkillTrigger.CastLine
        && random.RollsPercent(heldEffects.Of(character).Where(b => b.Effect() == BCardEffect.FishingBaitNotConsumedChance).Sum(b => b.FirstData));

    public bool IsAnySkillCoolingDown(PlayerComponentBundle character)
    {
        var now = clock.GetCurrentInstant();
        return character.Skills.Values.Any(s => ReadyAt(character, s) > now);
    }

    private Instant? ReadyAt(PlayerComponentBundle character, CharacterSkill skill) =>
        skill.LastUse?.Plus(CooldownOf(character, skill));

    public bool IsCasting(PlayerComponentBundle character) => character.CastEndsAt > clock.GetCurrentInstant();

    public Duration CooldownOf(PlayerComponentBundle character, CharacterSkill skill) =>
        skill.CommittedCooldown ?? Cooldown(character, skill.Skill.Cooldown, skill.Skill.Type);

    public Duration Cooldown(PlayerComponentBundle character, short cooldown, byte skillType)
    {
        var held = heldEffects.Of(character);
        var percent = Percent(character, held, BCardEffect.MoraleSkillCooldownIncreased, BCardEffect.MoraleSkillCooldownDecreased);
        if (DamageCalculator.KindOf(skillType, character.Class) == AttackKind.Magical)
        {
            percent += Percent(character, held, BCardEffect.AbsorbedSpiritMagicCooldownIncreased,
                BCardEffect.AbsorbedSpiritMagicCooldownDecreased);
        }

        return Duration.FromMilliseconds(cooldown * 100L * (100 + Math.Max(-MaximumCooldownDecrease, percent)) / 100);
    }

    // Each cast with a weapon that takes ammunition spends one shot; an empty weapon first opens a box from the bag.
    private async Task ShootAsync(PlayerComponentBundle character, WearableInstance weapon)
    {
        if (weapon.Ammo is null or 0)
        {
            await character.SendPacketAsync(character.GenerateSayi(SayColorType.Yellow,
                character.Class switch
                {
                    CharacterClassType.Archer => Game18NConstString.ArrowsReloaded,
                    CharacterClassType.Swordsman => Game18NConstString.BoltsReloaded,
                    _ => Game18NConstString.AmmoReloaded
                }));
            await character.SendPacketsAsync(inventoryService.RemoveItemAmountByVNum(character, weapon.Item.AmmunitionVNum, 1));
            weapon.Ammo = weapon.Item.MaximumAmmo;
        }

        weapon.Ammo--;
    }

    // The weapon a skill fires, when that weapon takes ammunition. Fishing is done with the rod.
    private static WearableInstance? Firing(PlayerComponentBundle character, SkillDto skill) =>
        skill.Trigger is not (SkillTrigger.CastLine or SkillTrigger.ReelIn) && character.Inventory.LoadBySlotAndType(
                skill.UsesSecondaryWeapon ? EquipmentType.SecondaryWeapon : EquipmentType.MainWeapon, NoscorePocketType.Wear)
            ?.ItemInstance is WearableInstance { Item.AmmunitionVNum: > 0 } weapon
            ? weapon
            : null;

    // A skill that grants the uses does not spend one on its own cast.
    private IReadOnlySet<short> GrantedCards(SkillDto skill) =>
        catalog.GetSkillBCards(skill.SkillVNum).Where(b => b.Effect() == BCardEffect.BuffChanceCausing)
            .Select(b => (short)b.SecondData).ToHashSet();

    // Type 89 subtype 2 (either side) on a skill or one of its learned upgrades: each cast rolls to clear
    // the cooldown of the skill it names, which can be the cast skill itself.
    private void ResetNamedCooldowns(PlayerComponentBundle character, SkillDto cast, Instant now)
    {
        var resets = character.UpgradesOf(cast)
            .Prepend(cast)
            .SelectMany(s => catalog.GetSkillBCards(s.SkillVNum))
            .Where(b => b.Effect() is BCardEffect.SkillCooldownResetChance or BCardEffect.SkillCooldownResetChanceNegated
                && random.RollsPercent(b.FirstData));
        foreach (var bCard in resets)
        {
            if (character.Skills.Values.FirstOrDefault(s => s.Skill?.SkillVNum == bCard.SecondData) is { Skill: { } namedSkill } named)
            {
                named.LastUse = null;
                named.CommittedCooldown = null;
                character.PendingResets[namedSkill.CastId] = now;
            }
        }
    }

    // Type 92 subtype 51: the skill needs the named card, or a higher level card of its group, on the caster.
    private bool HoldsRequiredBuff(PlayerComponentBundle character, SkillDto skill) =>
        catalog.GetSkillBCards(skill.SkillVNum)
            .Where(b => b.Effect() == BCardEffect.RequiresBuffLevel)
            .All(b => buffService.HoldsCardAtLeast(character, (short)b.FirstData));

    private bool RollsCooldownReset(PlayerComponentBundle character)
    {
        var chance = heldEffects.Of(character)
            .Where(bCard => bCard.Effect() == BCardEffect.AttackSkillCooldownResetChance)
            .Sum(bCard => BattleStatsProvider.ScaleByLevel(bCard, character.Level));
        return random.RollsPercent(chance);
    }

    private static int Percent(PlayerComponentBundle character, IReadOnlyList<BCardDto> held, BCardEffect increase, BCardEffect decrease) =>
        held.Sum(bCard => bCard.Effect() == increase ? BattleStatsProvider.ScaleByLevel(bCard, character.Level)
                : bCard.Effect() == decrease ? -BattleStatsProvider.ScaleByLevel(bCard, character.Level)
                : 0);
}
