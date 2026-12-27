//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using NosCore.GameObject.Services.EngagementService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;

// The compiler names a condition an improvement does not answer for.
#pragma warning disable CS8524

namespace NosCore.GameObject.Services.ImprovementRules
{
    // Something done to a piece of gear, with the answer to each condition the piece can be in.
    // documentation/improvements.verified.md draws the whole table.
    public sealed class Improvement(Func<GearCondition, Ruling> rule)
    {
        // An amulet can lift the fixed level.
        public static readonly Improvement UpgradeEquipment = new(condition => condition switch
        {
            GearCondition.FixedLevel => Ruling.Weighed,
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.Unbound or GearCondition.Ordinary or GearCondition.BoundToAnother
                or GearCondition.PartnerGear or GearCondition.Champion or GearCondition.SoulDestroyed
                or GearCondition.RuneDamaged or GearCondition.RuneDissolved or GearCondition.ShellDissolved
                or GearCondition.Overcharged or GearCondition.Restored or GearCondition.EffectLocked
                or GearCondition.HasOptions or GearCondition.HasRunes or GearCondition.CombinesOnlyWithItself =>
                Ruling.Allowed,
        });

        // Each amulet and champion scroll names the gear it is for.
        public static readonly Improvement BetOnRarity = new(condition => condition switch
        {
            GearCondition.Unbound or GearCondition.Ordinary or GearCondition.BoundToAnother or GearCondition.Champion
                => Ruling.Weighed,
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.PartnerGear or GearCondition.FixedLevel or GearCondition.SoulDestroyed
                or GearCondition.RuneDamaged or GearCondition.RuneDissolved or GearCondition.ShellDissolved
                or GearCondition.Overcharged or GearCondition.Restored or GearCondition.EffectLocked
                or GearCondition.HasOptions or GearCondition.HasRunes or GearCondition.CombinesOnlyWithItself =>
                Ruling.Allowed,
        });

        public static readonly Improvement CombineResistance = new(condition => condition switch
        {
            GearCondition.CombinesOnlyWithItself => Ruling.Weighed,
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.Unbound or GearCondition.Ordinary or GearCondition.BoundToAnother
                or GearCondition.PartnerGear or GearCondition.Champion or GearCondition.FixedLevel
                or GearCondition.SoulDestroyed or GearCondition.RuneDamaged or GearCondition.RuneDissolved
                or GearCondition.ShellDissolved or GearCondition.Overcharged or GearCondition.Restored
                or GearCondition.EffectLocked or GearCondition.HasOptions or GearCondition.HasRunes => Ruling.Allowed,
        });

        // A jewel holds so many options, each of its own kind.
        public static readonly Improvement AddCellonOption = new(condition => condition switch
        {
            GearCondition.HasOptions => Ruling.Weighed,
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.Unbound or GearCondition.Ordinary or GearCondition.BoundToAnother
                or GearCondition.PartnerGear or GearCondition.Champion or GearCondition.FixedLevel
                or GearCondition.SoulDestroyed or GearCondition.RuneDamaged or GearCondition.RuneDissolved
                or GearCondition.ShellDissolved or GearCondition.Overcharged or GearCondition.Restored
                or GearCondition.EffectLocked or GearCondition.HasRunes or GearCondition.CombinesOnlyWithItself =>
                Ruling.Allowed,
        });

        public static readonly Improvement UpgradeSpecialist = new(condition => condition switch
        {
            GearCondition.SoulDestroyed => Ruling.RefusedWith(Game18NConstString.CantUseBecauseSoulDestroyed),
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.Unbound or GearCondition.Ordinary or GearCondition.BoundToAnother
                or GearCondition.PartnerGear or GearCondition.Champion or GearCondition.FixedLevel
                or GearCondition.RuneDamaged or GearCondition.RuneDissolved or GearCondition.ShellDissolved
                or GearCondition.Overcharged or GearCondition.Restored or GearCondition.EffectLocked
                or GearCondition.HasOptions or GearCondition.HasRunes or GearCondition.CombinesOnlyWithItself =>
                Ruling.Allowed,
        });

        public static readonly Improvement PerfectSpecialist = new(condition => condition switch
        {
            GearCondition.SoulDestroyed => Ruling.RefusedWith(Game18NConstString.CantUseBecauseSoulDestroyed),
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.Unbound or GearCondition.Ordinary or GearCondition.BoundToAnother
                or GearCondition.PartnerGear or GearCondition.Champion or GearCondition.FixedLevel
                or GearCondition.RuneDamaged or GearCondition.RuneDissolved or GearCondition.ShellDissolved
                or GearCondition.Overcharged or GearCondition.Restored or GearCondition.EffectLocked
                or GearCondition.HasOptions or GearCondition.HasRunes or GearCondition.CombinesOnlyWithItself =>
                Ruling.Allowed,
        });

