//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using NosCore.Data.StaticEntities;

namespace NosCore.Data.Enumerations.Buff
{
    public static class BCardEffectExtensions
    {
        // Subtypes whose SecondData is a card, as BCard.dat DESC declares them (Value "card" in
        // documentation/dat/BCard.dat.md). Each entry covers both sides of its subtype.
        private static readonly HashSet<BCardEffect> CardValued =
        [
            BCardEffect.SpecialisationBuffResistanceResistanceToEffect,
            BCardEffect.BuffChanceCausing,
            BCardEffect.BuffNearbyObjectsAboveLevel,
            BCardEffect.SpecialDamageAndExplosionsEffectEndsAfterAttacks,
            BCardEffect.SpecialEffects2MainWeaponCausingChance,
            BCardEffect.SpecialEffects2SecondaryWeaponCausingChance,
            BCardEffect.SpecialBehaviourInflictOnTeam,
            BCardEffect.SecondSpCardCastBuffOnAttacker,
            BCardEffect.SecondSpCardChanceCausingXBuffOnAttacker,
            BCardEffect.DrainSunWolfCastsEffectChance,
            BCardEffect.BossMonstersSkillSunWolfAndCasterBuffChance,
            BCardEffect.BuffEndsAfterHitCount,
            BCardEffect.TauntSkillEffectOnKill,
            BCardEffect.TauntSkillTauntWhenKnockdown,
            BCardEffect.FireCannoneerRangeBuffAoeIncreased,
            BCardEffect.MeditationSkillShortMeditation,
            BCardEffect.MeditationSkillRegularMeditation,
            BCardEffect.MeditationSkillLongMeditation,
            BCardEffect.MeditationSkillSacrifice,
            BCardEffect.LeonaPassiveSkillOnSpWearCausing,
            BCardEffect.FearSkillTimesUsed,
            BCardEffect.FearSkillProduceWhenAmbushe,
            BCardEffect.SniperAttackChanceCausing,
            BCardEffect.SniperAttackProduceChance,
            BCardEffect.AbsorbedSpiritApplyEffectIfPresent,
            BCardEffect.AbsorbedSpiritFairyElementWhenActive,
            BCardEffect.ApplyToAllianceChance,
            BCardEffect.ApplyToNearbyAllyChance,
            BCardEffect.DodgeAndInflictChance,
            BCardEffect.BuffSkillBooster,
            BCardEffect.IncreaseDamageToMarkedEnemy,
            BCardEffect.AddBuffOnReceiveAttack,
            BCardEffect.MarkedEnemyNextDamage,
            BCardEffect.ChanceCausingXBuffOnEnemyOnAttack,
            BCardEffect.ChanceReceivingXBuffOnAttack,
            BCardEffect.ChanceCausingXBuffOnEnemyOnDefence,
            BCardEffect.ChanceReceivingXBuffOnDefence,
            BCardEffect.InflictByCurrentHpChance,
            BCardEffect.DarkElementAddBuff,
            BCardEffect.AreaBuffEachSecond,
            BCardEffect.MateSynergyBuffOnSelfOnMonsterKillChance,
            BCardEffect.MateAndSquadDebuffEnemiesOnDeath,
            BCardEffect.MateAndSquadBuffOnSelfWhenAllMatesDefeatedChance,
            BCardEffect.MateAndSquadBuffMatesInRangeOnMonsterKill,
            BCardEffect.SquadAndGravityMateBuffChance,
            BCardEffect.ArmourPiercingCriticalDamageWhileActive,
            BCardEffect.ArmourPiercingCriticalChanceWhileActive,
            BCardEffect.DamageIncreasedWhileBuffActive,
            BCardEffect.MpCostIncreasedWhileBuffActive,
            BCardEffect.WaterElementWhileBuffActive,
            BCardEffect.FuelPointsConsumeForEffect,
            BCardEffect.TokenSystemSpendForGuaranteedReward,
            BCardEffect.InflictOnEnemyOnAttackChance,
            BCardEffect.TriggerOnSelfAndOwnerChance,
            BCardEffect.TriggerOnAllyChance,
        ];

        public static BCardEffect Effect(this BCardDto card) => Effect(card.Type, card.SubType);

        public static BCardEffect Effect(BCardType.CardType type, byte subType) => (BCardEffect)((byte)type * 100 + subType);

        public static BCardType.CardType Type(this BCardEffect effect) => (BCardType.CardType)((short)effect / 100);

        public static byte SubType(this BCardEffect effect) => (byte)((short)effect % 100);

        public static bool NamesCard(this BCardEffect effect) => CardValued.Contains((BCardEffect)((short)effect / 10 * 10 + 1));
    }
}
