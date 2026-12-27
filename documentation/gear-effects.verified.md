# What each gear option does in a fight

Generated from the code by `GearEffectTests`. A level 50 player fights a monster and another player with and
without each option, at a value of 20, or at the value of a level 6 rune. The hits show the damage before and
after; of the elements, kinds of attack and monster races, the one the option changes most is shown. A chance
is taken as landing where only then something changes. What shows in no hit is named in the last column.

## Weapon shells

| Option | Hits a monster | Hits a player | Hit by a monster | Hit by a player | Maximum HP and MP | Else |
|---|---|---|---|---|---|---|
| EnhancedDamage | 2376 → 2402 (Fire, Melee, human) | 1098 → 1111 (Fire, Melee) |  |  |  |  |
| IncreasedDamage | 2376 → 2914 (Fire, Melee, human) | 1098 → 1367 (Fire, Melee) |  |  |  |  |
| MinorBleeding |  |  |  |  |  | ChanceCausingXBuffOnEnemyOnAttack 20 |
| Bleeding |  |  |  |  |  | ChanceCausingXBuffOnEnemyOnAttack 20 |
| HeavyBleeding |  |  |  |  |  | ChanceCausingXBuffOnEnemyOnAttack 20 |
| Blackout |  |  |  |  |  | ChanceCausingXBuffOnEnemyOnAttack 20 |
| Freeze |  |  |  |  |  | ChanceCausingXBuffOnEnemyOnAttack 20 |
| DeadlyBlackout |  |  |  |  |  | ChanceCausingXBuffOnEnemyOnAttack 20 |
| IncreasedDamageToPlants | 2376 → 2861 (Fire, Melee, plant) |  |  |  |  |  |
| IncreasedDamageToAnimals | 2376 → 2861 (Fire, Melee, animal) |  |  |  |  |  |
| IncreasedDamageToMonsters | 2376 → 2861 (Fire, Melee, monster) |  |  |  |  |  |
| IncreasedDamageToUndead | 2376 → 2861 (Fire, Melee, undead) |  |  |  |  |  |
| IncreasedDamageToSmallAnimals | 2376 → 2861 (Fire, Melee, Kovolt) |  |  |  |  |  |
| IncreasedDamageToMapBosses | 2376 → 2861 (Fire, Melee, human) |  |  |  |  |  |
| IncreasedCriticalChance |  | 1098 → 1871 (Fire, Melee, nearly critical) |  |  |  |  |
| IncreasedCriticalDamage |  | 1871 → 2025 (Fire, Melee, critical) |  |  |  |  |
| UndisturbedWhenCasting |  |  |  |  | 2230/1065 → 2230/1085 |  |
| IncreasedFireElement | 2376 → 2388 (Fire, Melee, human) | 1098 → 1104 (Fire, Melee) |  |  |  |  |
| IncreasedWaterElement | 2376 → 2388 (Water, Melee, human) | 1098 → 1104 (Water, Melee) |  |  |  |  |
| IncreasedLightElement | 2376 → 2388 (Light, Melee, human) | 1098 → 1104 (Light, Melee) |  |  |  |  |
| IncreasedShadowElement | 2376 → 2388 (Dark, Melee, human) | 1098 → 1104 (Dark, Melee) |  |  |  |  |
| IncreasedAllElements | 2376 → 2388 (Fire, Melee, human) | 1098 → 1104 (Fire, Melee) |  |  |  |  |
| ReducedMpConsumption |  |  |  |  |  | MpConsumptionDecrease |
| HpRecoveryPerKill |  |  |  |  |  | Hp |
| MpRecoveryPerKill |  |  |  |  |  | Mp |
| IncreasedSlDamage | 2376 → 2525 (Fire, Melee, human) | 1098 → 1173 (Fire, Melee) |  |  |  |  |
| IncreasedSlDefence |  |  | 2151 → 2121 (Fire, Melee) | 1098 → 1083 (Fire, Melee) |  |  |
| IncreasedSlElement | 2376 → 2663 (Fire, Melee, human) | 1098 → 1242 (Fire, Melee) | 2151 → 2146 (Fire, Magical) | 1098 → 1096 (Fire, Magical) | 2230/1065 → 2230/1165 |  |
| IncreasedSlEnergy | 2376 → 2402 (Fire, Melee, human) | 1098 → 1111 (Fire, Melee) | 2151 → 2141 (Fire, Melee) | 1098 → 1093 (Fire, Melee) | 2230/1065 → 2676/1278 |  |
| IncreasedSlAll | 2376 → 2856 (Fire, Melee, human) | 1098 → 1338 (Fire, Melee) | 2151 → 2106 (Fire, Magical) | 1098 → 1076 (Fire, Magical) | 2230/1065 → 2676/1398 |  |
| IncreasedGold |  |  |  |  |  | ItemIncreaseEarnedGold 20 |
| IncreasedCombatExperience |  |  |  |  |  | ItemExpIncreased 20 |
| IncreasedJobExperience |  |  |  |  |  | IncreaseJXpGain 20 |
| PvpIncreasedDamage |  | 1098 → 1317 (Fire, Melee) |  |  |  |  |
| PvpReducedEnemyDefence |  | 1098 → 1151 (Fire, Melee) |  |  |  |  |
| PvpReducedEnemyFireResistance |  | 1098 → 1207 (Fire, Melee) |  |  |  |  |
| PvpReducedEnemyWaterResistance |  | 1098 → 1207 (Water, Melee) |  |  |  |  |
| PvpReducedEnemyLightResistance |  | 1098 → 1207 (Light, Melee) |  |  |  |  |
| PvpReducedEnemyShadowResistance |  | 1098 → 1207 (Dark, Melee) |  |  |  |  |
| PvpReducedEnemyAllResistances |  | 1098 → 1207 (Fire, Melee) |  |  |  |  |
| PvpAlwaysHit |  | 6 → 0 (misses in 100, Melee) |  |  |  |  |
| PvpDamageAtFifteenPercent |  | 1098 → 1318 (Fire, Magical, lucky) |  |  |  |  |
| PvpDrainMp |  |  |  |  |  | MpDrain |
| PvpIgnoreFireResistance |  | 1098 → 1316 (Fire, Magical, lucky) |  |  |  |  |
| PvpIgnoreWaterResistance |  | 1098 → 1316 (Water, Magical, lucky) |  |  |  |  |
| PvpIgnoreLightResistance |  | 1098 → 1316 (Light, Magical, lucky) |  |  |  |  |
| PvpIgnoreShadowResistance |  | 1098 → 1316 (Dark, Magical, lucky) |  |  |  |  |
| SpRecoveryPerKill |  |  |  |  |  | SpPoints |