        // The stone says why itself.
        public static readonly Improvement UseSoulstone = new(condition => condition switch
        {
            GearCondition.SoulDestroyed => Ruling.Refused,
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.Unbound or GearCondition.Ordinary or GearCondition.BoundToAnother
                or GearCondition.PartnerGear or GearCondition.Champion or GearCondition.FixedLevel
                or GearCondition.RuneDamaged or GearCondition.RuneDissolved or GearCondition.ShellDissolved
                or GearCondition.Overcharged or GearCondition.Restored or GearCondition.EffectLocked
                or GearCondition.HasOptions or GearCondition.HasRunes or GearCondition.CombinesOnlyWithItself =>
                Ruling.Allowed,
        });

        // The partner's piece keeps what the player's may not do.
        public static readonly Improvement ExchangeForPartnerGear = new(condition => condition switch
        {
            GearCondition.Untradable => Ruling.Weighed,
            GearCondition.PartnerGear => Ruling.Refused,
            GearCondition.HasOptions => Ruling.RefusedWith(Game18NConstString.NoOptionsOnPartnerItems),
            GearCondition.HasRunes =>
                Ruling.RefusedWith(Game18NConstString.YouCantTradeRuneWeaponsForPartnerEquipment),
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Unbound
                or GearCondition.Ordinary or GearCondition.BoundToAnother or GearCondition.Champion
                or GearCondition.FixedLevel or GearCondition.SoulDestroyed or GearCondition.RuneDamaged
                or GearCondition.RuneDissolved or GearCondition.ShellDissolved or GearCondition.Overcharged
                or GearCondition.Restored or GearCondition.EffectLocked or GearCondition.CombinesOnlyWithItself =>
                Ruling.Allowed,
        });

        // Both costumes answer, and are limited or not alike.
        public static readonly Improvement FuseCostumes = new(condition => condition switch
        {
            GearCondition.LookChanged => Ruling.RefusedWith(Game18NConstString.CannotUseItemWithChangedAppearance),
            GearCondition.Timed => Ruling.RefusedWith(Game18NConstString.BothMaterialsMustBePermanent),
            GearCondition.Limited => Ruling.Weighed,
            GearCondition.Unbound => Ruling.RefusedWith(Game18NConstString.BothMaterialsMustBeBound),
            GearCondition.Untradable or GearCondition.Ordinary or GearCondition.BoundToAnother
                or GearCondition.PartnerGear or GearCondition.Champion or GearCondition.FixedLevel
                or GearCondition.SoulDestroyed or GearCondition.RuneDamaged or GearCondition.RuneDissolved
                or GearCondition.ShellDissolved or GearCondition.Overcharged or GearCondition.Restored
                or GearCondition.EffectLocked or GearCondition.HasOptions or GearCondition.HasRunes
                or GearCondition.CombinesOnlyWithItself => Ruling.Allowed,
        });

        // Gear with runes cannot become a partner's, so a partner's takes none either.
        public static readonly Improvement CarveRune = new(condition => condition switch
        {
            GearCondition.BoundToAnother => Ruling.RefusedWith(Game18NConstString.CannotCarveNotYourWeapon),
            GearCondition.PartnerGear => Ruling.RefusedWith(Game18NConstString.CantBeUsed),
            GearCondition.RuneDamaged => Ruling.RefusedWith(Game18NConstString.WeaponIsDamaged),
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.Unbound or GearCondition.Ordinary or GearCondition.Champion or GearCondition.FixedLevel
                or GearCondition.SoulDestroyed or GearCondition.RuneDissolved or GearCondition.ShellDissolved
                or GearCondition.Overcharged or GearCondition.Restored or GearCondition.EffectLocked
                or GearCondition.HasOptions or GearCondition.HasRunes or GearCondition.CombinesOnlyWithItself =>
                Ruling.Allowed,
        });

        public static readonly Improvement RemoveRunes = new(condition => condition switch
        {
            GearCondition.BoundToAnother => Ruling.RefusedWith(Game18NConstString.CannotCarveNotYourWeapon),
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.Unbound or GearCondition.Ordinary or GearCondition.PartnerGear or GearCondition.Champion
                or GearCondition.FixedLevel or GearCondition.SoulDestroyed or GearCondition.RuneDamaged
                or GearCondition.RuneDissolved or GearCondition.ShellDissolved or GearCondition.Overcharged
                or GearCondition.Restored or GearCondition.EffectLocked or GearCondition.HasOptions
                or GearCondition.HasRunes or GearCondition.CombinesOnlyWithItself => Ruling.Allowed,
        });