## Armour shells

| Option | Hits a monster | Hits a player | Hit by a monster | Hit by a player | Maximum HP and MP | Else |
|---|---|---|---|---|---|---|
| EnhancedMeleeDefence |  |  | 2151 → 2131 (Fire, Melee) | 1098 → 1088 (Fire, Melee) |  |  |
| EnhancedRangedDefence |  |  | 1710 → 1696 (Fire, Ranged) | 1098 → 1088 (Fire, Ranged) |  |  |
| EnhancedMagicDefence |  |  | 2151 → 2131 (Fire, Magical) | 1098 → 1088 (Fire, Magical) |  |  |
| IncreasedOverallDefence |  |  | 2151 → 2046 (Fire, Melee) | 1098 → 1046 (Fire, Melee) |  |  |
| ReducedMinorBleeding |  |  |  |  |  | DebuffFamilyResistances |
| ReducedBleeding |  |  |  |  |  | DebuffFamilyResistances |
| ReducedAllBleeding |  |  |  |  |  | DebuffFamilyResistances |
| ReducedBlackout |  |  |  |  |  | DebuffFamilyResistances |
| ReducedAllBlackouts |  |  |  |  |  | DebuffFamilyResistances |
| ReducedHandOfDeath |  |  |  |  |  | No recording shows which cards it resists. |
| ReducedFreeze |  |  |  |  |  | DebuffFamilyResistances |
| ReducedBlind |  |  |  |  |  | No recording shows which cards it resists. |
| ReducedBind |  |  |  |  |  | No recording shows which cards it resists. |
| ReducedWeakenDefence |  |  |  |  |  | No recording shows which cards it resists. |
| ReducedShock |  |  |  |  |  | No recording shows which cards it resists. |
| ReducedParalysis |  |  |  |  |  | No recording shows which cards it resists. |
| ReducedAllNegativeEffects |  |  |  |  |  | No recording shows which cards it resists. |
| IncreasedHpRecoveryWhileResting |  |  |  |  |  | RestingHpRecovery |
| IncreasedNaturalHpRecovery |  |  |  |  |  | RecoveryHpRecoveryIncreased 20 |
| IncreasedMpRecoveryWhileResting |  |  |  |  |  | RestingMpRecovery |
| IncreasedNaturalMpRecovery |  |  |  |  |  | RecoveryMpRecoveryIncreased 20 |
| RecoverDamageTakenAsHp |  |  |  |  |  | No recording shows whether its value is a chance or a share of the damage. |
| ReducedCriticalChanceReceived |  |  | 3622 → 2151 (Fire, Melee, critical) | 1871 → 1098 (Fire, Melee, critical) |  |  |
| IncreasedFireResistance |  |  | 1710 → 1500 (Fire, Ranged) | 1098 → 989 (Fire, Melee) |  |  |
| IncreasedWaterResistance |  |  | 1710 → 1500 (Water, Ranged) | 1098 → 989 (Water, Melee) |  |  |
| IncreasedLightResistance |  |  | 1710 → 1500 (Light, Ranged) | 1098 → 989 (Light, Melee) |  |  |
| IncreasedShadowResistance |  |  | 1710 → 1500 (Dark, Ranged) | 1098 → 989 (Dark, Melee) |  |  |
| IncreasedAllResistances |  |  | 1710 → 1500 (Fire, Ranged) | 1098 → 989 (Fire, Melee) |  |  |
| ReducedDignityLoss |  |  |  |  |  | DignityLossReduction |
| ReducedProductionPointConsumption |  |  |  |  |  | DecreaseProductionPointConsume 20 |
| IncreasedMinigameRewards |  |  |  |  |  | No recording shows how a reward of one item is rounded. |
| IncreasedItemRecovery |  |  |  |  |  | FoodRecoveryPercent |
| PvpIncreasedOverallDefence |  |  |  | 1098 → 1046 (Fire, Melee) |  |  |
| PvpDodgeMelee |  |  |  | 1871 → 0 (Fire, Melee, lucky) |  |  |
| PvpDodgeRanged |  |  |  | 1871 → 0 (Fire, Ranged, lucky) |  |  |
| PvpDodgeMagic |  |  |  | 1098 → 0 (Fire, Magical, lucky) |  |  |
| PvpDodgeAll |  |  |  | 1871 → 0 (Fire, Melee, lucky) |  |  |
| PvpProtectionAgainstManaDamage |  |  |  |  | 2230/1065 → 2230/1085 |  |
| PvpImmuneToFire |  |  |  |  |  | No recording shows whether it stops the whole hit or its elemental share. |
| PvpImmuneToWater |  |  |  |  |  | No recording shows whether it stops the whole hit or its elemental share. |
| PvpImmuneToLight |  |  |  |  |  | No recording shows whether it stops the whole hit or its elemental share. |
| PvpImmuneToShadow |  |  |  |  |  | No recording shows whether it stops the whole hit or its elemental share. |

## Cellons

| Option | Hits a monster | Hits a player | Hit by a monster | Hit by a player | Maximum HP and MP | Else |
|---|---|---|---|---|---|---|
| Hp |  |  |  |  | 2230/1065 → 2250/1065 |  |
| Mp |  |  |  |  | 2230/1065 → 2230/1085 |  |
| HpRecovery |  |  |  |  |  | RecoveryHpRecoveryIncreased 20 |
| MpRecovery |  |  |  |  |  | RecoveryMpRecoveryIncreased 20 |
| MpConsumption |  |  |  |  |  | MpConsumptionDecrease |
| CriticalDamageDecrease |  |  | 3622 → 3327 (Fire, Melee, critical) | 1871 → 1716 (Fire, Melee, critical) |  |  |

## Fairies

| Option | Hits a monster | Hits a player | Hit by a monster | Hit by a player | Maximum HP and MP | Else |
|---|---|---|---|---|---|---|
| HpIncreased |  |  |  |  | 2230/1065 → 2250/1065 |  |
| MpIncreased |  |  |  |  | 2230/1065 → 2230/1085 |  |
| MpIncreasedPercent |  |  |  |  | 2230/1065 → 2230/1278 |  |
| CriticalDamageTakenReduced |  |  | 3622 → 3327 (Fire, Melee, critical) | 1871 → 1716 (Fire, Melee, critical) |  |  |
| CriticalChanceTakenReduced |  |  | 3622 → 2151 (Fire, Melee, critical) | 1871 → 1098 (Fire, Melee, critical) |  |  |
| DefenceIncreased |  |  | 2151 → 2131 (Fire, Melee) | 1098 → 1088 (Fire, Melee) |  |  |
| CriticalDamageIncreased |  | 1871 → 2025 (Fire, Melee, critical) |  |  |  |  |
| ExperienceIncreased |  |  |  |  |  | ItemExpIncreased 20 |
| DebuffResistance |  |  |  |  |  | DebuffResistanceNeverBadEffectChance 4 |
| PvpDamageTakenReduced |  |  |  | 1098 → 878 (Fire, Melee) |  |  |
| DefenceIncreasedPercent |  |  | 2151 → 2046 (Fire, Melee) | 1098 → 1046 (Fire, Melee) |  |  |
| ResistancesIncreased |  |  | 1710 → 1500 (Fire, Ranged) | 1098 → 989 (Fire, Melee) |  |  |
| HeroExperienceIncreased |  |  |  |  |  | IncreaseHeroXpReceived 20 |
| FairyElementIncreased | 2376 → 2637 (Fire, Melee, human) | 1098 → 1229 (Fire, Melee) |  |  |  |  |
| AttackIncreasedPercent | 2376 → 2914 (Fire, Melee, human) | 1098 → 1367 (Fire, Melee) |  |  |  |  |
| CriticalChanceIncreased |  | 1098 → 1871 (Fire, Melee, nearly critical) |  |  |  |  |
| AttackIncreased | 2376 → 2402 (Fire, Melee, human) | 1098 → 1111 (Fire, Melee) |  |  |  |  |
| GoldIncreased |  |  |  |  |  | ItemIncreaseEarnedGold 20 |
| PvpEnemyResistancesReduced |  | 1098 → 1207 (Fire, Melee) |  |  |  |  |
| PvpAttackIncreased |  | 1098 → 1317 (Fire, Melee) |  |  |  |  |
| HpIncreasedPercent |  |  |  |  | 2230/1065 → 2676/1065 |  |