        public static readonly Improvement DissolveRune = new(condition => condition switch
        {
            GearCondition.BoundToAnother or GearCondition.RuneDamaged or GearCondition.RuneDissolved =>
                Ruling.RefusedWith(Game18NConstString.RuneSolventCannotBeUsed),
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.Unbound or GearCondition.Ordinary or GearCondition.PartnerGear or GearCondition.Champion
                or GearCondition.FixedLevel or GearCondition.SoulDestroyed or GearCondition.ShellDissolved
                or GearCondition.Overcharged or GearCondition.Restored or GearCondition.EffectLocked
                or GearCondition.HasOptions or GearCondition.HasRunes or GearCondition.CombinesOnlyWithItself =>
                Ruling.Allowed,
        });

        // Options already there are replaced, once the player agrees.
        public static readonly Improvement ApplyShell = new(condition => condition switch
        {
            GearCondition.BoundToAnother => Ruling.RefusedWith(Game18NConstString.ItemBoundToAnotherPlayer),
            GearCondition.PartnerGear => Ruling.RefusedWith(Game18NConstString.CantShellPartnerItems),
            GearCondition.HasOptions => Ruling.Weighed,
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.Unbound or GearCondition.Ordinary or GearCondition.Champion or GearCondition.FixedLevel
                or GearCondition.SoulDestroyed or GearCondition.RuneDamaged or GearCondition.RuneDissolved
                or GearCondition.ShellDissolved or GearCondition.Overcharged or GearCondition.Restored
                or GearCondition.EffectLocked or GearCondition.HasRunes or GearCondition.CombinesOnlyWithItself =>
                Ruling.Allowed,
        });

        public static readonly Improvement EngraveShell = new(condition => condition switch
        {
            GearCondition.Ordinary => Ruling.RefusedWith(Game18NConstString.TheShellEngravingCanOnlyBe),
            GearCondition.BoundToAnother => Ruling.RefusedWith(Game18NConstString.ThatIsSomeoneElseSExclusive),
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.Unbound or GearCondition.PartnerGear or GearCondition.Champion
                or GearCondition.FixedLevel or GearCondition.SoulDestroyed or GearCondition.RuneDamaged
                or GearCondition.RuneDissolved or GearCondition.ShellDissolved or GearCondition.Overcharged
                or GearCondition.Restored or GearCondition.EffectLocked or GearCondition.HasOptions
                or GearCondition.HasRunes or GearCondition.CombinesOnlyWithItself => Ruling.Allowed,
        });

        public static readonly Improvement UpgradeShell = new(condition => condition switch
        {
            GearCondition.Ordinary => Ruling.RefusedWith(Game18NConstString.TheShellUpgradeCanOnlyBe),
            GearCondition.BoundToAnother => Ruling.RefusedWith(Game18NConstString.ThatIsSomeoneElseSExclusive),
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.Unbound or GearCondition.PartnerGear or GearCondition.Champion
                or GearCondition.FixedLevel or GearCondition.SoulDestroyed or GearCondition.RuneDamaged
                or GearCondition.RuneDissolved or GearCondition.ShellDissolved or GearCondition.Overcharged
                or GearCondition.Restored or GearCondition.EffectLocked or GearCondition.HasOptions
                or GearCondition.HasRunes or GearCondition.CombinesOnlyWithItself => Ruling.Allowed,
        });

        public static readonly Improvement PurifyShell = new(condition => condition switch
        {
            GearCondition.BoundToAnother => Ruling.RefusedWith(Game18NConstString.TheShellUpgradePurifierCannotBe),
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.Unbound or GearCondition.Ordinary or GearCondition.PartnerGear or GearCondition.Champion
                or GearCondition.FixedLevel or GearCondition.SoulDestroyed or GearCondition.RuneDamaged
                or GearCondition.RuneDissolved or GearCondition.ShellDissolved or GearCondition.Overcharged
                or GearCondition.Restored or GearCondition.EffectLocked or GearCondition.HasOptions
                or GearCondition.HasRunes or GearCondition.CombinesOnlyWithItself => Ruling.Allowed,
        });

        public static readonly Improvement DissolveShell = new(condition => condition switch
        {
            GearCondition.BoundToAnother => Ruling.RefusedWith(Game18NConstString.ShellUpgradeSolventCannotBeUsed),
            GearCondition.ShellDissolved => Ruling.RefusedWith(Game18NConstString.CannotBeUsedAsAShell),
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.Unbound or GearCondition.Ordinary or GearCondition.PartnerGear or GearCondition.Champion
                or GearCondition.FixedLevel or GearCondition.SoulDestroyed or GearCondition.RuneDamaged
                or GearCondition.RuneDissolved or GearCondition.Overcharged or GearCondition.Restored
                or GearCondition.EffectLocked or GearCondition.HasOptions or GearCondition.HasRunes
                or GearCondition.CombinesOnlyWithItself => Ruling.Allowed,
        });