## Weapon runes

| Option | Hits a monster | Hits a player | Hit by a monster | Hit by a player | Maximum HP and MP | Else |
|---|---|---|---|---|---|---|
| WeaponAttackIncreased | 2376 → 2701 (Fire, Melee, human) | 1098 → 1261 (Fire, Melee) |  |  |  |  |
| WeaponHitRateIncreased |  | 6 → 4 (misses in 100, Melee) |  |  |  |  |
| WeaponConcentrationIncreased |  |  |  |  |  | TargetMagicalConcentrationIncreased 22 |
| WeaponMonsterDamageIncreased | 2376 → 2861 (Fire, Melee, human) |  |  |  |  |  |
| WeaponSpecialistElementIncreased | 2376 → 2480 (Fire, Melee, human) | 1098 → 1150 (Fire, Melee) |  |  |  |  |
| WeaponFairyElementIncreased | 2376 → 2637 (Fire, Melee, human) | 1098 → 1229 (Fire, Melee) |  |  |  |  |
| WeaponDragonDamageIncreased | 2376 → 2861 (Fire, Melee, high-level dragon) |  |  |  |  |  |
| WeaponCriticalChanceIncreased |  | 1098 → 1871 (Fire, Melee, nearly critical) |  |  |  |  |
| WeaponSpecialistAttackIncreased | 2376 → 2421 (Fire, Melee, human) | 1098 → 1121 (Fire, Melee) |  |  |  |  |
| WeaponHitRateIncreasedPercent |  | 6 → 5 (misses in 100, Melee) |  |  |  |  |
| WeaponConcentrationIncreasedPercent |  |  |  |  |  | IncreaseConcentration 13 |
| WeaponAttackIncreasedPercent | 2376 → 2691 (Fire, Melee, human) | 1098 → 1241 (Fire, Melee) |  |  |  |  |
| WeaponNosMateAttackIncreased |  |  |  |  |  | MateAttackIncreased 25 |
| WeaponAct8DamageIncreased |  |  |  |  |  | DodgeAndDefencePercentAct8MonsterDamageIncreased 20 |
| WeaponCriticalDamageIncreased |  | 1871 → 2064 (Fire, Melee, critical) |  |  |  |  |
| WeaponApocalypsePower |  |  |  |  |  | ApocalypsePowerChance 6 |
| WeaponReflectionPower |  |  |  |  |  | ReflectionPowerChance 6 |
| WeaponWolfPower |  |  |  |  |  | WolfPowerChance 6 |
| WeaponKnockBackPower |  |  |  |  |  | KnockBackOnAttackChance 6 |
| WeaponExplosionPower |  |  |  |  |  | ExplosionPowerChance 6 |
| WeaponAgilityPower |  |  |  |  |  | AgilityPowerChance 6 |
| WeaponLightningPower |  |  |  |  |  | LightningPowerChance 6 |
| WeaponCursePower |  |  |  |  |  | CursePowerChance 6 |
| WeaponBearPower |  |  |  |  |  | BearPowerChance 6 |
| WeaponFrostPower |  |  |  |  |  | FrostPowerChance 6 |

## Armour runes

| Option | Hits a monster | Hits a player | Hit by a monster | Hit by a player | Maximum HP and MP | Else |
|---|---|---|---|---|---|---|
| ArmorSpecialistHpMpIncreased | 2376 → 2382 (Fire, Melee, human) | 1098 → 1101 (Fire, Melee) |  |  | 2230/1065 → 2363/1128 |  |
| ArmorSpecialistDefenceIncreased |  |  | 2151 → 2145 (Fire, Melee) | 1098 → 1095 (Fire, Melee) |  |  |
| ArmorResistancesIncreased |  |  | 1710 → 1500 (Fire, Ranged) | 1098 → 989 (Fire, Melee) |  |  |
| ArmorDefenceIncreased |  |  | 2151 → 1851 (Fire, Melee) | 1098 → 948 (Fire, Melee) |  |  |
| ArmorDefenceIncreasedPercent |  |  | 2151 → 2019 (Fire, Melee) | 1098 → 1032 (Fire, Melee) |  |  |
| ArmorHpIncreasedPercent |  |  |  |  | 2230/1065 → 2519/1065 |  |
| ArmorMpIncreasedPercent |  |  |  |  | 2230/1065 → 2230/1203 |  |
| ArmorDodgeIncreased |  |  | 10 → 12 (misses in 100, Melee) | 6 → 12 (misses in 100, Melee) |  |  |
| ArmorDodgeIncreasedPercent |  |  |  | 6 → 7 (misses in 100, Melee) |  |  |
| ArmorElementalDamageTakenReduced |  |  | 1710 → 1634 (Fire, Ranged) | 1098 → 1059 (Fire, Melee) |  |  |
| ArmorCriticalDamageTakenReduced |  |  | 3622 → 3254 (Fire, Melee, critical) | 1871 → 1677 (Fire, Melee, critical) |  |  |
| ArmorCriticalChanceTakenReduced |  |  | 3622 → 2151 (Fire, Melee, critical) | 1871 → 1098 (Fire, Melee, critical) |  |  |
| ArmorDebuffResistance |  |  |  |  |  | DebuffResistanceNeverBadEffectChance 4 |
| ArmorCleansingArmourPower |  |  |  |  |  | CleansingArmourPowerChance 4 |
| ArmorRegenerationPower |  |  |  |  |  | RegenerationPowerChance 4 |
| ArmorFlamePower |  |  |  |  |  | FlamePowerChance 4 |
| ArmorPurityPower |  |  |  |  |  | PurityPowerChance 4 |
| ArmorResistancePower |  |  |  |  |  | ResistancePowerChance 4 |
| ArmorBloodPower |  |  |  |  |  | BloodPowerChance 4 |
| ArmorConversionPower |  |  |  |  |  | ConversionPowerChance 4 |
| ArmorUnyieldingPower |  |  |  |  |  | UnyieldingPowerChance 4 |
| ArmorInstinctPower |  |  |  |  |  | InstinctPowerChance 4 |
| ArmorHealingPower |  |  |  |  |  | HealingPowerChance 4 |