        // A locked effect stays while the others are drawn again.
        public static readonly Improvement EnchantFairy = new(condition => condition switch
        {
            GearCondition.BoundToAnother => Ruling.RefusedWith(Game18NConstString.FairyBoundToSomeoneElseBetting),
            GearCondition.EffectLocked => Ruling.Weighed,
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.Unbound or GearCondition.Ordinary or GearCondition.PartnerGear or GearCondition.Champion
                or GearCondition.FixedLevel or GearCondition.SoulDestroyed or GearCondition.RuneDamaged
                or GearCondition.RuneDissolved or GearCondition.ShellDissolved or GearCondition.Overcharged
                or GearCondition.Restored or GearCondition.HasOptions or GearCondition.HasRunes
                or GearCondition.CombinesOnlyWithItself => Ruling.Allowed,
        });

        public static readonly Improvement UpgradeFairy = new(condition => condition switch
        {
            GearCondition.BoundToAnother => Ruling.RefusedWith(Game18NConstString.FairyBoundToSomeoneElseLevelling),
            GearCondition.Overcharged => Ruling.RefusedWith(Game18NConstString.FairyOverchargedUseItem),
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.Unbound or GearCondition.Ordinary or GearCondition.PartnerGear or GearCondition.Champion
                or GearCondition.FixedLevel or GearCondition.SoulDestroyed or GearCondition.RuneDamaged
                or GearCondition.RuneDissolved or GearCondition.ShellDissolved or GearCondition.Restored
                or GearCondition.EffectLocked or GearCondition.HasOptions or GearCondition.HasRunes
                or GearCondition.CombinesOnlyWithItself => Ruling.Allowed,
        });

        public static readonly Improvement RestoreFairy = new(condition => condition switch
        {
            GearCondition.BoundToAnother => Ruling.RefusedWith(Game18NConstString.FairyBoundToSomeoneElse),
            GearCondition.Restored => Ruling.RefusedWith(Game18NConstString.FairyRestorationSetAlreadyUsed),
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.Unbound or GearCondition.Ordinary or GearCondition.PartnerGear or GearCondition.Champion
                or GearCondition.FixedLevel or GearCondition.SoulDestroyed or GearCondition.RuneDamaged
                or GearCondition.RuneDissolved or GearCondition.ShellDissolved or GearCondition.Overcharged
                or GearCondition.EffectLocked or GearCondition.HasOptions or GearCondition.HasRunes
                or GearCondition.CombinesOnlyWithItself => Ruling.Allowed,
        });

        public static readonly Improvement ResetFairy = new(condition => condition switch
        {
            GearCondition.BoundToAnother => Ruling.RefusedWith(Game18NConstString.FairyResetHammerCannotBeUsed),
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.Unbound or GearCondition.Ordinary or GearCondition.PartnerGear or GearCondition.Champion
                or GearCondition.FixedLevel or GearCondition.SoulDestroyed or GearCondition.RuneDamaged
                or GearCondition.RuneDissolved or GearCondition.ShellDissolved or GearCondition.Overcharged
                or GearCondition.Restored or GearCondition.EffectLocked or GearCondition.HasOptions
                or GearCondition.HasRunes or GearCondition.CombinesOnlyWithItself => Ruling.Allowed,
        });

        public static readonly Improvement LockFairyEffect = new(condition => condition switch
        {
            GearCondition.BoundToAnother => Ruling.RefusedWith(Game18NConstString.TheFairyIsBoundToSomeone),
            GearCondition.EffectLocked => Ruling.RefusedWith(Game18NConstString.CannotBeUsedAsTheItem),
            GearCondition.LookChanged or GearCondition.Timed or GearCondition.Limited or GearCondition.Untradable
                or GearCondition.Unbound or GearCondition.Ordinary or GearCondition.PartnerGear or GearCondition.Champion
                or GearCondition.FixedLevel or GearCondition.SoulDestroyed or GearCondition.RuneDamaged
                or GearCondition.RuneDissolved or GearCondition.ShellDissolved or GearCondition.Overcharged
                or GearCondition.Restored or GearCondition.HasOptions or GearCondition.HasRunes
                or GearCondition.CombinesOnlyWithItself => Ruling.Allowed,
        });

        public Ruling For(GearCondition condition) => rule(condition);

        // Null when nothing about the piece stands in the way.
        public Ruling? RefusalFor(IItemInstance piece, long characterId)
        {
            foreach (var condition in GearConditions.All)
            {
                if (rule(condition) is { IsRefused: true } refusal && piece.Is(condition, characterId))
                {
                    return refusal;
                }
            }

            return null;
        }
    }
}
