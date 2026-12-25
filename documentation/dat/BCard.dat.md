# BCard.dat

Every effect `BCard.dat` declares, and the `BCardEffect` member that names it.
`Declared` is `no` for members no client file on record declares.
`Value` is what the client shows a subtype's data as (`DESC`): a number, two numbers, a monster, a card, a
skill, two cards, a race or a raid.
`Used by` counts the parsed `BCard` rows that carry the effect, by what they hang on. Refresh it after a client
update from `SELECT "Type", "SubType", count("CardId"), count("ItemVNum"), count("SkillVNum"), count("NpcMonsterVNum")
FROM "BCard" GROUP BY 1, 2`.

| Type | Subtype | Declared | Effect | Client text | Value | Used by |
|---:|---:|---|---|---|---|---|
| 1 | 11 | yes | SpecialAttackNoAttack | No attack possible | | 167 cards, 4 monsters |
| 1 | 12 | yes | SpecialAttackNoAttackNegated | No attack possible | | |
| 1 | 21 | yes | SpecialAttackMeleeDisabled | Melee attacks are not allowed. | | |
| 1 | 22 | yes | SpecialAttackMeleeDisabledNegated | Melee attacks are not allowed. | | |
| 1 | 31 | yes | SpecialAttackRangedDisabled | Ranged attacks are not allowed. | | 3 cards |
| 1 | 32 | yes | SpecialAttackRangedDisabledNegated | Ranged attacks are not allowed. | | |
| 1 | 41 | yes | SpecialAttackMagicDisabled | Magic attacks are not allowed. | | 16 cards |
| 1 | 42 | yes | SpecialAttackMagicDisabledNegated | Magic attacks are not allowed. | | |
| 1 | 51 | yes | SpecialAttackFailIfMiss | The attack fails if you miss the target. (Excluding magic attacks.) | | 9 cards |
| 1 | 52 | yes | SpecialAttackFailIfMissNegated | The attack fails if you miss the target. (Excluding magic attacks.) | | |
| 2 | 11 | yes | SpecialDefenceAllDefenceNullified | All defence is nullified. | | 3 cards |
| 2 | 12 | yes | SpecialDefenceAllDefenceNullifiedNegated | All defence is nullified. | | |
| 2 | 21 | yes | SpecialDefenceMeleeDefenceNullified | Melee defence is nullified. | | 1 card |
| 2 | 22 | yes | SpecialDefenceMeleeDefenceNullifiedNegated | Melee defence is nullified. | | |
| 2 | 31 | yes | SpecialDefenceRangedDefenceNullified | Ranged defence is nullified. | | |
| 2 | 32 | yes | SpecialDefenceRangedDefenceNullifiedNegated | Ranged defence is nullified. | | |
| 2 | 41 | yes | SpecialDefenceMagicDefenceNullified | Magic defence is nullified. | | 1 card |
| 2 | 42 | yes | SpecialDefenceMagicDefenceNullifiedNegated | Magic defence is nullified. | | |
| 2 | 51 | yes | SpecialDefenceNoDefence | No defence possible | | 59 cards |
| 2 | 52 | yes | SpecialDefenceNoDefenceNegated | No defence possible | | |
| 3 | 11 | yes | AttackPowerAllAttacksIncreased | All attacks are increased by %s. | number | 32 cards, 108 items, 77 skills |
| 3 | 12 | yes | AttackPowerAllAttacksDecreased | All attacks are decreased by %s. | number | 19 cards |
| 3 | 21 | yes | AttackPowerMeleeAttacksIncreased | Melee attack is increased by %s. | number | 13 cards, 2 items, 392 skills |
| 3 | 22 | yes | AttackPowerMeleeAttacksDecreased | Melee attack is reduced by %s. | number | 1 card |
| 3 | 31 | yes | AttackPowerRangedAttacksIncreased | Ranged attack is increased by %s. | number | 3 cards, 14 items, 214 skills |
| 3 | 32 | yes | AttackPowerRangedAttacksDecreased | Ranged attack is reduced by %s. | number | 2 cards |
| 3 | 41 | yes | AttackPowerMagicalAttacksIncreased | Magic attack power is increased by %s. | number | 23 cards, 10 items, 166 skills |
| 3 | 42 | yes | AttackPowerMagicalAttacksDecreased | Magic attack power is decreased by %s. | number | 6 items |
| 3 | 51 | yes | AttackPowerAttackLevelIncreased | Attack level is increased by %s. | number | 9 cards, 5 items |
| 3 | 52 | yes | AttackPowerAttackLevelDecreased | Attack level is decreased by %s. | number | 16 cards |
| 4 | 11 | yes | TargetAllHitRateIncreased | Hit rate of all attacks is increased by %s. | number | 37 cards, 47 items, 6 skills |
| 4 | 12 | yes | TargetAllHitRateDecreased | Hit rate of all attacks is decreased by %s. | number | 32 cards |
| 4 | 21 | yes | TargetMeleeHitRateIncreased | Hit rate of melee attacks is increased by %s. | number | 3 cards, 13 skills |
| 4 | 22 | yes | TargetMeleeHitRateDecreased | Hit rate of melee attacks is decreased by %s. | number | |
| 4 | 31 | yes | TargetRangedHitRateIncreased | Hit rate of ranged attacks is increased by %s. | number | 3 cards, 2 items, 2 skills |
| 4 | 32 | yes | TargetRangedHitRateDecreased | Hit rate of ranged attacks is decreased by %s. | number | |
| 4 | 41 | yes | TargetMagicalConcentrationIncreased | Concentration is increased by %s during the magic attack. | number | 10 cards, 6 items |
| 4 | 42 | yes | TargetMagicalConcentrationDecreased | Concentration is decreased by %s during the magic attack. | number | 1 card |
| 4 | 51 | yes | TargetDamageToMonstersIncreased | Damage to monsters is increased by %s%%. | number | 3 items |
| 5 | 11 | yes | CriticalInflictingIncreased | Chance of inflicting critical hits is increased by %s%%. | number | 65 cards, 18 items, 44 skills, 1 monster |
| 5 | 12 | yes | CriticalInflictingReduced | Probability of causing a critical hit is reduced by %s%%. | number | 1 card |
| 5 | 21 | yes | CriticalDamageIncreased | Increases damage from critical hits by %s%%. | number | 26 cards, 8 items, 12 skills, 1 monster |
| 5 | 22 | yes | CriticalDamageIncreasedInflictingReduced | When inflicting critical hits, damage is reduced by %s%%. | number | 5 cards |
| 5 | 31 | yes | CriticalDamageIncreasingPropability | Increases damage with a probability of %s%% by %s%%. | numbers | 28 cards, 1 item, 2 skills |
| 5 | 32 | yes | CriticalDamageReducingPropability | On attack there is a %s%% chance of damage being reduced by %s%%. | numbers | 1 card |
| 5 | 41 | yes | CriticalReceivingIncreased | The chance of receiving a critical hit is increased by %s%%. | number | 65 cards |
| 5 | 42 | yes | CriticalReceivingDecreased | Probability to receive critical hits is decreased by %s%%. | number | 17 cards, 99 items, 5 monsters |
| 5 | 51 | yes | CriticalDamageFromCriticalIncreased | Damage taken from critical hits is increased by %s%%. | number | 19 cards, 7 monsters |
| 5 | 52 | yes | CriticalDamageFromCriticalDecreased | Damage from critical hits is reduced by %s%%. | number | 30 cards, 114 items, 37 monsters |
| 6 | 11 | yes | SpecialCriticalAlwaysInflict | Always inflicts critical hits. | | 6 cards |
| 6 | 12 | yes | SpecialCriticalAlwaysInflictNegated | Always inflicts critical hits. | | |
| 6 | 21 | yes | SpecialCriticalNeverInflict | Never inflicts critical hits. | | 12 cards |
| 6 | 22 | yes | SpecialCriticalNeverInflictNegated | Never inflicts critical hits. | | |
| 6 | 31 | yes | SpecialCriticalAlwaysReceives | Always receives critical hits. | | 7 cards |
| 6 | 32 | yes | SpecialCriticalAlwaysReceivesNegated | Always receives critical hits. | | |
| 6 | 41 | yes | SpecialCriticalNeverReceives | Never receives critical hits. | | 14 cards, 17 monsters |
| 6 | 42 | yes | SpecialCriticalNeverReceivesNegated | Never receives critical hits. | | |
| 6 | 51 | yes | SpecialCriticalInflictingChancePercent | Inflicts critical hits with a chance of %s%%. | number | 1 card |
| 6 | 52 | yes | SpecialCriticalReceivingChancePercent | Receives a critical hit with the chance of %s%%. | number | 1 card |
| 7 | 11 | yes | ElementFireIncreased | Fire element is increased by %s. | number | 8 cards, 53 items, 164 skills |
| 7 | 12 | yes | ElementFireDecreased | Fire element is decreased by %s. | number | |
| 7 | 21 | yes | ElementWaterIncreased | Water element is increased by %s. | number | 12 cards, 46 items, 168 skills |
| 7 | 22 | yes | ElementWaterDecreased | Water element is decreased by %s. | number | 4 cards, 1 item |
| 7 | 31 | yes | ElementLightIncreased | Light element is increased by %s. | number | 5 cards, 38 items, 147 skills, 2 monsters |
| 7 | 32 | yes | ElementLightDecreased | Light element is decreased by %s. | number | 2 cards |
| 7 | 41 | yes | ElementDarkIncreased | Shadow element is increased by %s. | number | 18 cards, 43 items, 174 skills |
| 7 | 42 | yes | ElementDarkDecreased | Shadow element is decreased by %s. | number | 1 card |
| 7 | 51 | yes | ElementAllIncreased | All element energies are increased by %s. | number | 16 cards, 223 items, 10 skills |
| 7 | 52 | yes | ElementAllDecreased | All element energies are reduced by %s. | number | 21 cards |
| 8 | 11 | yes | IncreaseDamageIncreasingPropability | Provides a %s%% chance to increase attack power by %s%%. | numbers | 15 cards, 162 items, 1 skill, 11 monsters |
| 8 | 12 | yes | IncreaseDamageDecreasingPropability | Provides a %s%% chance to reduce damage by %s%%. | numbers | 44 cards |
| 8 | 21 | yes | IncreaseDamageFireIncreased | Fire element is increased by %s. | number | 1 item |
| 8 | 22 | yes | IncreaseDamageFireDecreased | Fire element is decreased by %s. | number | |
| 8 | 31 | yes | IncreaseDamageWaterIncreased | Water element is increased by %s. | number | |
| 8 | 32 | yes | IncreaseDamageWaterDecreased | Water element is decreased by %s. | number | |
| 8 | 41 | yes | IncreaseDamageLightIncreased | Light element is increased by %s. | number | |
| 8 | 42 | yes | IncreaseDamageLightDecreased | Light element is decreased by %s. | number | |
| 8 | 51 | yes | IncreaseDamageDarkIncreased | Shadow element is increased by %s. | number | 1 skill |
| 8 | 52 | yes | IncreaseDamageDarkDecreased | Shadow element is decreased by %s. | number | |
| 9 | 11 | yes | DefenceAllIncreased | All defence powers are increased by %s. | number | 31 cards, 38 items, 18 skills, 7 monsters |
| 9 | 12 | yes | DefenceAllDecreased | All defence powers are decreased by %s. | number | 19 cards |
| 9 | 21 | yes | DefenceMeleeIncreased | Melee defence is increased by %s. | number | 2 cards, 19 items, 6 skills |
| 9 | 22 | yes | DefenceMeleeDecreased | Melee defence is decreased by %s. | number | 11 cards |
| 9 | 31 | yes | DefenceRangedIncreased | Ranged defence is increased by %s. | number | 3 cards, 20 items, 6 skills |
| 9 | 32 | yes | DefenceRangedDecreased | Ranged defence is decreased by %s. | number | 12 cards |
| 9 | 41 | yes | DefenceMagicalIncreased | Magic defence is increased by %s. | number | 1 card, 23 items, 6 skills |
| 9 | 42 | yes | DefenceMagicalDecreased | Magic defence is reduced by %s. | number | 7 cards |
| 9 | 51 | yes | DefenceDefenceLevelIncreased | Defence level is increased by %s. | number | 16 cards, 11 items |
| 9 | 52 | yes | DefenceDefenceLevelDecreased | Defence level is decreased by %s. | number | 50 cards |
| 10 | 11 | yes | DodgeAndDefencePercentDodgeIncreased | Dodge is increased by %s. | number | 32 cards, 58 items, 6 skills, 8 monsters |
| 10 | 12 | yes | DodgeAndDefencePercentDodgeDecreased | Dodge is decreased by %s. | number | 8 cards |
| 10 | 21 | yes | DodgeAndDefencePercentDodgingMeleeIncreased | Dodging of melee attacks is increased by %s. | number | 1 card, 2 items |
| 10 | 22 | yes | DodgeAndDefencePercentDodgingMeleeDecreased | Dodging of melee attacks is decreased by %s. | number | 2 cards |
| 10 | 31 | yes | DodgeAndDefencePercentDodgingRangedIncreased | Dodging of ranged attacks is increased by %s. | number | 1 card, 1 item |
| 10 | 32 | yes | DodgeAndDefencePercentDodgingRangedDecreased | Dodging of ranged attacks is decreased by %s. | number | 14 cards |
| 10 | 41 | yes | DodgeAndDefencePercentDefenceIncreased | Defence is increased by %s%%. | number | 70 cards, 25 items |
| 10 | 42 | yes | DodgeAndDefencePercentDefenceReduced | Defence power is reduced by %s%%. | number | 93 cards |
| 10 | 51 | yes | DodgeAndDefencePercentAct8MonsterDamageIncreased | Increases damage to all monsters in Act 8 (excluding raids) and the Act 8 Land of Life by %s%%. | number | 2 cards, 13 items |
| 10 | 52 | yes | DodgeAndDefencePercentAct8MonsterDamageTakenReduced | Reduces damage from all monsters in Act 8 (excluding raids) and the Act 8 Land of Life by %s%%. | number | 4 items |
| 11 | 11 | yes | DamageTakenChanceAllIncreased | There is a %s%% chance that damage taken from all attacks is increased by %s%%. | numbers | 26 cards, 3 monsters |
| 11 | 12 | yes | DamageTakenChanceAllDecreased | There is a %s%% chance that damage from all attacks is reduced by %s%%. | numbers | 24 cards, 97 items, 191 monsters |
| 11 | 21 | yes | DamageTakenChanceMeleeIncreased | There is a %s%% chance that damage taken from melee attacks is increased by %s%%. | numbers | 12 cards |
| 11 | 22 | yes | DamageTakenChanceMeleeDecreased | There is a %s%% chance that damage from melee attacks is reduced by %s%%. | numbers | 13 items, 80 monsters |
| 11 | 31 | yes | DamageTakenChanceRangedIncreased | There is a %s%% chance that damage taken from ranged attacks is increased by %s%%. | numbers | 11 cards, 7 monsters |
| 11 | 32 | yes | DamageTakenChanceRangedDecreased | There is a %s%% chance that damage from ranged attacks is reduced by %s%%. | numbers | 12 items, 86 monsters |
| 11 | 41 | yes | DamageTakenChanceMagicalIncreased | There is a %s%% chance that damage taken from magic attacks is increased by %s%%. | numbers | 11 cards, 15 monsters |
| 11 | 42 | yes | DamageTakenChanceMagicalDecreased | There is a %s%% chance that damage from magic attacks is reduced by %s%%. | numbers | 10 items, 77 monsters |
| 11 | 51 | yes | BlockCriticalDamageReducedPerHit | Final damage from incoming critical hits is reduced by %s%% per critical hit (max. %s hits). | numbers | 11 cards |
| 11 | 52 | yes | BlockCriticalDamageReducedPerHitNegated | Final damage from incoming critical hits is reduced by %s%% per critical hit (max. %s hits). | numbers | |
| 12 | 11 | yes | AbsorptionAllAttackIncreased | All attacks below level (+%s) cause %s%% more damage. | numbers | |
| 12 | 12 | yes | AbsorptionAllAttackDecreased | All attacks below level (+%s) cause %s%% less damage. | numbers | 2 items, 3 monsters |
| 12 | 21 | yes | AbsorptionMeleeAttackIncreased | Melee attacks below level (+%s) cause %s%% more damage. | numbers | |
| 12 | 22 | yes | AbsorptionMeleeAttacklDecreased | Melee attacks below level (+%s) cause %s%% less damage. | numbers | 1 item |
| 12 | 31 | yes | AbsorptionRangedAttackIncreased | Ranged attacks below level (+%s) cause %s%% more damage. | numbers | |
| 12 | 32 | yes | AbsorptionRangedAttackDecreased | Ranged attacks below level (+%s) cause %s%% less damage. | numbers | 1 item |
| 12 | 41 | yes | AbsorptionMagicalAttackIncreased | Magic attacks below level (+%s) cause %s%% more damage. | numbers | |
| 12 | 42 | yes | AbsorptionMagicalAttacksDecreased | Magic attacks below level (+%s) cause %s%% less damage. | numbers | 1 item |
| 12 | 51 | yes | AbsorptionMaxHpAsDamage | Absorb %s%% of your max HP as damage. | number | 11 cards |
| 12 | 52 | yes | AbsorptionMaxHpAsDamageNegated | Absorb %s%% of your max HP as damage. | number | |
| 13 | 11 | yes | ElementResistanceAllIncreased | All elemental resistance is increased by %s. | number | 60 cards, 178 items, 3 skills, 3 monsters |
| 13 | 12 | yes | ElementResistanceAllDecreased | All elemental resistances are decreased by %s. | number | 65 cards |
| 13 | 21 | yes | ElementResistanceFireIncreased | Fire resistance is increased by %s. | number | 12 cards, 39 items |
| 13 | 22 | yes | ElementResistanceFireDecreased | Fire resistance is decreased by %s. | number | 40 cards |
| 13 | 31 | yes | ElementResistanceWaterIncreased | Water resistance is increased by %s. | number | 6 cards, 74 items |
| 13 | 32 | yes | ElementResistanceWaterDecreased | Water resistance is decreased by %s. | number | 22 cards |
| 13 | 41 | yes | ElementResistanceLightIncreased | Light resistance is increased by %s. | number | 6 cards, 81 items |
| 13 | 42 | yes | ElementResistanceLightDecreased | Light resistance is decreased by %s. | number | 18 cards |
| 13 | 51 | yes | ElementResistanceDarkIncreased | Shadow resistance is increased by %s. | number | 21 cards, 58 items |
| 13 | 52 | yes | ElementResistanceDarkDecreased | Shadow resistance is decreased by %s. | number | 43 cards |
| 14 | 11 | yes | EnemyElementResistanceAllIncreased | Increases the enemy's elemental resistances by %s. | number | |
| 14 | 12 | yes | EnemyElementResistanceAllDecreased | Reduces the enemy's elemental resistances by %s. | number | 13 cards, 177 items, 4 skills, 93 monsters |
| 14 | 21 | yes | EnemyElementResistanceFireIncreased | Increases the enemy's fire resistance by %s. | number | |
| 14 | 22 | yes | EnemyElementResistanceFireDecreased | Reduces the enemy's fire resistance by %s. | number | 5 cards, 7 items |
| 14 | 31 | yes | EnemyElementResistanceWaterIncreased | Increases the enemy's water resistance by %s. | number | |
| 14 | 32 | yes | EnemyElementResistanceWaterDecreased | Reduces the enemy's water resistance by %s. | number | 4 cards, 6 items |
| 14 | 41 | yes | EnemyElementResistanceLightIncreased | Increases the enemy's light resistance by %s. | number | 1 card |
| 14 | 42 | yes | EnemyElementResistanceLightDecreased | Reduces the enemy's light resistance by %s. | number | 5 cards, 4 items |
| 14 | 51 | yes | EnemyElementResistanceDarkIncreased | Increases the enemy's shadow resistance by %s. | number | 1 card |
| 14 | 52 | yes | EnemyElementResistanceDarkDecreased | Reduces the enemy's shadow resistance by %s. | number | 3 cards, 3 items, 1 skill |
| 15 | 11 | yes | DamageDamageIncreased | Damage taken from all attacks is increased by %s%%. | number | 85 cards |
| 15 | 12 | yes | DamageDamageDecreased | Damage taken is reduced by %s%%. | number | 108 cards, 1 item, 10 monsters |
| 15 | 21 | yes | DamageMeleeIncreased | Damage taken from melee attacks is increased by %s%%. | number | 13 cards |
| 15 | 22 | yes | DamageMeleeDecreased | Melee damage is decreased by %s%%. | number | 2 cards, 2 items |
| 15 | 31 | yes | DamageRangedIncreased | Damage taken from ranged attacks is increased by %s%%. | number | 16 cards |
| 15 | 32 | yes | DamageRangedDecreased | Ranged damage is decreased by %s%%. | number | 5 cards, 1 item |
| 15 | 41 | yes | DamageMagicalIncreased | Damage taken from magic attacks is increased by %s%%. | number | 5 cards |
| 15 | 42 | yes | DamageMagicalDecreased | Magic damage is decreased by %s%%. | number | 2 cards, 1 item |
| 15 | 51 | yes | DamageHpPerAttackReceived | Increases HP by %s%% of max. HP for every attack received (max. %s times). | numbers | 9 cards |
| 15 | 52 | yes | DamageMpPerAttackReceived | Increases MP by %s%% of max. MP for every attack received (max. %s times). | numbers | 4 cards |
| 16 | 11 | yes | GuarantedDodgeRangedAttackAttackHitChance | There is a %s%% chance that every attack hits. | number | 27 cards, 233 skills, 62 monsters |
| 16 | 12 | yes | GuarantedDodgeRangedAttackAttackHitChanceNegated | There is a %s%% chance that every attack hits. | number | |
| 16 | 21 | yes | GuarantedDodgeRangedAttackAlwaysDodgePropability | Always dodge the target with a probability of %s%%. | number | 16 cards |
| 16 | 22 | yes | GuarantedDodgeRangedAttackAlwaysDodgePropabilityNegated | Always dodge the target with a probability of %s%%. | number | |
| 16 | 31 | yes | GuarantedDodgeRangedAttackNoPenalty | No penalty for ranged attacks at close range. | | 21 skills, 2 monsters |
| 16 | 32 | yes | GuarantedDodgeRangedAttackNoPenaltyNegated | No penalty for ranged attacks at close range. | | 3 cards |
| 16 | 41 | yes | GuarantedDodgeRangedAttackDistanceDamageIncreasing | Ranged attack power increases with the distance to the enemy. | | |
| 16 | 42 | yes | GuarantedDodgeRangedAttackDistanceDamageIncreasingNegated | Ranged attack power increases with the distance to the enemy. | | |
| 16 | 51 | yes | GuarantedDodgeRangedAttackFairyDamagePerDebuff | The damage from the equipped fairy is increased by %s per debuff. | number | 10 cards |
| 17 | 11 | yes | MoraleMoraleIncreased | Morale stat is increased by %s. | number | 2 cards, 9 items |
| 17 | 12 | yes | MoraleMoraleDecreased | Morale stat is decreased by %s. | number | 3 cards |
| 17 | 21 | yes | MoraleMoraleDoubled | Morale stat is doubled. | | |
| 17 | 22 | yes | MoraleMoraleHalved | Morale stat is halved. | | |
| 17 | 31 | yes | MoraleLockMorale | No impact on morale stat. | | 2 items, 67 monsters |
| 17 | 32 | yes | MoraleLockMoraleNegated | No impact on morale stat. | | |
| 17 | 41 | yes | MoraleSkillCooldownIncreased | Skill cooldown is increased by %s%%. | number | 29 cards |
| 17 | 42 | yes | MoraleSkillCooldownDecreased | Reduces skill cooldowns by %s%% (max. 80%%). | number | 95 cards, 4 items |
| 17 | 51 | yes | MoraleIgnoreEnemyMorale | Ignores the enemy's morale when attacking. | | 10 monsters |
| 17 | 52 | yes | MoraleIgnoreEnemyMoraleNegated | Ignores the enemy's morale when attacking. | | |
| 18 | 11 | yes | CastingEffectDurationIncreased | Effect duration is increased by %s%%. | number | 2 cards |
| 18 | 12 | yes | CastingEffectDurationDecreased | Effect duration is decreased by %s%%. | number | |
| 18 | 21 | yes | CastingManaForSkillsIncreased | Mana for using skills is increased by %s%%. (Includes magic.) | number | 24 cards |
| 18 | 22 | yes | CastingManaForSkillsDecreased | Mana for using skills is decreased by %s%%. (Includes magic.) | number | 17 cards, 9 items |
| 18 | 31 | yes | CastingAttackSpeedIncreased | Attack speed is increased by %s%%. | number | |
| 18 | 32 | yes | CastingAttackSpeedDecreased | Attack speed is decreased by %s%%. | number | |
| 18 | 41 | yes | CastingCastingSkillFailed | Casting skill failed (including magic) | | 1 card |
| 18 | 42 | yes | CastingCastingSkillFailedNegated | Casting skill failed (including magic) | | |
| 18 | 51 | yes | CastingInterruptCasting | Interrupt casting (including magic) | | 1 card |
| 18 | 52 | yes | CastingInterruptCastingNegated | Interrupt casting (including magic) | | |
| 19 | 11 | yes | MoveMovementImpossible | Movement impossible | | 183 cards, 4 monsters |
| 19 | 12 | yes | MoveMovementImpossibleNegated | Movement impossible | | |
| 19 | 21 | yes | MoveMoveSpeedIncreased | Movement speed is increased by %s%%. | number | 1 item |
| 19 | 22 | yes | MoveMoveSpeedDecreased | Movement speed is decreased by %s%%. | number | 9 cards |
| 19 | 31 | yes | MoveSpeedWhileHiddenIncreased | Your movement speed is increased by %s while you are hidden. | number | 4 items |
| 19 | 32 | yes | MoveSpeedWhileHiddenDecreased | Your movement speed is decreased by %s while you are hidden. | number | |
| 19 | 41 | yes | MoveMovementSpeedIncreased | Movement speed is increased by %s. | number | 220 cards, 202 items, 4 monsters |
| 19 | 42 | yes | MoveMovementSpeedDecreased | Movement speed is decreased by %s. | number | 261 cards, 1 item, 5 monsters |
| 19 | 51 | yes | MoveTempMaximized | Your speed is temporarily maximised. | | 1 card |
| 19 | 52 | yes | MoveTempMaximizedNegated | Your speed is temporarily maximised. | | |
| 20 | 11 | yes | ReflectionHpIncreased | HP is increased by %s%% of the damage dealt (up to 10%% of the max. HP of the player with the buff per attack). | number | 12 cards, 4 monsters |
| 20 | 12 | yes | ReflectionHpDecreased | HP is decreased by %s%% of the damage dealt (up to 50%% of the max. HP of the player with the buff). | number | 34 cards |
| 20 | 21 | yes | ReflectionMpIncreased | MP is increased by %s%% of the damage dealt (up to 10%% of the max. MP of the player with the buff per attack). | number | 1 card |
| 20 | 22 | yes | ReflectionMpDecreased | MP is decreased by %s%% of damage given. | number | |
| 20 | 31 | yes | ReflectionEnemyHpIncreased | Enemy's HP is increased by %s%% of the damage I have received. | number | 1 card |
| 20 | 32 | yes | ReflectionEnemyHpDecreased | Enemy's HP is decreased by %s%% of the damage you take (up to 50%% of the max. HP of the player with the buff). | number | 14 cards, 1 item |
| 20 | 41 | yes | ReflectionEnemyMpIncreased | Enemy's MP is increased by %s%% of the damage I have received. | number | 1 card |
| 20 | 42 | yes | ReflectionEnemyMpDecreased | Enemy's MP is decreased by %s%% of the damage I have received. | number | 1 monster |
| 20 | 51 | yes | ReflectionUnusedSlot | Do not use this part. | numbers | |
| 20 | 52 | yes | ReflectionRemainingMpLostChance | There is a %s%% chance that %s%% of the remaining MP is lost. | numbers | 2 cards, 6 skills |
| 21 | 11 | yes | DrainAndStealReceiveHpFromMp | Receive %s HP for using %s MP. | numbers | |
| 21 | 12 | yes | DrainAndStealReceiveHpFromMpNegated | Receive %s HP for using %s MP. | numbers | |
| 21 | 21 | yes | DrainAndStealReceiveMpFromHp | Receive %s MP for using %s HP. | numbers | |
| 21 | 22 | yes | DrainAndStealReceiveMpFromHpNegated | Receive %s MP for using %s HP. | numbers | |
| 21 | 31 | yes | DrainAndStealGiveEnemyHp | There's a %s%% chance of giving your enemy %s HP. | numbers | |
| 21 | 32 | yes | DrainAndStealLeechEnemyHp | There's a %s%% chance of leeching %s HP from the enemy. | numbers | 1 item, 15 skills, 16 monsters |
| 21 | 41 | yes | DrainAndStealGiveEnemyMp | There's a %s%% chance of giving your enemy %s MP. | numbers | |
| 21 | 42 | yes | DrainAndStealLeechEnemyMp | There's a %s%% chance of leeching %s MP from your enemy. | numbers | 1 card, 1 item, 2 skills, 3 monsters |
| 21 | 51 | yes | DrainAndStealConvertEnemyMptoHp | Converts %s of enemy's MP into HP. | number | |
| 21 | 52 | yes | DrainAndStealConvertEnemyHptoMp | Converts %s HP from enemy into your MP. | number | 2 skills |
| 22 | 11 | yes | HealingBurningAndCastingRestoreHp | Restores %s HP. | number | 48 cards, 7 items, 8 skills |
| 22 | 12 | yes | HealingBurningAndCastingDecreaseHp | HP is reduced by %s. | number | 276 cards, 1 item, 6 skills |
| 22 | 21 | yes | HealingBurningAndCastingRestoreMp | Restores %s MP. | number | 19 cards, 7 items, 2 skills |
| 22 | 22 | yes | HealingBurningAndCastingDecreaseMp | MP is reduced by %s. | number | 51 cards, 4 items, 9 monsters |
| 22 | 31 | yes | HealingBurningAndCastingRestoreHpWhenCasting | %s HP restored while casting. | number | |
| 22 | 32 | yes | HealingBurningAndCastingDecreaseHpWhenCasting | %s HP lost while casting. | number | 2 cards |
| 22 | 41 | yes | HealingBurningAndCastingRestoreHpWhenCastingInterrupted | %s HP is restored when spell casting is interrupted. | number | |
| 22 | 42 | yes | HealingBurningAndCastingDecreaseHpWhenCastingInterrupted | %s HP is lost when spell casting is interrupted. | number | |
| 22 | 51 | yes | HealingBurningAndCastingHpIncreasedByConsumingMp | %s%% HP is recovered by consuming MP. | number | |
| 22 | 52 | yes | HealingBurningAndCastingHpDecreasedByConsumingMp | Reduces HP by %s%% of MP consumed. | number | 5 cards |
| 23 | 11 | yes | HpmpRestoreDecreasedHp | Restores %s%% of HP lost. | number | 1 card, 2 items, 1 skill |
| 23 | 12 | yes | HpmpDecreaseRemainingHp | Reduces remaining HP by %s%%. | number | 1 card, 1 item, 3 skills |
| 23 | 21 | yes | HpmpRestoreDecreasedMp | Restores %s%% of MP lost. | number | 2 items |
| 23 | 22 | yes | HpmpDecreaseRemainingMp | Reduces remaining MP by %s%%. | number | 2 cards, 1 item, 1 skill |
| 23 | 31 | yes | HpmpHpRestored | %s HP is restored. | number | |
| 23 | 32 | yes | HpmpHpReduced | HP is reduced by %s. | number | |
| 23 | 41 | yes | HpmpMpRestored | %s MP is restored. | number | |
| 23 | 42 | yes | HpmpMpReduced | MP is reduced by %s. | number | 1 card |
| 23 | 51 | yes | HpmpReceiveAdditionalHp | You receive an additional %s HP. (Cannot exceed %s%% of your maximum HP.) | numbers | 1 card, 8 items |
| 23 | 52 | yes | HpmpReceiveAdditionalMp | You receive an additional %s MP. (Cannot exceed %s%% of your maximum MP.) | numbers | 5 items |
| 24 | 11 | yes | SpecialisationBuffResistanceIncreaseDamageAgainst | Increases damage against %s by %s. | race | 20 items, 9 skills |
| 24 | 12 | yes | SpecialisationBuffResistanceReduceDamageAgainst | If %s attacks a player, damage is reduced by %s. | race | |
| 24 | 21 | yes | SpecialisationBuffResistanceIncreaseCriticalAgainst | Critical hit chance against %s is increased by %s. | race | 1 skill |
| 24 | 22 | yes | SpecialisationBuffResistanceReduceCriticalAgainst | If %s attacks a player, the critical hit chance is reduced by %s. | race | |
| 24 | 31 | yes | SpecialisationBuffResistanceResistanceToEffect | %s%% resistance to the effect: %s and lower. | card | 4 cards, 44 items |
| 24 | 32 | yes | SpecialisationBuffResistanceResistanceToEffectNegated | %s%% resistance to the effect: %s and lower. | card | |
| 24 | 41 | yes | SpecialisationBuffResistanceIncreaseDamageInPvp | Increases damage in PvP by %s. | number | |
| 24 | 42 | yes | SpecialisationBuffResistanceDecreaseDamageInPvp | Reduces damage in PvP by %s. | number | |
| 24 | 51 | yes | SpecialisationBuffResistanceRemoveBuffBelowLevel | There is a %s%% chance that buffs below Lv. %s will be removed. | numbers | 14 cards, 1 skill |
| 24 | 52 | yes | SpecialisationBuffResistanceRemoveBadEffects | There is a %s%% probability to remove bad effects of level %s or lower. | numbers | 7 cards, 4 items, 1 skill |
| 25 | 11 | yes | BuffChanceCausing | Has a %s%% probability of causing [%s]. | card | 10 cards, 274 items, 1340 skills, 1007 monsters |
| 25 | 12 | yes | BuffChanceRemoving | There is a %s%% chance that %s will be removed. | card | 3 cards, 5 items, 7 skills |
| 25 | 21 | yes | BuffPreventingBadEffect | High probability of preventing a bad effect. | | 1 card, 10 items |
| 25 | 22 | yes | BuffPreventingBadEffectNegated | High probability of preventing a bad effect. | | |
| 25 | 31 | yes | BuffNearbyObjectsAboveLevel | Nearby objects above level %s are given %s. | card | |
| 25 | 32 | yes | BuffNearbyObjectsBelowLevel | Nearby objects below level %s are given %s. | card | |
| 25 | 41 | yes | BuffEffectResistance | Generates resistance to a certain effect. | | 4 items |
| 25 | 42 | yes | BuffEffectResistanceNegated | Generates resistance to a certain effect. | | |
| 25 | 51 | yes | BuffCancelGroupOfEffects | Cancel effects for a certain group. | | 2 items, 1 skill |
| 25 | 52 | yes | BuffCounteractPoison | Counteracts effects of the poison for a certain target or group. | | 2 skills |
| 26 | 11 | yes | SummonsSummonUponDeath | Summons %s of %s monsters upon death. | monster | 29 monsters |
| 26 | 12 | yes | SummonsSummonUponDeathChance | Upon death there is a %s%% chance of summoning %s. | monster | 6 monsters |
| 26 | 21 | yes | SummonsSummons | Summons %s x %s. | monster | 14 cards, 61 skills, 13 monsters |
| 26 | 22 | yes | SummonsSummonningChance | There's a %s%% chance %s will be summoned. | monster | 2 monsters |
| 26 | 31 | yes | SummonsSummonTrainingDummy | Summons %s of %s monsters. (Training dummy) | monster | 8 items |
| 26 | 32 | yes | SummonsSummonTrainingDummyChance | With a probability of %s%%, %s will be summoned. (Training dummy) | monster | |
| 26 | 41 | yes | SummonsSummonTimedMonsters | Summons %s of %s monsters. (Disappear after a set amount of time) | monster | |
| 26 | 42 | yes | SummonsSummonTimedMonstersChance | With a probability of %s%%, %s will be summoned. (Disappears after a set amount of time) | monster | |
| 26 | 51 | yes | SummonsSummonGhostMp | Summons a ghost with %s MP from %s monsters. | numbers | |
| 26 | 52 | yes | SummonsSummonGhostMpChance | With a probability of %s%%, summons a ghost with %s MP. | numbers | |
| 27 | 11 | yes | SpecialEffectsDecreaseKillerHp | Decreases HP of enemy that killed you by %s%%. | number | 10 monsters |
| 27 | 12 | yes | SpecialEffectsIncreaseKillerHp | Increases HP of enemy that killed you by %s%%. | number | |
| 27 | 21 | yes | SpecialEffectsToPrefferedAttack | Changes to preferred attack with a probability of %s%%. | number | |
| 27 | 22 | yes | SpecialEffectsToNonPrefferedAttack | Changes to non-preferred attack with a probability of %s%%. | number | 2 cards, 5 monsters |
| 27 | 31 | yes | SpecialEffectsGibberish | gibberish is spoken. | | 3 cards |
| 27 | 32 | yes | SpecialEffectsGibberishNegated | gibberish is spoken. | | |
| 27 | 41 | yes | SpecialEffectsAbleToFightPvp | Able to fight against people in PvP mode. | | 1 card |
| 27 | 42 | yes | SpecialEffectsAbleToFightPvpNegated | Able to fight against people in PvP mode. | | |
| 27 | 51 | yes | SpecialEffectsShadowAppears | A shadowy figure appears. | | 18 cards |
| 27 | 52 | yes | SpecialEffectsShadowAppearsNegated | A shadowy figure appears. | | |
| 28 | 11 | yes | CaptureCaptureAnimal | Capture animals that are of a lower level than you to turn them into your pets. | | 5 skills |
| 28 | 12 | yes | CaptureCaptureAnimalNegated | Capture animals that are of a lower level than you to turn them into your pets. | | |
| 28 | 21 | yes | CaptureCanHuntSheep | Can hunt sheep. | | 1 skill |
| 28 | 22 | yes | CaptureCanHuntSheepNegated | Can hunt sheep. | | |
| 28 | 31 | yes | CaptureThrowAcorn | Throw the acorn as hard as you can. | | 2 skills |
| 28 | 32 | yes | CaptureThrowAcornNegated | Throw the acorn as hard as you can. | | |
| 28 | 41 | yes | CapturePetTrainingExperienceIncreased | The pet gains %s%% more training experience. | number | 3 cards, 4 items |
| 28 | 42 | yes | CapturePetTrainingExperienceIncreasedNegated | The pet gains %s%% more training experience. | number | |
| 28 | 51 | yes | CaptureAdditionalEssenceChance | There's a %s%% chance to get an additional essence when extracting the essence from %s-star pets. | numbers | 1 card, 1 item |
| 28 | 52 | yes | CaptureAdditionalEssenceChanceNegated | There's a %s%% chance to get an additional essence when extracting the essence from %s-star pets. | numbers | |
| 29 | 11 | yes | SpecialDamageAndExplosionsChanceExplosion | There is a %s%% chance of causing an explosion which inflicts %s damage. | numbers | 1 skill |
| 29 | 12 | yes | SpecialDamageAndExplosionsChanceExplosionNegated | There is a %s%% chance of causing an explosion which inflicts %s damage. | numbers | |
| 29 | 21 | yes | SpecialDamageAndExplosionsExplosionCauses | Within a radius of %s fields the explosion causes %s damage. | numbers | 2 skills, 5 monsters |
| 29 | 22 | yes | SpecialDamageAndExplosionsExplosionCausesNegated | Within a radius of %s fields the explosion causes %s damage. | numbers | |
| 29 | 31 | yes | SpecialDamageAndExplosionsSurroundingDamage | Causes damage with a chance of %s%% in %s surrounding fields. | numbers | 18 cards, 62 monsters |
| 29 | 32 | yes | SpecialDamageAndExplosionsSurroundingDamageNegated | Causes damage with a chance of %s%% in %s surrounding fields. | numbers | |
| 29 | 41 | yes | SpecialDamageAndExplosionsCooldownNotReducible | This is not affected by buffs which reduce the cooldown. | | |
| 29 | 42 | yes | SpecialDamageAndExplosionsCooldownNotReducibleNegated | This is not affected by buffs which reduce the cooldown. | | |
| 29 | 51 | yes | SpecialDamageAndExplosionsEffectEndsAfterAttacks | After %s attacks, the %s effect will be removed. | card | 1 card |
| 29 | 52 | yes | SpecialDamageAndExplosionsEffectEndsAfterAttacksNegated | After %s attacks, the %s effect will be removed. | card | |
| 30 | 11 | yes | SpecialEffects2FocusEnemy | Draws enemy's attention to you. | | 1 skill |
| 30 | 12 | yes | SpecialEffects2RemoveEnemyAttention | Removes enemy's attention from you. | | |
| 30 | 21 | yes | SpecialEffects2TeleportInRadius | Teleports you within a radius of %s fields. | number | 10 skills |
| 30 | 22 | yes | SpecialEffects2TeleportInRadiusNegated | Teleports you within a radius of %s fields. | number | |
| 30 | 31 | yes | SpecialEffects2MainWeaponCausingChance | With a probability of %s%%, using the main weapon causes %s. | card | 1 card |
| 30 | 32 | yes | SpecialEffects2MainWeaponCausingChanceNegated | With a probability of %s%%, using the main weapon causes %s. | card | |
| 30 | 41 | yes | SpecialEffects2SecondaryWeaponCausingChance | With a probability of %s%%, using the secondary weapon causes %s. | card | 5 cards |
| 30 | 42 | yes | SpecialEffects2SecondaryWeaponCausingChanceNegated | With a probability of %s%%, using the secondary weapon causes %s. | card | |
| 30 | 51 | yes | SpecialEffects2BefriendMonsters | Certain monster groups mistake you as a friend. | | 1 item |
| 30 | 52 | yes | SpecialEffects2BefriendMonstersNegated | Certain monster groups mistake you as a friend. | | |
| 31 | 11 | yes | CalculatingLevelCalculatedAttackLevel | Calculated Attack Level 0 | number | 1 card |
| 31 | 12 | yes | CalculatingLevelCalculatedAttackLevelNegated | Calculated Attack Level 0 | number | |
| 31 | 21 | yes | CalculatingLevelCalculatedDefenceLevel | Calculated Defence Level 0 | number | 2 cards |
| 31 | 22 | yes | CalculatingLevelCalculatedDefenceLevelNegated | Calculated Defence Level 0 | number | |
| 31 | 31 | yes | CalculatingLevelMeleeDefenceIncreased | Melee defence is increased by %s%%. | number | 1 item |
| 31 | 32 | yes | CalculatingLevelMeleeDefenceReduced | Melee defence is reduced by %s%%. | number | 1 card |
| 31 | 41 | yes | CalculatingLevelRangedDefenceIncreased | Ranged defence is increased by %s%%. | number | 1 item |
| 31 | 42 | yes | CalculatingLevelRangedDefenceReduced | Ranged defence is reduced by %s%%. | number | |
| 31 | 51 | yes | CalculatingLevelMagicDefenceIncreased | Magic defence is increased by %s%%. | number | 1 item |
| 31 | 52 | yes | CalculatingLevelMagicDefenceReduced | Magic defence is reduced by %s%%. | number | |
| 32 | 11 | yes | RecoveryHpRecoveryIncreased | HP recovery is increased by %s. | number | 5 items, 4 skills |
| 32 | 12 | yes | RecoveryHpRecoveryDecreased | HP recovery is reduced by %s. | number | 3 cards |
| 32 | 21 | yes | RecoveryMpRecoveryIncreased | MP recovery is increased by %s. | number | 3 items, 4 skills |
| 32 | 22 | yes | RecoveryMpRecoveryDecreased | MP recovery is decreased by %s. | number | |
| 32 | 31 | yes | RecoveryMpRecoveryPercentIncreased | MP recovery is increased by %s%%. | number | 1 item |
| 32 | 32 | yes | RecoveryMpRecoveryPercentReduced | MP recovery is reduced by %s%%. | number | |
| 32 | 41 | yes | RecoveryMaxHpIncreased | Increases maximum HP by %s%%. | number | 19 cards |
| 32 | 42 | yes | RecoveryMaxHpDecreased | Decreases maximum HP by %s%%. | number | |
| 32 | 51 | yes | RecoveryMaxMpIncreased | Increases maximum MP by %s%%. | number | 22 cards |
| 32 | 52 | yes | RecoveryMaxMpDecreased | Decreases maximum MP by %s%%. | number | |
| 33 | 11 | yes | MaxHpmpMaximumHpIncreased | Maximum HP is increased by %s. | number | 434 items, 11 skills |
| 33 | 12 | yes | MaxHpmpMaximumHpDecreased | Maximum HP is decreased by %s. | number | 1 card |
| 33 | 21 | yes | MaxHpmpMaximumMpIncreased | Maximum MP is increased by %s. | number | 1 card, 283 items, 11 skills |
| 33 | 22 | yes | MaxHpmpMaximumMpDecreased | Maximum MP is decreased by %s. | number | |
| 33 | 31 | yes | MaxHpmpIncreasesMaximumHp | Increases maximum HP by %s%%. | number | 9 cards |
| 33 | 32 | yes | MaxHpmpDecreasesMaximumHp | Decreases maximum HP by %s%%. | number | |
| 33 | 41 | yes | MaxHpmpIncreasesMaximumMp | Increases maximum MP by %s%%. | number | 5 cards |
| 33 | 42 | yes | MaxHpmpDecreasesMaximumMp | Decreases maximum MP by %s%%. | number | |
| 33 | 51 | yes | MaxHpmpMaximumHpmpIncreased | Ancelloan's Apparition. Increases both maximum HP and MP by %s%%. | number | 2 cards |
| 33 | 52 | yes | MaxHpmpMaximumHpmpDecreased | Ancelloan's Apparition. Reduces both maximum HP and MP by %s%%. | number | |
| 34 | 11 | yes | MultAttackAllAttackIncreased | Increases attack power by a factor of %s. | number | 4 cards, 1 skill |
| 34 | 12 | yes | MultAttackAllAttackDecreased | Reduces attack power by a factor of %s. | number | 1 card |
| 34 | 21 | yes | MultAttackMeleeAttackIncreased | Melee attack power is increased %s times. | number | 1 card |
| 34 | 22 | yes | MultAttackMeleeAttackDecreased | Melee attack power is decreased %s times. | number | |
| 34 | 31 | yes | MultAttackRangedAttackIncreased | Ranged attack power is increased %s times. | number | |
| 34 | 32 | yes | MultAttackRangedAttackDecreased | Ranged attack power is decreased %s times. | number | |
| 34 | 41 | yes | MultAttackMagicalAttackIncreased | Magic attack power is increased %s times. | number | 1 card |
| 34 | 42 | yes | MultAttackMagicalAttackDecreased | Magic attack power is decreased %s times. | number | |
| 34 | 51 | yes | MultAttackDamageTakenReducedByMissingHp | Damage taken is reduced by (percentage missing HP/%s)%%. | number | 7 cards |
| 34 | 52 | yes | MultAttackDamageDealtIncreasedByMissingHp | Damage dealt is increased by (percentage missing HP/%s)%%. | number | 4 cards |
| 35 | 11 | yes | MultDefenceAllDefenceIncreased | Increases defence by a factor of %s. | number | 1 card |
| 35 | 12 | yes | MultDefenceAllDefenceDecreased | Reduces defence by a factor of %s. | number | |
| 35 | 21 | yes | MultDefenceMeleeDefenceIncreased | Increases melee defence by a factor of %s. | number | 1 card |
| 35 | 22 | yes | MultDefenceMeleeDefenceDecreased | Reduces melee defence by a factor of %s. | number | |
| 35 | 31 | yes | MultDefenceRangedDefenceIncreased | Increases ranged defence by a factor of %s. | number | 1 card |
| 35 | 32 | yes | MultDefenceRangedDefenceDecreased | Reduces ranged defence by a factor of %s. | number | |
| 35 | 41 | yes | MultDefenceMagicalDefenceIncreased | Increases magic defence by a factor of %s. | number | 1 card |
| 35 | 42 | yes | MultDefenceMagicalDefenceDecreased | Decreases magic defence by a factor of %s. | number | |
| 35 | 51 | yes | MultDefenceDamageReducedPerDebuffStack | Damage is reduced by %s%% per debuff stack (max. %s%%). | numbers | 6 cards |
| 35 | 52 | yes | MultDefenceDamageIncreasedPerDebuffStack | Damage is increased by %s%% per debuff stack (max. %s%%). | numbers | 4 cards |
| 36 | 11 | yes | TimeCircleSkillsGatherEnergy | Gather %s points for the next attack. | number | 1 card, 1 item |
| 36 | 12 | yes | TimeCircleSkillsGatherEnergyNegated | Gather %s points for the next attack. | number | |
| 36 | 21 | yes | TimeCircleSkillsDisableHpConsumption | No HP consumption | | 6 cards, 2 monsters |
| 36 | 22 | yes | TimeCircleSkillsDisableHpRecovery | No HP recovery | | 8 cards |
| 36 | 31 | yes | TimeCircleSkillsDisableMpConsumption | No MP consumption | | 1 card |
| 36 | 32 | yes | TimeCircleSkillsDisableMpRecovery | No MP recovery | | |
| 36 | 41 | yes | TimeCircleSkillsCancelAllBuff | Cancels all buffs. | | 3 monsters |
| 36 | 42 | yes | TimeCircleSkillsCancelAllBuffNegated | Cancels all buffs. | | |
| 36 | 51 | yes | TimeCircleSkillsItemCannotBeUsed | The item cannot be used. | | 5 cards |
| 36 | 52 | yes | TimeCircleSkillsItemCannotBeUsedNegated | The item cannot be used. | | |
| 37 | 11 | yes | RecoveryAndDamagePercentHpRecovered | %s%% HP is recovered. | number | 66 cards, 5 items |
| 37 | 12 | yes | RecoveryAndDamagePercentHpReduced | HP is reduced by %s%%. | number | 19 cards, 7 skills |
| 37 | 21 | yes | RecoveryAndDamagePercentMpRecovered | %s%% MP is recovered. | number | 27 cards, 5 items, 1 skill |
| 37 | 22 | yes | RecoveryAndDamagePercentMpReduced | MP is reduced by %s%%. | number | 1 card, 2 skills |
| 37 | 31 | yes | RecoveryAndDamagePercentDecreaseEnemyHp | Decreases the opponent's HP by %s%%. | number | 112 skills, 89 monsters |
| 37 | 32 | yes | RecoveryAndDamagePercentDecreaseSelfHp | The damage causes HP to decrease by %s%%. | number | 78 monsters |
| 37 | 41 | yes | RecoveryAndDamagePercentHpPerDebuffStackIncreased | HP is increased by %s%% per debuff stack (max. %s%%). | numbers | 6 cards |
| 37 | 42 | yes | RecoveryAndDamagePercentHpPerDebuffStackReduced | HP is reduced by %s%% per debuff stack (max. %s%%). | numbers | |
| 37 | 51 | yes | RecoveryAndDamagePercentEnemyHpDrained | The enemy's HP is reduced by %s. The caster gains %s%% of this. | numbers | 6 cards |
| 37 | 52 | yes | RecoveryAndDamagePercentEnemyMpDrained | The enemy's MP is reduced by (caster level*2). The caster gains %s%% of this. | numbers | |
| 38 | 11 | yes | CountSummon | Summons %s of %s monsters when MP reaches 0. | monster | 11 monsters |
| 38 | 12 | yes | CountSummonChance | With a probability of %s%%, summons %s when MP reaches 0. | monster | |
| 38 | 21 | yes | CountBelialReflectsToAllies | Belial reflects your attacks and inflicts damage on your allies. | | |
| 38 | 22 | yes | CountBelialReflectsToAlliesNegated | Belial reflects your attacks and inflicts damage on your allies. | | |
| 38 | 31 | yes | CountFinalCriticalDamageIncreased | The final damage from critical hits is increased by %s%%. | number | 12 cards |
| 38 | 32 | yes | CountCriticalDamageReduced | The damage from critical hits is reduced by %s%%. | number | |
| 38 | 41 | yes | CountCriticalDamageTakenIncreased | When you're defending, the damage from critical hits is increased by %s%%. | number | |
| 38 | 42 | yes | CountCriticalDamageTakenReduced | When you're defending, the damage from critical hits is reduced by %s%%. | number | 14 cards |
| 38 | 51 | yes | CountSummonsNpcs | Summons %s NPCs (%s) | monster | 9 monsters |
| 38 | 52 | yes | CountSummonsNpcsNegated | Summons %s NPCs (%s) | monster | |
| 39 | 11 | yes | NoDefeatAndNoDamageDecreaseHpNoDeath | Decreases HP without dying. | | 17 monsters |
| 39 | 12 | yes | NoDefeatAndNoDamageDecreaseHpNoKill | Decreases HP without killing. | | 15 monsters |
| 39 | 21 | yes | NoDefeatAndNoDamageNeverReceiveDamage | Never receives damage. | | 1 card |
| 39 | 22 | yes | NoDefeatAndNoDamageNeverCauseDamage | Never causes damage. | | 1 card |
| 39 | 31 | yes | NoDefeatAndNoDamageTransferAttackPower | Enemy's attack power becomes your own. | | 2 cards |
| 39 | 32 | yes | NoDefeatAndNoDamageTransferAttackPowerNegated | Enemy's attack power becomes your own. | | |
| 39 | 41 | yes | NoDefeatAndNoDamageMaxHpIncreased | Increases maximum HP by %s%%. | number | 2 items |
| 39 | 42 | yes | NoDefeatAndNoDamageMaxHpDecreased | Decreases maximum HP by %s%%. | number | |
| 39 | 51 | yes | NoDefeatAndNoDamageMaxMpIncreased | Increases maximum MP by %s%%. | number | |
| 39 | 52 | yes | NoDefeatAndNoDamageMaxMpDecreased | Decreases maximum MP by %s%%. | number | |
| 40 | 11 | yes | SpecialActionsPushBack | Push your opponent back %s fields. | number | 49 skills |
| 40 | 12 | yes | SpecialActionsPushBackNegated | Push your opponent back %s fields. | number | |
| 40 | 21 | yes | SpecialActionsDrawEnemies | Draws enemies to %s fields away from you. | number | 65 skills |
| 40 | 22 | yes | SpecialActionsDrawEnemiesNegated | Draws enemies to %s fields away from you. | number | |
| 40 | 31 | yes | SpecialActionsCharge | Charge at enemies within %s fields. | number | 21 skills |
| 40 | 32 | yes | SpecialActionsChargeNegated | Charge at enemies within %s fields. | number | |
| 40 | 41 | yes | SpecialActionsRunAway | Run away from the enemy. | | 11 cards |
| 40 | 42 | yes | SpecialActionsRunAwayNegated | Run away from the enemy. | | |
| 40 | 51 | yes | SpecialActionsHide | Sneak in | | 16 cards |
| 40 | 52 | yes | SpecialActionsSeeHiddenThings | See hidden things | | 131 monsters |
| 41 | 11 | yes | ModeRange | Range changed to %s. | number | 4 monsters |
| 41 | 12 | yes | ModeReturnRange | Range returned to normal. | number | |
| 41 | 21 | yes | ModeEffectNoDamage | Applies the effect, but causes no damage. | | |
| 41 | 22 | yes | ModeDirectDamage | Causes direct damage. | | 4 monsters |
| 41 | 31 | yes | ModeAttackTimeIncreased | Attack time is increased by %s. | number | |
| 41 | 32 | yes | ModeAttackTimeDecreased | Attack time is decreased by %s. | number | 2 cards, 4 monsters |
| 41 | 41 | yes | ModeModeChance | Changes the mode with a probability of %s%%. | number | |
| 41 | 42 | yes | ModeModeChanceNegated | Changes the mode with a probability of %s%%. | number | |
| 41 | 51 | yes | ModeOccuringChance | With a probability of %s%% %s occurs. | monster | 1 monster |
| 41 | 52 | yes | ModeOccuringChanceNegated | With a probability of %s%% %s occurs. | monster | |
| 42 | 11 | yes | NoCharacteristicValueAllPowersNullified | All character powers are nullified. | | |
| 42 | 12 | yes | NoCharacteristicValueAllResistancesNullified | All character resistances are nullified. | | |
| 42 | 21 | yes | NoCharacteristicValueFireElementNullified | The fire element is nullified. | | |
| 42 | 22 | yes | NoCharacteristicValueFireResistanceNullified | Fire resistance is nullified. | | |
| 42 | 31 | yes | NoCharacteristicValueWaterElementNullified | The water element is nullified. | | |
| 42 | 32 | yes | NoCharacteristicValueWaterResistanceNullified | Water resistance is nullified. | | |
| 42 | 41 | yes | NoCharacteristicValueLightElementNullified | The light element is nullified. | | |
| 42 | 42 | yes | NoCharacteristicValueLightResistanceNullified | Light resistance is nullified. | | |
| 42 | 51 | yes | NoCharacteristicValueDarkElementNullified | The shadow element is nullified. | | 1 card |
| 42 | 52 | yes | NoCharacteristicValueDarkResistanceNullified | Shadow resistance is nullified. | | |
| 43 | 11 | yes | LightAndShadowInflictDamageToMp | Heal %s%% of inflicted damage by reducing MP. | number | 31 cards |
| 43 | 12 | yes | LightAndShadowIncreaseMpByAbsorbedDamage | Increases MP by absorbing %s%% of inflicted damage. | number | |
| 43 | 21 | yes | LightAndShadowRemoveBadEffects | Removes all bad effects up to level %s. | number | 1 card, 3 skills |
| 43 | 22 | yes | LightAndShadowRemoveGoodEffects | Removes all good effects up to level %s. | number | |
| 43 | 31 | yes | LightAndShadowInflictDamageOnUndead | Inflicts damage on undead with lower level. | | |
| 43 | 32 | yes | LightAndShadowHealUndead | Heals undead with lower level. | | |
| 43 | 41 | yes | LightAndShadowAdditionalDamageWhenHidden | Ambush attacks cause %s additional damage. | number | 2 cards, 5 skills |
| 43 | 42 | yes | LightAndShadowAdditionalDamageOnHiddenEnemy | Attacks on hidden enemy cause %s additional damage. | number | |
| 43 | 51 | yes | LightAndShadowAmbushDamage | Ambush attacks cause %s additional damage. | number | |
| 43 | 52 | yes | LightAndShadowDamageToHiddenEnemy | Attacks on hidden enemy cause %s additional damage. | number | |
| 44 | 11 | yes | ItemExpIncreased | Experience gain is increased by %s%%. | number | 57 cards, 75 items, 2 skills |
| 44 | 12 | yes | ItemExpIncreasedNegated | Experience gain is increased by %s%%. | number | |
| 44 | 21 | yes | ItemAttackIncreased | All attacks are increased by %s%%. | number | 157 cards, 370 items |
| 44 | 22 | yes | ItemDefenceIncreased | All defences are increased by %s%%. | number | 22 cards, 312 items |
| 44 | 31 | yes | ItemDropItemsWhenAttacked | For %s rounds, items drop whenever you are attacked. | number | 4 monsters |
| 44 | 32 | yes | ItemDropItemsWhenAttackedNegated | For %s rounds, items drop whenever you are attacked. | number | |
| 44 | 41 | yes | ItemScrollPower | The power of scroll is safe. | | 2 items |
| 44 | 42 | yes | ItemScrollPowerNegated | The power of scroll is safe. | | |
| 44 | 51 | yes | ItemIncreaseEarnedGold | Increases Gold earned by %s%%. | number | 15 cards, 33 items, 1 skill |
| 44 | 52 | yes | ItemIncreaseEarnedGoldNegated | Increases Gold earned by %s%%. | number | |
| 45 | 11 | yes | DebuffResistanceIncreaseBadEffectChance | Below level %s the chance of getting a bad effect is increased by %s%%. | numbers | 10 cards, 8 monsters |
| 45 | 12 | yes | DebuffResistanceNeverBadEffectChance | Up to level %s there is a %s%% chance of never getting a bad effect. | numbers | 89 cards, 47 items, 237 monsters |
| 45 | 21 | yes | DebuffResistanceIncreaseBadGeneralEffectChance | Below level %s the chance of getting a bad general effect is increased by %s%%. | numbers | |
| 45 | 22 | yes | DebuffResistanceNeverBadGeneralEffectChance | Below level %s there is a %s%% chance of never getting a bad general effect. | numbers | 1 card, 2 items |
| 45 | 31 | yes | DebuffResistanceIncreaseBadMagicEffectChance | Below level %s the chance of getting a bad magic effect is increased by %s%%. | numbers | |
| 45 | 32 | yes | DebuffResistanceNeverBadMagicEffectChance | Below level %s there is a %s%% chance of never getting a bad magic effect. | numbers | |
| 45 | 41 | yes | DebuffResistanceIncreaseBadToxicEffectChance | Below level %s the chance of getting a highly toxic effect is increased by %s%%. | numbers | |
| 45 | 42 | yes | DebuffResistanceNeverBadToxicEffectChance | Below level %s there is a %s%% chance of never getting a very toxic effect. | numbers | 1 card |
| 45 | 51 | yes | DebuffResistanceIncreaseBadDiseaseEffectChance | Below level %s the chance of getting a disease effect is increased by %s%%. | numbers | |
| 45 | 52 | yes | DebuffResistanceNeverBadDiseaseEffectChance | Below level %s there is a %s%% chance of never getting a disease effect. | numbers | 1 card |
| 46 | 11 | yes | SpecialBehaviourTeleportRandom | Teleport to a random place on the map. | | 7 skills |
| 46 | 12 | yes | SpecialBehaviourTeleportRandomNegated | Teleport to a random place on the map. | | 2 skills |
| 46 | 21 | yes | SpecialBehaviourJumpToEveryObject | Jump onto every object within a distance of %s field(s). | number | 5 monsters |
| 46 | 22 | yes | SpecialBehaviourJumpToEveryObjectNegated | Jump onto every object within a distance of %s field(s). | number | |
| 46 | 31 | yes | SpecialBehaviourInflictOnTeam | Inflicts %s on allies at a distance of %s field(s). | card | 11 cards |
| 46 | 32 | yes | SpecialBehaviourInflictOnEnemies | Inflicts %s on enemies at a distance of %s field(s). | card | |
| 46 | 41 | yes | SpecialBehaviourTransformInto | Transforms %s into %s. | monster | 2 skills |
| 46 | 42 | yes | SpecialBehaviourTransformIntoNegated | Transforms %s into %s. | monster | |
| 46 | 51 | yes | SpecialBehaviourMonstersIgnoreUntilAttacked | Monsters on general maps will only notice you if you attack them. | | 6 cards |
| 46 | 52 | yes | SpecialBehaviourMonstersIgnoreUntilAttackedNegated | Monsters on general maps will only notice you if you attack them. | | |
| 47 | 11 | yes | QuestSummonMonsterBased | Summons monsters based on the rules. | | 1 skill |
| 47 | 12 | yes | QuestSummonMonsterBasedNegated | Summons monsters based on the rules. | | |
| 47 | 21 | yes | QuestRestoreHpFromDamage | Restores HP equal to %s%% of the damage inflicted (max. %s per attack). | numbers | 21 cards, 4 items |
| 47 | 22 | yes | QuestRestoreMpFromDamage | Restores MP equal to %s%% of the damage inflicted (max. %s per attack). | numbers | 4 cards |
| 47 | 31 | yes | QuestSeeHiddenWithinRange | You can see hidden characters within %s spaces of you. | number | 2 cards |
| 47 | 32 | yes | QuestSeeHiddenWithinRangeNegated | You can see hidden characters within %s spaces of you. | number | |
| 47 | 41 | yes | QuestAdditionalHpPercent | Additional HP is increased by %s%%, but cannot exceed %s%% of max HP. | numbers | 12 items |
| 47 | 42 | yes | QuestAdditionalMpPercent | Additional MP is increased by %s%%, but cannot exceed %s%% of max MP. | numbers | 3 items |
| 47 | 51 | yes | QuestInvisibleBeyondFiveSpaces | Invisible except to enemies within 5 spaces. | | 3 cards |
| 47 | 52 | yes | QuestInvisibleBeyondFiveSpacesNegated | Invisible except to enemies within 5 spaces. | | |
| 48 | 11 | yes | SecondSpCardPlantBomb | Plants a bomb. Activate a second time to detonate the bomb. | | 1 skill |
| 48 | 12 | yes | SecondSpCardSetBombWhenAttack | Set up bomb when you attack. | | |
| 48 | 21 | yes | SecondSpCardPlantSelfDestructionBomb | Plants 3 fire mines. | | 1 skill |
| 48 | 22 | yes | SecondSpCardPlantBombWhenAttack | Set up bomb when you attack. | | |
| 48 | 31 | yes | SecondSpCardReduceEnemySkill | Reduces the skills of all your opponents. | | |
| 48 | 32 | yes | SecondSpCardReduceEnemySkillNegated | Reduces the skills of all your opponents. | | |
| 48 | 41 | yes | SecondSpCardCastBuffOnAttacker | The attacker has a %s%% chance of receiving %s. | card | 19 cards |
| 48 | 42 | yes | SecondSpCardCastBuffOnAttackerNegated | The attacker has a %s%% chance of receiving %s. | card | |
| 48 | 51 | yes | SecondSpCardChanceCausingXBuffOnAttacker | If an opponent attacks you, there is a %s%% chance of %s being inflicted on them. | card | 1 card |
| 48 | 52 | yes | SecondSpCardChanceCausingXBuffOnAttackerNegated | If an opponent attacks you, there is a %s%% chance of %s being inflicted on them. | card | |
| 49 | 11 | yes | SpCardUpgradeLowerSpScroll | Use Lower SP Protection Scroll. | | 2 items |
| 49 | 12 | yes | SpCardUpgradeLowerSpScrollNegated | Use Lower SP Protection Scroll. | | |
| 49 | 21 | yes | SpCardUpgradeHigherSpScroll | Use Higher SP Protection Scroll. | | 2 items |
| 49 | 22 | yes | SpCardUpgradeHigherSpScrollNegated | Use Higher SP Protection Scroll. | | |
| 49 | 31 | yes | SpCardUpgradeMonsterAndPlayerEffect | There is a 100%% chance for monsters to get [%s] and players [%s]. | cards | 4 skills |
| 49 | 32 | yes | SpCardUpgradeMonsterAndPlayerEffectNegated | There is a 100%% chance for monsters to get [%s] and players [%s]. | cards | |
| 49 | 41 | yes | SpCardUpgradeAllSpecialistPointsIncreased | All of your specialist's skill points are increased by %s. | number | 1 card, 8 items |
| 49 | 42 | yes | SpCardUpgradeAllSpecialistPointsIncreasedNegated | All of your specialist's skill points are increased by %s. | number | |
| 49 | 51 | yes | SpCardUpgradePetTrainerExperience | The Pet Trainer specialist gains %s%% more experience. | number | 2 items |
| 49 | 52 | yes | SpCardUpgradePetTrainerExperienceNegated | The Pet Trainer specialist gains %s%% more experience. | number | |
| 50 | 11 | yes | HugeSnowmanSnowStorm | A snowstorm. All standing users suffer damage of up to 99%. | number | 1 skill |
| 50 | 12 | yes | HugeSnowmanSnowStormNegated | A snowstorm. All standing users suffer damage of up to 99%. | number | |
| 50 | 21 | yes | HugeSnowmanEarthQuake | An earthquake. All lying players suffer damage of up to 99%. | number | 1 skill |
| 50 | 22 | yes | HugeSnowmanEarthQuakeNegated | An earthquake. All lying players suffer damage of up to 99%. | number | |
| 50 | 31 | yes | HugeSnowmanCelestialLairLowLevelDamageIncreased | Damage to low-level monsters in the Celestial Lair is increased by %s%%. | number | |
| 50 | 32 | yes | HugeSnowmanCelestialLairLowLevelDamageTakenReduced | Damage from low-level monsters in the Celestial Lair is reduced by %s%%. | number | |
| 50 | 41 | yes | HugeSnowmanHighLevelDragonDamageIncreased | Damage to high-level dragons is increased by %s%%. | number | 2 items |
| 50 | 42 | yes | HugeSnowmanHighLevelDragonDamageReduced | Damage to high-level dragons is reduced by %s%%. | number | |
| 50 | 51 | yes | HugeSnowmanHpReducedWithoutDying | Decreases HP without dying. | | 1 card |
| 50 | 52 | yes | HugeSnowmanHpReducedWithoutKilling | Decreases HP without killing. | | |
| 51 | 11 | yes | DrainCastDrain | Cast Drain on the enemy. | number | 1 card |
| 51 | 12 | yes | DrainCastDrainNegated | Cast Drain on the enemy. | number | |
| 51 | 21 | yes | DrainTransferEnemyHp | The opponent's HP is reduced by %s and the player's HP increased by the same. | number | 1 card |
| 51 | 22 | yes | DrainTransferEnemyHpNegated | The opponent's HP is reduced by %s and the player's HP increased by the same. | number | |
| 51 | 31 | yes | DrainSunWolfDurationIncreasedChance | If you are attacked by the Sun Wolf, this duration has a %s%% chance of increasing by 3 seconds (max. %s times). | numbers | 1 card |
| 51 | 32 | yes | DrainSunWolfDurationDecreasedChance | If you are attacked by the Sun Wolf, this duration has a %s%% chance of decreasing by 3 seconds (max. %s times). | numbers | |
| 51 | 41 | yes | DrainSunWolfCastsEffectChance | If you are attacked by the Sun Wolf, there's a %s%% chance %s is cast. | card | 2 cards |
| 51 | 42 | yes | DrainSunWolfCastsEffectChanceNegated | If you are attacked by the Sun Wolf, there's a %s%% chance %s is cast. | card | |
| 51 | 51 | yes | DrainSunWolfDamageIncreased | If you are attacked by the Sun Wolf, the damage is increased by %s%%. | number | |
| 51 | 52 | yes | DrainSunWolfDamageIncreasedNegated | If you are attacked by the Sun Wolf, the damage is increased by %s%%. | number | |
| 52 | 11 | yes | BossMonstersSkillInflictDamageAfter | Inflicts damage to the player more than %s fields away of %s%%. | numbers | 1 skill |
| 52 | 12 | yes | BossMonstersSkillInflictDamageAfterNegated | Inflicts damage to the player more than %s fields away of %s%%. | numbers | |
| 52 | 21 | yes | BossMonstersSkillHpFromSunWolf | You gain additional HP equal to %s%% of the Sun Wolf's HP. (Cannot exceed %s%% of your maximum HP.) | numbers | 1 card |
| 52 | 22 | yes | BossMonstersSkillHpFromSunWolfNegated | You gain additional HP equal to %s%% of the Sun Wolf's HP. (Cannot exceed %s%% of your maximum HP.) | numbers | |
| 52 | 31 | yes | BossMonstersSkillSunWolfAndCasterBuffChance | The Sun Wolf and caster have a %s%% chance to receive %s. | card | 3 skills |
| 52 | 32 | yes | BossMonstersSkillSunWolfAndCasterBuffChanceNegated | The Sun Wolf and caster have a %s%% chance to receive %s. | card | |
| 52 | 41 | yes | BossMonstersSkillSunWolfResurrected | If the Sun Wolf is already dead, it is resurrected with %s%% HP. | number | 1 skill |
| 52 | 42 | yes | BossMonstersSkillSunWolfResurrectedNegated | If the Sun Wolf is already dead, it is resurrected with %s%% HP. | number | |
| 52 | 51 | yes | BossMonstersSkillSunchaserAttackWhenSunWolfHealthy | If the Sun Wolf has more than %s%% HP, the Sunchaser's attack power increases by %s%%. | numbers | 1 card |
| 52 | 52 | yes | BossMonstersSkillSunchaserAttackWhenSunWolfHealthyNegated | If the Sun Wolf has more than %s%% HP, the Sunchaser's attack power increases by %s%%. | numbers | |
| 53 | 11 | yes | LordHatusInflictDamageAtLocation | Inflict %s%% damage on the players at the set location. | number | 1 skill |
| 53 | 12 | yes | LordHatusInflictDamageAtLocationNegated | Inflict %s%% damage on the players at the set location. | number | |
| 53 | 21 | yes | LordHatusSunWolfCommandChance | There's a %s%% chance the Sun Wolf receives the command to cast %s on the target. | skill | 5 skills |
| 53 | 22 | yes | LordHatusSunWolfCommandChanceNegated | There's a %s%% chance the Sun Wolf receives the command to cast %s on the target. | skill | |
| 53 | 31 | yes | LordHatusRestoreHpFromDamageTaken | Restores HP equal to %s%% of the damage taken (max. %s per attack). | numbers | 16 cards |
| 53 | 32 | yes | LordHatusRestoreMpFromDamageTaken | MP is increased by %s%% of damage taken (max. %s per attack). | numbers | |
| 53 | 41 | yes | LordHatusDamageCap | You cannot deal more than %s damage to enemies. | number | 1 card |
| 53 | 42 | yes | LordHatusDamageCapNegated | You cannot deal more than %s damage to enemies. | number | |
| 53 | 51 | yes | LordHatusNamedEffectCriticalChance | Provides a %s%% chance that %s causes a critical hit. | skill | 3 cards |
| 53 | 52 | yes | LordHatusNamedEffectCriticalChanceNegated | Provides a %s%% chance that %s causes a critical hit. | skill | |
| 54 | 11 | yes | LordCalvinasInflictDamageAtLocation | Inflict %s%% damage on the players at the set location. | number | 1 skill |
| 54 | 12 | yes | LordCalvinasInflictDamageAtLocationNegated | Inflict %s%% damage on the players at the set location. | number | |
| 54 | 21 | yes | LordCalvinasSummonDragonChance | While you're attacking, there is a %s%% chance that a dragon will be summoned to attack your target and deal an extra %s%% of the damage you have already inflicted. | numbers | 1 card |
| 54 | 22 | yes | LordCalvinasSummonDragonChanceNegated | While you're attacking, there is a %s%% chance that a dragon will be summoned to attack your target and deal an extra %s%% of the damage you have already inflicted. | numbers | |
| 54 | 31 | yes | LordCalvinasSummonFireDragonChance | While you're attacking, there is a %s%% chance that a fire dragon will be summoned to attack your target and deal an extra %s%% of the damage you have already inflicted. | numbers | 1 card |
| 54 | 32 | yes | LordCalvinasSummonFireDragonChanceNegated | While you're attacking, there is a %s%% chance that a fire dragon will be summoned to attack your target and deal an extra %s%% of the damage you have already inflicted. | numbers | |
| 54 | 41 | yes | LordCalvinasSummonIceDragonChance | While you're attacking, there is a %s%% chance that an ice dragon will be summoned to attack your target and deal an extra %s%% of the damage you have already inflicted. | numbers | 1 card |
| 54 | 42 | yes | LordCalvinasSummonIceDragonChanceNegated | While you're attacking, there is a %s%% chance that an ice dragon will be summoned to attack your target and deal an extra %s%% of the damage you have already inflicted. | numbers | |
| 54 | 51 | yes | LordCalvinasSummonMoonlightDragonChance | While you're attacking, there is a %s%% chance that a moonlight dragon will be summoned to attack your target and deal an extra %s%% of the damage you have already inflicted. | numbers | 1 card |
| 54 | 52 | yes | LordCalvinasSummonMoonlightDragonChanceNegated | While you're attacking, there is a %s%% chance that a moonlight dragon will be summoned to attack your target and deal an extra %s%% of the damage you have already inflicted. | numbers | |
| 55 | 11 | yes | SeSpecialistEndsOnDamageTaken | The effect ends if you take damage from enemies. | | 4 cards |
| 55 | 12 | yes | SeSpecialistEnterNumberOfBuffsAndDamage | Enter the number of buffs and the value of the damage (1/1000). | | |
| 55 | 21 | yes |  |  | | |
| 55 | 22 | yes | SeSpecialistEnterNumberOfBuffs | Enter the number of buffs. | | |
| 55 | 31 | yes | SeSpecialistMovingAura | Moving the aura has an effect on the surroundings. | | |
| 55 | 32 | yes | SeSpecialistDontNeedToEnter | You don't need to enter anything. | | |
| 55 | 41 | yes | SeSpecialistLowerHpStrongerEffect | The lower your HP, the stronger the effect. | | 1 skill |
| 55 | 42 | yes | SeSpecialistDoNotNeedToEnter | You don't need to enter anything. | | |
| 55 | 51 | yes | SeSpecialistSummonLightDragonChance | While you're attacking, there is a %s%% chance that a light dragon will be summoned to attack your target and deal an extra %s%% of the damage you have already inflicted. | numbers | 1 card |
| 55 | 52 | yes | SeSpecialistSummonLightDragonChanceNegated | While you're attacking, there is a %s%% chance that a light dragon will be summoned to attack your target and deal an extra %s%% of the damage you have already inflicted. | numbers | |
| 56 | 11 | yes | FourthGlacernonFamilyRaidAllInFieldReceiveDamage | All opponents within %s fields will receive %s%% damage. | numbers | 3 skills |
| 56 | 12 | yes | FourthGlacernonFamilyRaidAllInFieldsReceiveDamage | All opponents within %s fields will receive %s%% damage. | numbers | |
| 56 | 21 | yes | FourthGlacernonFamilyRaidHpFromRageBar | Increases HP by %s%% of the current Rage bar. | number | |
| 56 | 22 | yes | FourthGlacernonFamilyRaidHpFromRageBarNegated | Increases HP by %s%% of the current Rage bar. | number | |
| 56 | 31 | yes | FourthGlacernonFamilyRaidHpCostOnAttackSkill | When you use an attack skill, current HP is reduced by %s%%. | number | 3 cards |
| 56 | 32 | yes | FourthGlacernonFamilyRaidHpCostOnAttackSkillNegated | When you use an attack skill, current HP is reduced by %s%%. | number | |
| 56 | 41 | yes | FourthGlacernonFamilyRaidPvpResistancesIncreased | In PvP all elemental resistances are increased by %s. | number | 1 monster |
| 56 | 42 | yes | FourthGlacernonFamilyRaidPvpResistancesReduced | In PvP all elemental resistances are reduced by %s. | number | |
| 56 | 51 | yes | FourthGlacernonFamilyRaidInvisibleEvenWhenAttacked | You are invisible. This state will not change if you are attacked. | | 3 cards |
| 56 | 52 | yes | FourthGlacernonFamilyRaidInvisibleEvenWhenAttackedNegated | You are invisible. This state will not change if you are attacked. | | |
| 57 | 11 | yes | SummonedMonsterAttackCauseDamage | You cause %s %s%% damage. | numbers | |
| 57 | 12 | yes | SummonedMonsterAttackCauseDamageNegated | You cause %s %s%% damage. | numbers | |
| 57 | 21 | yes | SummonedMonsterAttackRemoveDebuffOnHitChance | Upon getting hit, removes one random debuff up to level %s for each attack with a %s%% chance. | numbers | 3 cards |
| 57 | 22 | yes | SummonedMonsterAttackRemoveDebuffOnHitChanceNegated | Upon getting hit, removes one random debuff up to level %s for each attack with a %s%% chance. | numbers | |
| 57 | 31 | yes | SummonedMonsterAttackHpFromDamageByMissingHp | HP is increased by (missing HP/%s)%% of damage given. | number | 1 card |
| 57 | 32 | yes | SummonedMonsterAttackHpFromDamageByMissingHpNegated | HP is increased by (missing HP/%s)%% of damage given. | number | |
| 57 | 41 | yes | SummonedMonsterAttackNoHpMpConsumption | No HP/MP consumption | | 15 cards, 11 monsters |
| 57 | 42 | yes | SummonedMonsterAttackNoHpMpRecovery | No HP/MP recovery | | 3 cards |
| 57 | 51 | yes | SummonedMonsterAttackMovementSpeedCapped | Movement speed is increased by %s (max. %s). | numbers | 1 card |
| 57 | 52 | yes | SummonedMonsterAttackMovementSpeedCappedNegated | Movement speed is reduced by %s (max. %s). | numbers | 2 cards |
| 58 | 11 | yes | BearSpiritIncreaseMaximumHp | Increases maximum HP by %s%%, however not above 5000 HP. | number | |
| 58 | 12 | yes | BearSpiritDecreaseMaximumHp | Reduces maximum HP by %s%%, however not above 5000 HP. | number | |
| 58 | 21 | yes |  |  | number | |
| 58 | 22 | yes |  |  | number | |
| 58 | 31 | yes | BearSpiritIncreaseMaximumMp | Increases maximum MP by %s%%, however not above 5000 MP. | number | |
| 58 | 32 | yes | BearSpiritDecreaseMaximumMp | Decreases maximum MP by %s%%, however not below 5000 MP. | number | |
| 58 | 41 | yes | BearSpiritNextSkillDamageFromStored | The damage of the next skill is increased by the damage stored by Soulripper (min. %s, max. %s). | numbers | 1 card |
| 58 | 42 | yes | BearSpiritNextSkillDamageFromStoredNegated | The damage of the next skill is increased by the damage stored by Iceberg Warning! (min. %s, max. %s). | numbers | 1 card |
| 58 | 51 | yes | BearSpiritDamageAgainstMonsters | If the target is a monster, the damage from all attacks is increased by %s%%. Otherwise the player is forced to transform into the %s. | monster | 1 card |
| 58 | 52 | yes | BearSpiritDamageAgainstMonstersNegated | If the target is a monster, the damage from all attacks is increased by %s%%. Otherwise the player is forced to transform into the %s. | monster | |
| 59 | 11 | yes | SummonSkillCallAdd |  | monster | 14 skills |
| 59 | 12 | yes |  |  | monster | |
| 59 | 21 | yes | SummonSkillCallSecondAdd |  | monster | 2 skills |
| 59 | 22 | yes |  |  | monster | |
| 59 | 31 | yes | SummonSkillSummon | Summons 1 %s with a probability of %s%%. | monster | 1 skill, 2 monsters |
| 59 | 32 | yes | SummonSkillSummonTimed | Summons 1 %s with a probability of %s%%. (Disappears after a set amount of time) | monster | |
| 59 | 41 | yes | SummonSkillTransformIntoBrownBear | You transform into a powerful brown bear. | number | 1 card, 1 skill |
| 59 | 42 | yes | SummonSkillTransformBackIntoDruid | You transform back into a druid. | number | 1 skill |
| 59 | 51 | yes | SummonSkillDamageFromRageBarAtWaterfallFrenzy | If you have reached Waterfall Frenzy, damage increases by %s%% of the current Rage bar while this in turn drops by %s%%. | numbers | 2 skills |
| 59 | 52 | yes | SummonSkillDamageFromRageBarAtWaterfallFrenzyNegated | If you have reached Waterfall Frenzy, damage increases by %s%% of the current Rage bar while this in turn drops by %s%%. | numbers | |
| 60 | 11 | yes | InflictSkillInflictDamageAtLocation | Inflict %s%% damage on the players at the set location. | number | 2 skills |
| 60 | 12 | yes | InflictSkillInflictDamageAtLocationNegated | Inflict %s%% damage on the players at the set location. | number | |
| 60 | 21 | yes | InflictSkillRageBarIncreased | The Rage bar increases by %s%%. | number | 9 skills |
| 60 | 22 | yes | InflictSkillRageBarReduced | The Rage bar sinks by %s%%. | number | |
| 60 | 31 | yes | InflictSkillCooldownResetOnHitChance | When hit by another character's skill, there is a %s%% chance to reset the cooldown of the skill used. | number | 1 card |
| 60 | 32 | yes | InflictSkillCooldownResetOnHitChanceNegated | When hit by another character's skill, there is a %s%% chance to reset the cooldown of the skill used. | number | |
| 60 | 41 | yes | InflictSkillAttackFromRageBar | Attack power is increased by %s%% of the Rage bar. | number | 1 card |
| 60 | 42 | yes | InflictSkillAttackReducedByRageBar | Reduces attacks by %s%% of the current Rage bar. | number | |
| 60 | 51 | yes | InflictSkillRageBarIncreasedSecond | The Rage bar increases by %s%%. | number | 1 card |
| 60 | 52 | yes | InflictSkillRageBarReducedSecond | Reduces the Rage bar by %s%%. | number | 1 card |
| 61 | 11 | yes |  |  | number | 1 skill |
| 61 | 12 | yes |  |  | number | |
| 61 | 21 | yes | DebuffDamagePerStackIncreased | Increases damage from ongoing debuffs by %s%% per stack (max. %s%%). | numbers | 4 cards |
| 61 | 22 | yes | DebuffDamagePerStackReduced | Reduces damage from ongoing debuffs by %s%% per stack (max. %s%%). | numbers | |
| 61 | 31 | yes | TransformChance | Provides a %s%% chance to transform into the %s. | monster | 1 card |
| 61 | 32 | yes | TransformChanceNegated | Provides a %s%% chance to transform into the %s. | monster | |
| 61 | 41 | yes | BuffEndsAfterHitCount | If you take damage %s times, %s disappears (excludes damage over time). | card | 2 cards |
| 61 | 42 | yes | BuffEndsAfterDamageTaken | When you take %s damage, %s disappears (damage over time does not count). | card | 2 cards |
| 61 | 51 | yes | DamagePerBuffStack | Increases damage by %s per buff stack (max. %s). | numbers | |
| 61 | 52 | yes | DamagePerDebuffStack | Increases damage by %s per debuff stack (max. %s). | numbers | 1 skill |
| 62 | 11 | yes | HideBarrelSkillNoHpConsumption | No HP consumption | | 20 cards, 6 monsters |
| 62 | 12 | yes | HideBarrelSkillNoHpRecovery | No HP recovery | | |
| 62 | 21 | yes | HideBarrelSkillDamageByDistanceIncreased | Increases damage by %s%% proportional to distance. | numbers | 2 cards, 2 skills |
| 62 | 22 | yes | HideBarrelSkillDamageByDistanceDecreased | Increases damage by %s%% proportional to distance. | numbers | |
| 62 | 31 | yes | HideBarrelSkillChanceNoDebuffPerStack | Provides a %s%% chance per stack never to receive a debuff up to level %s (max. 30%%). | numbers | 1 card |
| 62 | 32 | yes | HideBarrelSkillChanceDebuffPerStack | Provides a %s%% chance per stack to receive a debuff up to level %s (max. 30%%). | numbers | |
| 62 | 41 | yes | HideBarrelSkillHpPerBuffStackRestored | Restores %s HP per buff stack (max. %s). | numbers | |
| 62 | 42 | yes | HideBarrelSkillHpPerBuffStackReduced | Reduces %s HP per buff stack (max. %s). | numbers | 1 card |
| 62 | 51 | yes | HideBarrelSkillOnlyEnemiesWithBuffsAbove | Only applies to enemies with buffs above level %s. | number | |
| 62 | 52 | yes | HideBarrelSkillOnlyEnemiesWithDebuffsAbove | Only applies to enemies with debuffs above level %s. | number | 1 skill |
| 63 | 11 | yes | FocusEnemyAttentionSkillFocusEnemyAttention | Attracts nearby enemies' attention to you. | number | 3 cards |
| 63 | 12 | yes | FocusEnemyAttentionSkillFocusEnemyAttentionNegated |  | number | |
| 63 | 21 | yes |  |  | numbers | 2 cards |
| 63 | 22 | yes |  |  | numbers | |
| 63 | 31 | yes | FocusEnemyAttentionSkillCookingExperienceIncreased | Cooking experience gain is increased by %s%%. | number | 1 card, 3 items |
| 63 | 32 | yes | FocusEnemyAttentionSkillCookingExperienceReduced | Cooking experience gain is reduced by %s%%. | number | |
| 63 | 41 | yes | FocusEnemyAttentionSkillCookingMajorSuccessIncreased | Chance of major success when cooking increased by %s%%. | number | 3 cards, 1 item |
| 63 | 42 | yes | FocusEnemyAttentionSkillCookingMajorSuccessReduced | Chance of major success when cooking reduced by %s%%. | number | |
| 63 | 51 | yes | FocusEnemyAttentionSkillExtraIngredientsChance | Provides a %s%% chance to receive extra ingredients. | number | 1 card, 3 items |
| 63 | 52 | yes | FocusEnemyAttentionSkillExtraMealsChance | Provides a %s%% chance to receive extra meals. | number | 1 card, 19 items |
| 64 | 11 | yes | TauntSkillReflectsMaximumDamageFrom | Reflects the maximum received damage from %s. | number | 7 cards |
| 64 | 12 | yes | TauntSkillReflectsMaximumDamageFromNegated | Reflects the maximum received damage from %s. | number | 2 cards |
| 64 | 21 | yes | TauntSkillDamageInflictedIncreased | The damage inflicted by all attacks will be increased by %s%% with a likelihood of %s%%. Successful defence will recharge energy. | numbers | |
| 64 | 22 | yes | TauntSkillDamageInflictedDecreased | The damage inflicted by all attacks will be reduced by %s%% with a likelihood of %s%%. Successful defence will recharge energy. | numbers | |
| 64 | 31 | yes | TauntSkillEffectOnKill | If you are successful in defeating the opponent with this skill, there is a %s%% chance that %s will occur. | card | |
| 64 | 32 | yes | TauntSkillEffectOnKillNegated | If you are successful in defeating the opponent with this skill, there is a %s%% chance that %s will occur. | card | |
| 64 | 41 | yes | TauntSkillTauntWhenKnockdown | If you taunt an opponent that has a Knockdown, there is a %s%% chance that %s will occur. | card | 1 skill |
| 64 | 42 | yes | TauntSkillTauntWhenNormal | If you taunt an opponent in a normal status, there is a %s%% chance that %s will occur. | card | 1 skill |
| 64 | 51 | yes | TauntSkillReflectBadEffect | Reflects an opponent's bad effect with a certain likelihood. | number | 15 cards |
| 64 | 52 | yes | TauntSkillReflectBadEffectNegated | Reflects an opponent's bad effect with a certain likelihood. | number | |
| 65 | 11 | yes | FireCannoneerRangeBuffAoeIncreased | The radius of all area attacks is increased by %s. | card | 3 cards |
| 65 | 12 | yes | FireCannoneerRangeBuffAoeDecreased | The radius of all area attacks is reduced by %s. | card | 2 cards |
| 65 | 21 | yes | FireCannoneerRangeBuffFlinch | Flinch from %s of the opponent's blocks. | number | 2 cards |
| 65 | 22 | yes | FireCannoneerRangeBuffFlinchNegated | Flinch from %s of the opponent's blocks. | number | |
| 65 | 31 | yes | FireCannoneerRangeBuffTeleportToFishingSpot | If you use 'Teleport to Fishing Spot', you'll be taken to your chosen location. | | 1 card |
| 65 | 32 | yes | FireCannoneerRangeBuffTeleportToFishingSpotNegated | If you use 'Teleport to Fishing Spot', you'll be taken to your chosen location. | | |
| 65 | 41 | yes | FireCannoneerRangeBuffStoresDamage | Stores %s%% of the damage caused by this skill (max. %s per target). | numbers | 1 skill |
| 65 | 42 | yes | FireCannoneerRangeBuffStoresDamageNegated | Stores %s%% of the damage caused by this skill (max. %s per target). | numbers | 1 skill |
| 65 | 51 | yes | FireCannoneerRangeBuffDamageAtFuryOrFrenzy | If you have reached Fury or Frenzy, damage increases by %s%%. | number | |
| 65 | 52 | yes | FireCannoneerRangeBuffDamageAtFuryOrFrenzyNegated | If you have reached Fury or Frenzy, damage increases by %s%%. | number | |
| 66 | 11 | yes | VulcanoElementBuffSkillsIncreased | The fiery skills of the volcano are increased by %s. | numbers | 1 card |
| 66 | 12 | yes | VulcanoElementBuffSkillsDecreased | The fiery skills of the volcano are reduced by %s. | numbers | |
| 66 | 21 | yes | VulcanoElementBuffReducesEnemyAttack | Reduces the effectiveness of the enemy's attack strengthening buffs. | number | 2 cards |
| 66 | 22 | yes | VulcanoElementBuffReducesEnemyAttackNegated | Reduces the effectiveness of the enemy's attack strengthening buffs. | number | |
| 66 | 31 | yes | VulcanoElementBuffPullBackBuffIncreasing | If you manage to pull back from the enemy's attack, there is a certain chance the buff will be increased. | number | |
| 66 | 32 | yes | VulcanoElementBuffPullBackBuffIncreasingNegated | If you manage to pull back from the enemy's attack, there is a certain chance the buff will be increased. | number | |
| 66 | 41 | yes | VulcanoElementBuffCriticalDefence | Defence against %s critical damage. | number | |
| 66 | 42 | yes | VulcanoElementBuffCriticalDefenceNegated | Defence against %s critical damage. | number | |
| 66 | 51 | yes | VulcanoElementBuffCriticalDamageCap | Suffers a maximum of %s critical damage when attacked (%s times). | numbers | 2 cards |
| 66 | 52 | yes | VulcanoElementBuffCriticalDamageCapNegated | Suffers a maximum of %s critical damage when attacked (%s times). | numbers | |
| 67 | 11 | yes | DamageConvertingSkillTransferInflictedDamage | Reduces %s%% of the damage that another player within range receives. Instead you take %s%% of that player's damage. | numbers | 1 card |
| 67 | 12 | yes | DamageConvertingSkillTransferInflictedDamageNegated | Reduces %s%% of the damage that another player within range receives. Instead you take %s%% of that player's damage. | numbers | |
| 67 | 21 | yes | DamageConvertingSkillIncreaseDamageTransfered | Increases the damage transferred from your fellow player by %s%%. | numbers | |
| 67 | 22 | yes | DamageConvertingSkillDecreaseDamageTransfered | Reduces the damage transferred from your fellow player by %s%%. | numbers | |
| 67 | 31 | yes | DamageConvertingSkillHpRecoveryIncreased | HP recovery is increased by %s%%. | number | 2 items |
| 67 | 32 | yes | DamageConvertingSkillHpRecoveryDecreased | HP recovery is reduced by %s%%. | number | 4 cards |
| 67 | 41 | yes | DamageConvertingSkillAdditionalDamageCombo | Additional damage received by skill combo: %s%% | numbers | 3 cards |
| 67 | 42 | yes | DamageConvertingSkillAdditionalDamageComboNegated | Additional damage received by skill combo: %s%% | numbers | |
| 67 | 51 | yes | DamageConvertingSkillReflectMaximumReceivedDamage | Reflects the maximum received damage from %s. | number | 12 cards |
| 67 | 52 | yes | DamageConvertingSkillReflectMaximumReceivedDamageNegated | Reflects the maximum received damage from %s. | number | |
| 68 | 11 | yes | MeditationSkillCausingChance | Has a %s%% probability of causing [%s]. | skill | 33 skills |
| 68 | 12 | yes | MeditationSkillRemovingChance | There is a %s%% chance that %s will be removed. | skill | |
| 68 | 21 | yes | MeditationSkillShortMeditation | The short meditation has a %s%% probability of causing %s. | card | |
| 68 | 22 | yes | MeditationSkillShortMeditationNegated | The short meditation has a %s%% probability of causing %s. | card | |
| 68 | 31 | yes | MeditationSkillRegularMeditation | The regular meditation has a %s%% probability of causing %s. | card | |
| 68 | 32 | yes | MeditationSkillRegularMeditationNegated | The regular meditation has a %s%% probability of causing %s. | card | |
| 68 | 41 | yes | MeditationSkillLongMeditation | There is a %s%% chance of the lengthy meditation causing %s. | card | |
| 68 | 42 | yes | MeditationSkillLongMeditationNegated | There is a %s%% chance of the lengthy meditation causing %s. | card | |
| 68 | 51 | yes | MeditationSkillSacrifice | There is a %s%% chance that Sacrifice causes %s. | card | 1 skill |
| 68 | 52 | yes | MeditationSkillSacrificenegated | There is a %s%% chance that Sacrifice causes %s. | card | |
| 69 | 11 | yes | FalconSkillCausingChanceLocation | There is a %s%% chance that %s will be caused at the set location. | monster | 5 skills |
| 69 | 12 | yes | FalconSkillRemovingChanceLocation | There is a %s%% chance that %s will be removed at the set location. | monster | |
| 69 | 21 | yes | FalconSkillHide | Disappear for a short time without a trace. | number | 1 card |
| 69 | 22 | yes | FalconSkillHideNegated | Disappear for a short time without a trace. | number | |
| 69 | 31 | yes | FalconSkillAmbush | Carry out a targeted ambush on the opponent. | number | 2 cards |
| 69 | 32 | yes | FalconSkillAmbushNegated | Carry out a targeted ambush on the opponent. | number | |
| 69 | 41 | yes | FalconSkillFalconFollowing | The enemy is followed and hunted by a falcon and can be attacked from the air. | number | 1 skill |
| 69 | 42 | yes | FalconSkillFalconFollowingNegated | The enemy is followed and hunted by a falcon and can be attacked from the air. | number | |
| 69 | 51 | yes | FalconSkillFalconFocusLowestHp | Through the falcon's astuteness, the enemy with the lowest HP is identified and attacked. Afterwards this player is marked and can be attacked more intensively by others. | number | 1 skill |
| 69 | 52 | yes | FalconSkillFalconFocusLowestHpNegated | Through the falcon's astuteness, the enemy with the lowest HP is identified and attacked. Afterwards this player is marked and can be attacked more intensively by others. | number | |
| 70 | 11 | yes | AbsorptionAndPowerSkillAddDamageToHp | Provides a %s%% chance that you receive no damage. In addition, %s%% of the damage you should have received is added to your HP. | numbers | 17 cards |
| 70 | 12 | yes | AbsorptionAndPowerSkillRemoveDamnageFromHp | Provides a %s%% chance that you receive no damage. Instead, %s%% of the damage you should have received is deducted from your HP. | numbers | |
| 70 | 21 | yes |  |  | number | |
| 70 | 22 | yes |  |  | number | |
| 70 | 31 | yes |  |  | card | |
| 70 | 32 | yes |  |  | card | |
| 70 | 41 | yes | AbsorptionAndPowerSkillDamageIncreasedSkill | The damage is increased by %s%% by using the skill %s. | skill | 7 cards |
| 70 | 42 | yes | AbsorptionAndPowerSkillDamageDecreasedSkill | The damage is decreased by %s%% by using the skill %s. | skill | |
| 70 | 51 | yes | AbsorptionAndPowerSkillCriticalIncreasedSkill | The critical hit rate is increased by %s%% by using the skill %s. | skill | 6 cards |
| 70 | 52 | yes | AbsorptionAndPowerSkillCriticalDecreasedSkill | The critical hit rate is decreased by %s%% by using the skill %s. | skill | |
| 71 | 11 | yes | LeonaPassiveSkillIncreaseDamageAgainst | Increases the damage against %s by %s%%. | race | 1 card |
| 71 | 12 | yes | LeonaPassiveSkillDecreaseDamageAgainst | If %s attacks a player, the damage is reduced by %s%%. | race | |
| 71 | 21 | yes | LeonaPassiveSkillIncreaseRecoveryItems | The effectiveness of recovery items is increased by %s%%. | number | 4 cards, 25 items |
| 71 | 22 | yes | LeonaPassiveSkillDecreaseRecoveryItems | The effectiveness of recovery items is decreased by %s%%. | number | 5 cards |
| 71 | 31 | yes | LeonaPassiveSkillOnSpWearCausing | When Leona is wearing the Specialist Partner Card, there is a %s%% chance of causing %s. | card | 2 skills |
| 71 | 32 | yes | LeonaPassiveSkillOnSpWearRemoving | When Leona is wearing the Specialist Partner Card, there is a %s%% chance that %s will be removed. | card | |
| 71 | 41 | yes | LeonaPassiveSkillDefenceIncreasedInPvp | Reduces damage received in PvP by %s%% (max. 75%%). | number | 19 cards, 88 items, 4 skills |
| 71 | 42 | yes | LeonaPassiveSkillDefenceDecreasedInPvp | Defence power in PvP is reduced by %s%%. | number | 2 cards |
| 71 | 51 | yes | LeonaPassiveSkillAttackIncreasedInPvp | Increases PvP attack power by %s%%. | number | 22 cards, 112 items, 12 skills |
| 71 | 52 | yes | LeonaPassiveSkillAttackDecreasedInPvp | Reduces PvP attack power by %s%%. | number | 7 cards |
| 72 | 11 | yes | FearSkillRestoreRemainingEnemyHp | Restores %s%% of the opponent's remaining HP. | number | |
| 72 | 12 | yes | FearSkillDecreaseRemainingEnemyHp | Decreases %s%% of the opponent's remaining HP. | number | |
| 72 | 21 | yes | FearSkillTimesUsed | If it is used %s times, %s is produced. Can increase to maximum level 2. | card | 1 skill |
| 72 | 22 | yes | FearSkillTimesUsedNegated | If it is used %s times, %s is produced. Can increase to maximum level 2. | card | |
| 72 | 31 | yes | FearSkillAttackRangedIncreased | The attack range is increased by %s. | number | 12 cards |
| 72 | 32 | yes | FearSkillAttackRangedDecreased | The attack range is reduced by %s. | number | 1 card |
| 72 | 41 | yes | FearSkillMoveAgainstWill | Move in a different direction against the player's will for %s seconds. | number | 15 cards |
| 72 | 42 | yes | FearSkillMoveAgainstWillNegated | Move in a different direction against the player's will for %s seconds. | number | |
| 72 | 51 | yes | FearSkillProduceWhenAmbushe | There is a %s%% probability of a %s being produced after an ambush attack. | card | 2 cards |
| 72 | 52 | yes | FearSkillProduceWhenAmbushNegated | There is a %s%% probability of a %s being produced after an ambush attack. | card | |
| 73 | 11 | yes | SniperAttackChanceCausing | After a snipe attack, there is a %s%% chance of causing %s. | card | 2 cards |
| 73 | 12 | yes | SniperAttackChanceRemoving | After a snipe attack, there is a %s%% chance that %s will be removed. | card | |
| 73 | 21 | yes | SniperAttackAmbushRangeIncreased | The ambush attack range is increased by %s. | number | |
| 73 | 22 | yes | SniperAttackAmbushRangeIncreasedNegated | The ambush attack range is increased by %s. | number | |
| 73 | 31 | yes | SniperAttackProduceChance | There is a %s%% probability of %s being produced after an ambush attack. | card | 2 cards |
| 73 | 32 | yes | SniperAttackProduceChanceNegated | There is a %s%% probability of %s being produced after an ambush attack. | card | |
| 73 | 41 | yes | SniperAttackKillerHpReducing | If you are killed by another player, their HP is reduced by %s%% of their missing HP. | number | |
| 73 | 42 | yes | SniperAttackKillerHpIncreasing | If you are killed by another player, their HP is increased by %s%% of their missing HP. | number | 5 cards |
| 73 | 51 | yes | SniperAttackReceiveCriticalFromSniper | You have a %s%% chance to receive a critical hit from a sniper attack. | number | |
| 73 | 52 | yes | SniperAttackReceiveCriticalFromSniperNegated | You have a %s%% chance to receive a critical hit from a sniper attack. | number | |
| 74 | 11 | yes | FrozenDebuffMovementLocked | Lost all body control. Other players can liberate you from the eternal ice. | number | 1 card |
| 74 | 12 | yes | FrozenDebuffMovementLockedNegated | Lost all body control. Other players can liberate you from the eternal ice. | number | |
| 74 | 21 | yes |  |  | number | 1 skill |
| 74 | 22 | yes |  |  | number | |
| 74 | 31 | yes | FrozenDebuffPunishmentDeath | The punishment will be carried out. Death awaits! | number | |
| 74 | 32 | yes | FrozenDebuffPunishmentDeathNegated | The punishment will be carried out. Death awaits! | number | |
| 74 | 41 | yes | FrozenDebuffCriticalChanceByHeatPoints | Depending on your Heat Points, the chance of a critical hit is increased from %s%% to %s%%. | numbers | 1 card |
| 74 | 42 | yes | FrozenDebuffCriticalChanceByHeatPointsNegated | Depending on your Heat Points, the chance of a critical hit is increased from %s%% to %s%%. | numbers | |
| 74 | 51 | yes | FrozenDebuffAllFuelConsumedForHp | All fuel is consumed. For every %s Fuel Points consumed, you recover %s%% HP. | numbers | 1 skill |
| 74 | 52 | yes | FrozenDebuffAllFuelConsumedForHpNegated | All fuel is consumed. For every %s Fuel Points consumed, you recover %s%% HP. | numbers | |
| 75 | 11 | yes | JumpBackPushJumpBackChance | There is a %s%% chance of moving back %s field(s). | numbers | 2 skills |
| 75 | 12 | yes | JumpBackPushMoveBackChanceNegated | There is a %s%% chance of moving back %s space(s) (without turning around). | numbers | 2 skills |
| 75 | 21 | yes | JumpBackPushPushBackChance | There is a %s%% chance of pushing the enemy away %s field(s). | numbers | 5 skills |
| 75 | 22 | yes | JumpBackPushPushBackChanceNegated | Provides a %s%% chance of pushing the enemy away %s field(s) (only in PvP). | numbers | 8 skills |
| 75 | 31 | yes | JumpBackPushMeleeDurationIncreased | The effect duration for a melee attack is increased by %s. | number | 4 cards |
| 75 | 32 | yes | JumpBackPushMeleeDurationDecreased | The effect duration for melee attacks is reduced by %s. | number | |
| 75 | 41 | yes | JumpBackPushRangedDurationIncreased | The effect duration for a ranged attack is increased by %s. | number | 5 cards |
| 75 | 42 | yes | JumpBackPushRangedDurationDecreased | The effect duration for a ranged attack is reduced by %s. | number | |
| 75 | 51 | yes | JumpBackPushMagicalDurationIncreased | The effect duration for a magic attack is increased by %s. | number | 5 cards |
| 75 | 52 | yes | JumpBackPushMagicalDurationDecreased | The effect duration for a magic attack is reduced by %s. | number | |
| 76 | 11 | yes | FairyXpIncreaseTeleportToLocation | Teleports you to a selected location. | number | 2 skills |
| 76 | 12 | yes | FairyXpIncreaseTeleportToLocationNegated | Teleports you to a selected location. | number | |
| 76 | 21 | yes | FairyXpIncreaseIncreaseFairyXpPoints | Your fairy's experience points are increased by %s%%. | number | 1 card |
| 76 | 22 | yes | FairyXpIncreaseIncreaseFairyXpPointsNegated | Your fairy's experience points are increased by %s%%. | number | |
| 76 | 31 | yes | FairyXpIncreaseSpicesNotConsumedChance | Provides a %s%% chance spices aren't consumed when cooking. | number | 1 card, 4 items |
| 76 | 32 | yes | FairyXpIncreaseExtraSpicesConsumedChance | Provides a %s%% chance extra spices are consumed when cooking. | number | |
| 76 | 41 | yes | FairyXpIncreaseFullnessIncreased | Increases fullness points by %s. Can only be used when satiety is lower than %s. | numbers | 60 items |
| 76 | 42 | yes | FairyXpIncreaseFullnessReduced | Reduces fullness points by %s. Can only be used when satiety is lower than %s. | numbers | |
| 76 | 51 | yes | FairyXpIncreaseFullnessChanged | Fullness points will be increased by %s or reduced by %s. | numbers | 1 item |
| 76 | 52 | yes | FairyXpIncreaseAdditionalFullnessChance | Provides a %s%% chance to receive %s%% additional fullness points. | numbers | |
| 77 | 11 | yes | SummonAndRecoverHpChanceSummon | %s%% chance to summon %s. | monster | 2 monsters |
| 77 | 12 | yes | SummonAndRecoverHpChanceSummonNegated | %s%% chance to summon %s. | monster | |
| 77 | 21 | yes | SummonAndRecoverHpRestoreHp | Restores your HP by %s%%. | number | 2 monsters |
| 77 | 22 | yes | SummonAndRecoverHpReduceHp | Reduces your HP by %s%%. | number | |
| 77 | 31 | yes | SummonAndRecoverHpHolyEnergyFilled | The Holy Energy bar is filled by %s%%. | number | 3 skills |
| 77 | 32 | yes | SummonAndRecoverHpHolyEnergyEmptied | The Holy Energy bar is emptied by %s%%. | number | 1 card |
| 77 | 41 | yes | SummonAndRecoverHpRegenerateFromCasterMaxHp | Regenerates %s%% of the caster's max. HP as HP. | number | 4 skills |
| 77 | 42 | yes | SummonAndRecoverHpRegenerateFromCasterMaxHpNotCaster | Regenerates %s%% of the caster's max. HP as HP. This effect does not affect the caster. | number | 1 skill |
| 77 | 51 | yes | SummonAndRecoverHpUltimateSkillDamageIncreased | The damage of ultimate skills is increased by %s%%. | number | 1 card |
| 77 | 52 | yes | SummonAndRecoverHpUltimateSkillDamageIncreasedNegated | The damage of ultimate skills is increased by %s%%. | number | |
| 78 | 11 | yes | TeamArenaBuffDamageTakenIncreased | There is a %s%% chance of the damage taken in the team arena being increased by %s%%. | numbers | |
| 78 | 12 | yes | TeamArenaBuffDamageTakenDecreased | There is a %s%% chance of the damage taken in the team arena being reduced by %s%%. | numbers | |
| 78 | 21 | yes | TeamArenaBuffAttackPowerIncreased | There is a %s%% chance of the attack power being increased by %s%% during an attack in the team arena. | numbers | |
| 78 | 22 | yes | TeamArenaBuffAttackPowerDecreased | There is a %s%% chance of the attack power being reduced by %s%% during an attack in the team arena. | numbers | |
| 78 | 31 | yes | TeamArenaBuffSecondBasicAttackChance | When carrying out a basic attack, you have a %s%% chance to execute a second basic attack dealing %s%% damage. | numbers | 6 cards, 2 items |
| 78 | 32 | yes | TeamArenaBuffSecondBasicAttackChanceNegated | When carrying out a basic attack, you have a %s%% chance to execute a second basic attack dealing %s%% damage. | numbers | |
| 78 | 41 | yes | TeamArenaBuffRestoreHpPercent | Restores %s%% of max. HP (min. %s). | numbers | 6 cards, 10 items |
| 78 | 42 | yes | TeamArenaBuffRestoreMpPercent | Restores %s%% of max. MP (min. %s). | numbers | 1 card, 10 items |
| 78 | 51 | yes | TeamArenaBuffLowHpDamageReduction | If HP drops below %s%%, incoming damage is reduced by %s%%. | numbers | 3 cards |
| 78 | 52 | yes | TeamArenaBuffLowHpAttackBonus | If HP drops below %s%%, all attacks are increased by %s%%. | numbers | 2 cards |
| 79 | 11 | yes | ArenaCameraCallParticipant1 | Call Participant Number 1 | number | 1 skill |
| 79 | 12 | yes | ArenaCameraCallParticipantTwo | Call Participant Number 2 | number | |
| 79 | 21 | yes | ArenaCameraCallParticipant2Negated | Call Participant Number 2 | number | 1 skill |
| 79 | 22 | yes | ArenaCameraCallParticipant2NegatedNegated | Call Participant Number 2 | number | |
| 79 | 31 | yes | ArenaCameraCallParticipant3 | Call Participant Number 3 | number | 1 skill |
| 79 | 32 | yes | ArenaCameraCallParticipant3Negated | Call Participant Number 3 | number | |
| 79 | 41 | yes | ArenaCameraSwitchView | Switch from own view to fighting participant. | number | 1 skill |
| 79 | 42 | yes | ArenaCameraSwitchViewNegated | Switch from own view to fighting participant. | number | |
| 79 | 51 | yes | ArenaCameraSeeHiddenAllies | You can now see hidden characters in your vicinity. | number | 2 cards |
| 79 | 52 | yes | ArenaCameraSeeHiddenAlliesNegated | You can now see hidden characters in your vicinity. | number | |
| 80 | 11 | yes | DarkCloneSummonSummonDarkCloneChance | There is a %s%% chance that up to %s Dark Clones will be summoned. | numbers | 1 skill |
| 80 | 12 | yes | DarkCloneSummonSummonDarkCloneChanceNegated | There is a %s%% chance that up to %s Dark Clones will be summoned. | numbers | |
| 80 | 21 | yes | DarkCloneSummonConvertRecoveryToDamage | HP replenishing effects will be converted to damage with a probability of %s%%. | numbers | |
| 80 | 22 | yes | DarkCloneSummonConvertRecoveryToDamageNegated | HP replenishing effects will be converted to damage with a probability of %s%%. | numbers | |
| 80 | 31 | yes | DarkCloneSummonConvertDamageToHpChance | Transforms the enemy's damage into a healing effect with a %s%% chance of success. The restored HP and collected damage disappear after %s seconds. | numbers | |
| 80 | 32 | yes | DarkCloneSummonConvertDamageToHpChanceNegated | Transforms the enemy's damage into a healing effect with a %s%% chance of success. The restored HP and collected damage disappear after %s seconds. | numbers | |
| 80 | 41 | yes | DarkCloneSummonIncreaseEnemyCooldownChance | There is a %s%% chance that the enemy's skill cooldown will be increased by %s%%. If the skill succeeds, your own skill cooldown time will be reduced. | numbers | |
| 80 | 42 | yes | DarkCloneSummonIncreaseEnemyCooldownChanceNegated | There is a %s%% chance that the enemy's skill cooldown will be increased by %s%%. If the skill succeeds, your own skill cooldown time will be reduced. | numbers | |
| 80 | 51 | yes | DarkCloneSummonDarkElementDamageIncreaseChance | There is a %s%% chance that damage from the shadow element is increased by %s%% while a shadow fairy is accompanying you. | numbers | |
| 80 | 52 | yes | DarkCloneSummonDarkElementDamageDecreaseChance | There is a %s%% probability that damage from the shadow element will be decreased by %s%%. | numbers | |
| 81 | 11 | yes | AbsorbedSpiritApplyEffectIfPresent | There is a probability of %s%% that %s will be applied if an absorbed spirit is present. | card | 1 skill |
| 81 | 12 | yes | AbsorbedSpiritApplyEffectIfNotPresent | There is a probability of %s%% that %s will be applied if no absorbed spirit is present. | card | 1 skill |
| 81 | 21 | yes | AbsorbedSpiritResistForcedMovement | Resists forced movement with a probability of %s%%. | number | 12 cards, 4 items |
| 81 | 22 | yes | AbsorbedSpiritResistForcedMovementNegated | Resists forced movement with a probability of %s%%. | number | |
| 81 | 31 | yes | AbsorbedSpiritMagicCooldownIncreased | The cooldown time for reusing magic skills is increased by %s%%. | number | 7 cards |
| 81 | 32 | yes | AbsorbedSpiritMagicCooldownDecreased | The cooldown time for reusing magic skills is reduced by %s%% (max. 80%%). | number | 7 cards |
| 81 | 41 | yes | AbsorbedSpiritTriggersWhenActive | If %s is already active, %s is triggered. | cards | 1 skill |
| 81 | 42 | yes | AbsorbedSpiritTriggersWhenActiveNegated | If %s is already active, %s is triggered. | cards | 1 skill |
| 81 | 51 | yes | AbsorbedSpiritFairyElementWhenActive | The equipped fairy's element increases by %s if %s is active. | card | 1 card |
| 81 | 52 | yes | AbsorbedSpiritFairyElementWhenActiveNegated | The equipped fairy's element increases by %s if %s is active. | card | |
| 82 | 11 | yes | AngerSkillAttackInRangeNotLocation | Attacks all enemies in visual range. Except at a certain location. | number | 2 skills |
| 82 | 12 | yes | AngerSkillAttackInRangeNotLocationNegated | Attacks all enemies in visual range. Except at a certain location. | number | |
| 82 | 21 | yes | AngerSkillReduceEnemyHpChance | Reduces the opponent's HP by %s%% with a probability of %s%%. | numbers | 1 card |
| 82 | 22 | yes | AngerSkillReduceEnemyHpByDamageChance | HP is reduced by %s%% of the damage inflicted with a probability of %s%%. | numbers | 7 cards |
| 82 | 31 | yes | AngerSkillBlockGoodEffect | There is a %s%% chance that no good effects below level %s can be used. | numbers | 8 cards |
| 82 | 32 | yes | AngerSkillBlockGoodEffectNegated | There is a %s%% chance that no good effects below level %s can be used. | numbers | |
| 82 | 41 | yes | AngerSkillOnlyNormalAttacks | Reduced to carrying out normal attacks by sheer anger (does not apply to monsters). | number | 18 cards |
| 82 | 42 | yes | AngerSkillOnlyNormalAttacksNegated | Only basic attacks are possible. | number | 1 card |
| 82 | 51 | yes | AngerSkillCannotAttack | Cannot attack for %s sec. | number | 8 cards |
| 82 | 52 | yes | AngerSkillCannotAttackNegated | Cannot attack for %s sec. | number | |
| 83 | 11 | yes | MeteoriteTeleportSummonInVisualRange | Summons a Thorn Bush in visual range. | number | 1 skill |
| 83 | 12 | yes | MeteoriteTeleportSummonInVisualRangeNegated | Summons a Thorn Bush in visual range. | number | |
| 83 | 21 | yes | MeteoriteTeleportTransformTarget | Transforms the target. | number | 1 skill |
| 83 | 22 | yes | MeteoriteTeleportTransformTargetNegated | Transforms the target. | number | |
| 83 | 31 | yes | MeteoriteTeleportTeleportForward | Quickly teleport %s fields forwards. | number | 1 skill |
| 83 | 32 | yes | MeteoriteTeleportTeleportForwardNegated | Quickly teleport %s fields forwards. | number | |
| 83 | 41 | yes | MeteoriteTeleportCauseMeteoriteFall | Causes 10 (+%s) meteorites to rain down. | number | 1 skill |
| 83 | 42 | yes | MeteoriteTeleportCauseMeteoriteFallNegated | Causes 10 (+%s) meteorites to rain down. | number | |
| 83 | 51 | yes | MeteoriteTeleportTeleportYouAndGroupToSavedLocation | Teleports you and %s group members to the saved location. | number | 1 skill |
| 83 | 52 | yes | MeteoriteTeleportTeleportYouAndGroupToSavedLocationNegated | Teleports you and %s group members to the saved location. | number | |
| 84 | 11 | yes | StealBuffIgnoreDefenceChance | There's a %s%% chance to ignore %s%% of the target's defence. | numbers | 20 cards, 18 items, 1 skill |
| 84 | 12 | yes | StealBuffIgnoreDefenceChanceNegated | There's a %s%% chance to ignore %s%% of the target's defence. | numbers | |
| 84 | 21 | yes | StealBuffReduceCriticalReceivedChance | There's a %s%% chance of the critical damage received being reduced by %s%%. | numbers | 1 card, 6 items |
| 84 | 22 | yes | StealBuffReduceCriticalReceivedChanceNegated | There's a %s%% chance of the critical damage received being reduced by %s%%. | numbers | |
| 84 | 31 | yes | StealBuffChanceSummonOnyxDragon | When attacking, there is a %s%% chance of summoning a shadow clone to carry out an additional attack. | number | 9 cards, 6 items |
| 84 | 32 | yes | StealBuffChanceSummonOnyxDragonNegated | When attacking, there is a %s%% chance of summoning a shadow clone to carry out an additional attack. | number | |
| 84 | 41 | yes | StealBuffStealGoodEffect | A successful attack can steal good effects below level %s from the target's partner and transfer them to allies within 3 fields. Max. %s effects can be stolen. | numbers | 7 cards |
| 84 | 42 | yes | StealBuffStealGoodEffectNegated | A successful attack can steal good effects below level %s from the target's partner and transfer them to allies within 3 fields. Max. %s effects can be stolen. | numbers | |
| 84 | 51 | yes | StealBuffTransformationAborted | There's a %s%% chance that the transformation will be aborted. Cannot be attacked for %s sec. if successfully aborted. The target then returns to their previous state. | numbers | 8 cards |
| 84 | 52 | yes | StealBuffTransformationAbortedNegated | There's a %s%% chance that the transformation will be aborted. Cannot be attacked for %s sec. if successfully aborted. The target then returns to their previous state. | numbers | |
| 85 | 11 | yes | SwapPlacesWithTarget | Swaps places with the target. Once the effect ends, the character returns to their initial position. | number | 7 cards |
| 85 | 12 | yes | SwapPlacesWithTargetNegated | Swaps places with the target. Once the effect ends, the character returns to their initial position. | number | |
| 85 | 21 | yes | OnDeathIncreaseRepLost | When you die, the amount of reputation you lose is increased by %s%%. | number | |
| 85 | 22 | yes | OnDeathReduceRepLost | When you die, the amount of reputation you lose is reduced by %s%%. | number | 8 items |
| 85 | 31 | yes | OnDeathIncreaseHeroXpLost | When you die, the amount of champion level experience you lose is increased by %s%%. | number | |
| 85 | 32 | yes | OnDeathReduceHeroXpLost | When you die, the amount of champion level experience you lose is reduced by %s%%. | number | 1 card |
| 85 | 41 | yes | IncreaseDamageVsAngelPlayers | Increases damage against players of the Angel faction by %s%%. | number | 8 items |
| 85 | 42 | yes | MaxDamageVsAngelPlayersReduced | When attacking angels, your max. damage decreases to %s%%. | number | |
| 85 | 51 | yes | IncreaseDamageVsDemonPlayers | Increases damage against players of the Demon faction by %s%%. | numbers | 8 items |
| 85 | 52 | yes | MaxDamageVsDemonPlayersReduced | When attacking demons, your max. damage decreases to %s%%. | numbers | |
| 86 | 11 | yes | AttackSkillCooldownResetChance | Provides a %s%% chance to reset the cooldown of the attack skill used (max. 80%%). | numbers | 23 cards, 4 items |
| 86 | 12 | yes | AttackSkillCooldownResetChanceUncapped | Provides a %s%% chance to reset the cooldown of the attack skill used. | numbers | |
| 86 | 21 | yes | ApplyToAllianceChance | There is a %s%% chance to apply %s to the alliance within 5 fields. | card | 1 card, 5 items, 1 monster |
| 86 | 22 | yes | RemoveFromAllianceChance | There is a %s%% chance to remove %s from the alliance within 5 fields. | card | |
| 86 | 31 | yes | IncreaseDamageVsHigherLevelMonster | Provides a %s%% chance of increasing damage by %s%% if the monster has the same or a higher combat level than the character. | numbers | 16 items |
| 86 | 32 | yes | DecreaseDamageVsHigherLevelMonster | Provides a %s%% chance of reducing damage by %s%% if the monster has a higher level than the character. | numbers | |
| 86 | 41 | yes | BlockBadEffects | Blocks %s bad effects up to level %s. | numbers | 12 cards |
| 86 | 42 | yes | BlockBadEffectsNegated | Blocks %s bad effects up to level %s. | numbers | |
| 86 | 51 | yes | ApplyToNearbyAllyChance | There is a %s%% chance of an ally within 2 spaces receiving %s. | card | 1 card |
| 86 | 52 | yes | RemoveFromNearbyAllyChance | There is a %s%% chance of removing %s from an ally within 2 spaces. | card | |
| 87 | 11 | yes | IncreaseFameReceived | Increases fame received by %s%%. | number | 1 card, 11 items |
| 87 | 12 | yes | DecreaseFameReceived | Reduces fame received by %s%%. | number | |
| 87 | 21 | yes | IncreaseHeroXpReceived | Increases champion experience received by %s%%. | number | 87 cards, 111 items |
| 87 | 22 | yes | DecreaseHeroXpReceived | Reduces champion experience received by %s%%. | number | |
| 87 | 31 | yes | UnknownItemsWhileAccompanied | After %s hour(s) you can receive %s unknown items while you are being accompanied. | numbers | 1 card |
| 87 | 32 | yes | UnknownItemsWhileAccompaniedNegated | After %s hour(s) you can receive %s unknown items while you are being accompanied. | numbers | |
| 87 | 41 | yes | RemoveEnemyBuffChance | There's a %s%% chance to remove a buff from the enemy. | numbers | 1 card |
| 87 | 42 | yes | RemoveEnemyBuffChanceNegated | There's a %s%% chance to remove a buff from the enemy. | numbers | |
| 87 | 51 | yes | BoneDrakeWithDragonVitality | Uses lich magic to create a Bone Drake and give the caster Dragon Vitality. | number | 1 card |
| 87 | 52 | yes | BoneDrakeWithStrongDragonVitality | Uses lich magic to create a Bone Drake and give the caster Strong Dragon Vitality. | number | 1 card |
| 88 | 11 | yes | ReturnToMinilandAndHeal | Return to Miniland and regenerate %s%% of your HP. If you have maximum HP, you receive %s%% additional HP. | numbers | 1 skill |
| 88 | 12 | yes | ReturnToMinilandAndHealNegated |  | numbers | |
| 88 | 21 | yes | IncreaseDamageVsHidden | Attacks on hidden enemies cause %s additional damage. | number | 1 card |
| 88 | 22 | yes | DecreaseDamageVsHidden |  | number | |
| 88 | 31 | yes | IncreaseDamageFromHidden | Damage from hidden enemies is increased by %s%%. | number | 1 card |
| 88 | 32 | yes | DecreaseDamageFromHidden | Damage from hidden enemies is reduced by %s%%. | number | 1 card |
| 88 | 41 | yes | RevealsHiddenEnemy | Reveals hidden enemies within %s spaces. | number | 1 skill |
| 88 | 42 | yes | RevealsHiddenEnemyNegated |  | number | |
| 88 | 51 | yes | UsesWithoutCooldown | Skill can be used %s times without cooldown. | number | 5 cards |
| 88 | 52 | yes | UsesWithoutCooldownNegated |  | number | |
| 89 | 11 | yes | DragonStance | Transform and assume the Dragon Stance with which you can carry out flame attacks. | number | 1 card |
| 89 | 12 | yes | HaetaeStance | Transform and assume the Haetae Stance with which you can carry out attacks using the power of the beast. | number | 1 skill |
| 89 | 21 | yes | SkillCooldownResetChance | Provides a %s%% probability to reset the cooldown of %s. | skill | 1 skill |
| 89 | 22 | yes | SkillCooldownResetChanceNegated | Provides a %s%% probability to reset the cooldown of %s. | skill | 1 skill |
| 89 | 31 | yes | NegateGoodEffect | There is a %s%% chance that no good effects below level %s can be used. | numbers | 10 cards |
| 89 | 32 | yes | NegateGoodEffectNegated | There is a %s%% chance that no good effects below level %s can be used. | numbers | |
| 89 | 41 | yes | NormalAndJobExpIncreased | Combat and job experience points earned are increased by %s%%. | number | 1 card |
| 89 | 42 | yes | NormalAndJobExpIncreasedNegated | Combat and job experience points earned are increased by %s%%. | number | |
| 89 | 51 | yes | MagicalArrowChance | Provides a %s%% chance of firing a magical arrow when you use magic or ranged attack skills. | number | 1 card |
| 89 | 52 | yes | MagicalArrowOnAnyAttackChance | Provides a %s%% chance of firing a magical arrow when you use attack skills. | number | 1 item |
| 90 | 00 | no | DamageVsSealedAndReduceFireDamage |  | | |
| 90 | 11 | yes | FireAttackDamageIncreasedChance | Provides a %s%% chance to increase fire attack damage by %s%%. | numbers | |
| 90 | 12 | yes | FireAttackDamageReducedChance | Provides a %s%% chance to reduce fire attack damage by %s%%. | numbers | 1 monster |
| 90 | 21 | yes | IncreaseDamageVsSealed | Damage against monsters in Sealed Vessels is increased by %s%% and against monsters in the Land of Death by %s%%. | numbers | 1 card, 12 items, 1 monster |
| 90 | 22 | yes | DecreaseDamageVsSealed | Damage against monsters in Sealed Vessels is reduced by %s%% and against monsters in the Land of Death by %s%%. | numbers | |
| 90 | 31 | yes | RainbowBattleDamageAndSpeedBoost | PvP attack power is increased by %s%% during the Rainbow Battle. Movement speed is increased by %s during the Rainbow Battle. | numbers | 1 card |
| 90 | 32 | yes | RainbowBattleDamageAndSpeedReduced | PvP attack power is reduced by %s%% during the Rainbow Battle. Movement speed is reduced by %s during the Rainbow Battle. | numbers | |
| 90 | 41 | yes | IncreaseDamageVsSealedAndGlacernonMonsters | Increases attack power by %s%% when fighting monsters from Sealed Vessels and by %s%% when fighting monsters in Glacernon. | numbers | 8 items |
| 90 | 42 | yes | DecreaseDamageVsSealedAndGlacernonMonsters | Reduces attack power by %s%% when fighting monsters from Sealed Vessels and by %s%% when fighting monsters in Glacernon. | numbers | |
| 90 | 51 | yes | HolyEnergyFromLowHpTarget | If the target has less than %s%% HP, your Holy Energy bar fills by %s%% (does not apply to NosMates). | numbers | 1 skill |
| 91 | 11 | yes | DodgeAndInflictChance | You dodge attacks and have a %s%% chance to cause %s. | card | 1 card |
| 91 | 12 | yes | DodgeAndInflictChanceNegated | You dodge attacks and have a %s%% chance to cause %s. | card | |
| 91 | 21 | yes | BuffSkillBooster | Use a buff skill while Enlightenment is active to receive additional effects. | card | 1 card |
| 91 | 22 | yes | BuffSkillBoosterNegated |  | card | |
| 91 | 31 | yes | AllowFullMoonSkill | Allows you to use Full Moon skills. | numbers | 1 card |
| 91 | 32 | yes | AllowFullMoonSkillNegated |  | numbers | |
| 91 | 41 | yes | AllowLotusPowerSkill | Allows you to use Lotus Flower skills. | numbers | 1 card |
| 91 | 42 | yes | AllowLotusPowerSkillNegated |  | numbers | |
| 91 | 51 | yes | IncreaseDamageToMarkedEnemy | The next damage you inflict on a marked enemy will be increased by %s%% and consume the Mark of the Moon. | card | 2 cards |
| 91 | 52 | yes | ReduceDamageFromMarkedEnemy | The next damage inflicted by the enemy will be reduced by %s%% and consume the Mark of the Moon. | card | |
| 92 | 11 | yes | AddBuffOnReceiveAttack | Whenever you are attacked, you have a %s%% chance of generating %s. | card | 1 card |
| 92 | 12 | yes | AddBuffOnReceiveAttackNegated | Whenever you are attacked, you have a %s%% chance of generating %s. | card | |
| 92 | 21 | yes | OpportunityToAttackChance | After using an attack skill, there is a chance of receiving another Opportunity to Attack. | numbers | 1 card |
| 92 | 22 | yes | OpportunityToAttackChanceNegated | After using an attack skill, there is a chance of receiving another Opportunity to Attack. | numbers | |
| 92 | 31 | yes | MarkedEnemyNextDamage | The next damage you inflict on a marked enemy will be increased by %s%% and consume the Mark of the Full Moon. | card | |
| 92 | 32 | yes | MarkedEnemyNextDamageNegated | The next damage you inflict on a marked enemy will be increased by %s%% and consume the Mark of the Full Moon. | card | |
| 92 | 41 | yes | TriggerBoundByFullMoonLight | If the effect Bound by Moonlight is active on your opponent, you will trigger Bound by the Full Moon's Light. | | 1 skill |
| 92 | 42 | yes | TriggerBoundByFullMoonLightNegated | If the effect Bound by Moonlight is active on your opponent, you will trigger Bound by the Full Moon's Light. | | |
| 92 | 51 | yes | RequiresBuffLevel | Can only be used with a buff of %s or higher. | cards | 3 skills |
| 92 | 52 | yes | CannotUseHeatSkills | You cannot use skills that increase Heat Points. | cards | |
| 93 | 11 | yes | ElementPercentageIncreaseFireElement | Fire element bonus damage is increased by %s%%. | number | 2 cards, 4 items, 3 monsters |
| 93 | 12 | yes | ElementPercentageDecreaseFireElement | Fire element is reduced by %s%%. | number | |
| 93 | 21 | yes | ElementPercentageIncreaseWaterElement | Water element is increased by %s%%. | number | 4 items, 6 monsters |
| 93 | 22 | yes | ElementPercentageDecreaseWaterElement | Water element is reduced by %s%%. | number | |
| 93 | 31 | yes | ElementPercentageIncreaseLightElement | Light element is increased by %s%%. | number | 7 cards, 8 monsters |
| 93 | 32 | yes | ElementPercentageDecreaseLightElement | Light element is reduced by %s%%. | number | 6 cards |
| 93 | 41 | yes | ElementPercentageIncreaseShadowElement | Shadow element is increased by %s%%. | number | 8 items, 1 monster |
| 93 | 42 | yes | ElementPercentageDecreaseShadowElement | Shadow element is reduced by %s%%. | number | |
| 93 | 51 | yes | ElementPercentageIncreaseAllElements | All elements are increased by %s%%. | number | 9 cards, 4 items |
| 93 | 52 | yes | ElementPercentageDecreaseAllElements | All elements are reduced by %s%%. | number | 8 cards |
| 94 | 11 | yes | ElementResistancePercentageIncreaseAllElementsRes | All elemental resistances are increased by %s%%. | number | 5 cards |
| 94 | 12 | yes | ElementResistancePercentageDecreaseAllElementsRes | All elemental resistances are reduced by %s%%. | number | 19 cards |
| 94 | 21 | yes | ElementResistancePercentageIncreaseFireRes | Fire resistance is increased by %s%%. | number | 8 items |
| 94 | 22 | yes | ElementResistancePercentageDecreaseFireRes | Fire resistance is reduced by %s%%. | number | 19 cards |
| 94 | 31 | yes | ElementResistancePercentageIncreaseWaterRes | Water resistance is increased by %s%%. | number | 8 items |
| 94 | 32 | yes | ElementResistancePercentageDecreaseWaterRes | Water resistance is reduced by %s%%. | number | |
| 94 | 41 | yes | ElementResistancePercentageIncreaseLightRes | Light resistance is increased by %s%%. | number | |
| 94 | 42 | yes | ElementResistancePercentageDecreaseLightRes | Light resistance is reduced by %s%%. | number | |
| 94 | 51 | yes | ElementResistancePercentageIncreaseDarkRes | Shadow resistance is increased by %s%%. | number | 12 items |
| 94 | 52 | yes | ElementResistancePercentageDecreaseDarkRes | Shadow resistance is reduced by %s%%. | number | 17 cards |
| 95 | 11 | yes | DropX2Chance | When a hunted monster drops an item, there's a %s%% chance that it drops the item a second time. This effect is only triggered when the dropped item is assigned to the player, not when it is shared in the group. | number | 4 cards, 6 items, 1 skill |
| 95 | 12 | yes | NoDropChance | When hunting monsters, there is a %s%% chance they will not drop any loot. | number | 1 card |
| 95 | 21 | yes | ChanceCausingXBuffOnEnemyOnAttack | On attack, there is a %s%% chance of inflicting %s on your opponent. | card | 46 cards, 57 items |
| 95 | 22 | yes | ChanceCausingXBuffOnEnemyOnAttackNegated | On attack, there is a %s%% chance of inflicting %s on your opponent. | card | |
| 95 | 31 | yes | ChanceReceivingXBuffOnAttack | On attack, there is a %s%% chance of receiving %s. | card | 14 cards, 76 items |
| 95 | 32 | yes | ChanceReceivingXBuffOnAttackNegated | On attack, there is a %s%% chance of receiving %s. | card | |
| 95 | 41 | yes | ChanceCausingXBuffOnEnemyOnDefence | When you're defending, there is a %s%% chance of inflicting %s on your opponent. | card | 11 cards |
| 95 | 42 | yes | ChanceCausingXBuffOnEnemyOnDefenceNegated | When you're defending, there is a %s%% chance of inflicting %s on your opponent. | card | |
| 95 | 51 | yes | ChanceReceivingXBuffOnDefence | When you're defending, there is a %s%% chance of receiving %s. | card | 9 items |
| 95 | 52 | yes | ChanceReceivingXBuffOnDefenceNegated | When you're defending, there is a %s%% chance of receiving %s. | card | |
| 96 | 11 | yes | IncreaseFairyElement | Increases the equipped fairy's element by %s. | number | 60 cards, 66 items, 1 skill |
| 96 | 12 | yes | DecreaseFairyElement | The equipped fairy's element decreases by %s. | number | |
| 96 | 21 | yes | IncreaseFairyElementOnAttack | On attack there is a %s%% chance of increasing your equipped fairy's element by %s. | numbers | 4 items |
| 96 | 22 | yes | DecreaseFairyElementOnAttack | On attack there is a %s%% chance of decreasing your equipped fairy's element by %s. | numbers | |
| 96 | 31 | yes | IncreaseDamageToMonsters | Damage to monsters is increased by %s%%. | number | 1 card, 2 items |
| 96 | 32 | yes | DecreaseDamageToMonsters | Damage to monsters is reduced by %s%%. | number | |
| 96 | 41 | yes | ExtraFishChance | Provides a %s%% chance when catching a fish to catch an extra fish. | number | 3 cards, 16 items |
| 96 | 42 | yes | ExtraFishChanceNegated | Provides a %s%% chance when catching a fish to catch an extra fish. | number | |
| 96 | 51 | yes | RareFishChance | The probability of catching a rare fish is increased by %s%%. | number | 1 card |
| 96 | 52 | yes | RareFishChanceNegated | The probability of catching a rare fish is increased by %s%%. | number | |
| 97 | 11 | yes | InflictByCurrentHpChance | Provides a (current HP/max. HP * %s)%% chance to inflict %s on your opponent. | card | |
| 97 | 12 | yes | InflictByMissingHpChance | Provides a (missing HP/max. HP * %s)%% chance to inflict %s on your opponent. | card | 2 skills |
| 97 | 21 | yes | UltimatePointsOnHit | If the attack is successful, you earn %s ultimate points. | number | 8 skills |
| 97 | 22 | yes | UltimatePointsOnBlockedAttack | If you are attacked while blocking, you earn %s ultimate points. | number | 1 card |
| 97 | 31 | yes | AllowUltimateSkills | You can use ultimate skills. | number | 1 card |
| 97 | 32 | yes | AllowUltimateSkillsNegated | You can use ultimate skills. | number | |
| 97 | 41 | yes | DarkElementAddBuff | When you're attacked with a shadow element skill, there is a %s%% chance of triggering %s. | card | 1 card |
| 97 | 42 | yes | DarkElementAddBuffNegated | When you're attacked with a shadow element skill, there is a %s%% chance of triggering %s. | card | |
| 97 | 51 | yes | AttackAndDefencePerDebuff | When debuffs are applied to you, attack and defence power are increased by %s%% per debuff. | number | 1 card |
| 97 | 52 | yes | AttackAndDefencePerBuff | When buffs are applied to you, attack and defence power are increased by %s%% per buff. | number | |
| 98 | 11 | yes | AllElementalDamageIncreasedChance | With a %s%% probability all elemental damage is increased by %s%%. | numbers | 2 cards |
| 98 | 12 | yes | AllElementalDamageReducedChance | With a %s%% probability all elemental damage is reduced by %s%%. | numbers | 14 cards |
| 98 | 21 | yes | FireDamageIncreasedChance | With a %s%% probability fire attack damage is increased by %s%%. | numbers | 9 cards |
| 98 | 22 | yes | FireDamageReducedChance | With a %s%% probability fire attack damage is reduced by %s%%. | numbers | 7 cards, 1 monster |
| 98 | 31 | yes | WaterDamageIncreasedChance | Water attack damage sustained has a %s%% probability of increasing by %s%%. | numbers | 11 cards |
| 98 | 32 | yes | WaterDamageReducedChance | With a %s%% probability water attack damage is reduced by %s%%. | numbers | 2 monsters |
| 98 | 41 | yes | LightDamageIncreasedChance | With a %s%% probability light attack damage is increased by %s%%. | numbers | 5 cards |
| 98 | 42 | yes | LightDamageReducedChance | With a %s%% probability light attack damage is reduced by %s%%. | numbers | 1 monster |
| 98 | 51 | yes | ShadowDamageIncreasedChance | With a %s%% probability shadow attack damage is increased by %s%%. | numbers | 10 cards |
| 98 | 52 | yes | ShadowDamageReducedChance | With a %s%% probability shadow attack damage is reduced by %s%%. | numbers | 5 cards, 1 monster |
| 99 | 11 | yes | IncreaseDamageToLowLevelPlant | Damage to low-level plants is increased by %s%%. | number | 3 items |
| 99 | 12 | yes | DecreaseDamageToLowLevelPlant | Damage to low-level plants is reduced by %s%%. | number | |
| 99 | 21 | yes | IncreaseDamageToLowLevelAnimal | Damage to low-level animals is increased by %s%%. | number | 3 items |
| 99 | 22 | yes | DecreaseDamageToLowLevelAnimal | Damage to low-level animals is reduced by %s%%. | number | |
| 99 | 31 | yes | IncreaseDamageToLowLevelMonster | Damage to low-level monsters is increased by %s%%. | number | 5 items |
| 99 | 32 | yes | DecreaseDamageToLowLevelMonster | Damage to low-level monsters is reduced by %s%%. | number | |
| 99 | 41 | yes | IncreaseDamageToKovolt | Damage to Kovolts is increased by %s%%. | number | 1 item |
| 99 | 42 | yes | DecreaseDamageToKovolt | Damage to Kovolts is reduced by %s%%. | number | |
| 99 | 51 | yes | IncreaseDamageToCatsie | Damage to Catsies is increased by %s%%. | number | 1 item |
| 99 | 52 | yes | DecreaseDamageToCatsie | Damage to Catsies is reduced by %s%%. | number | |
| 100 | 11 | yes | IncreaseDamageToLowLevelSpirit | Damage to low-level spirits is increased by %s%%. | number | 3 items |
| 100 | 12 | yes | DecreaseDamageToLowLevelSpirit | Damage to low-level spirits is reduced by %s%%. | number | |
| 100 | 21 | yes | IncreaseDamageToAngel | Damage to angels is increased by %s%%. | number | 2 items |
| 100 | 22 | yes | DecreaseDamageToAngel | Damage to angels is reduced by %s%%. | number | |
| 100 | 31 | yes | IncreaseDamageToDemon | Damage to demons is increased by %s%%. | number | 3 items |
| 100 | 32 | yes | DecreaseDamageToDemon | Damage to demons is reduced by %s%%. | number | |
| 100 | 41 | yes | IncreaseDamageToLowLevelUndead | Damage to low-level undead is increased by %s%%. | number | 5 items |
| 100 | 42 | yes | DecreaseDamageToLowLevelUndead | Damage to low-level undead is reduced by %s%%. | number | |
| 100 | 51 | yes | DecreaseProductionPointConsume | Production point consumption is reduced by %s%%. | number | 1 item |
| 100 | 52 | yes | IncreaseProductionPointConsume | Production point consumption is increased by %s%%. | number | |
| 101 | 11 | yes | IncreaseDamageToLODMonster | Damage to monsters in the Land of Death is increased by %s%%. | number | 1 card, 2 items |
| 101 | 12 | yes | DecreaseDamageToLODMonster | Damage to monsters in the Land of Death is reduced by %s%%. | number | |
| 101 | 21 | yes | IncreaseDamageToSealed | Damage to monsters from Sealed Vessels is increased by %s%%. | number | 1 item |
| 101 | 22 | yes | DecreaseDamageToSealed | Damage to monsters from Sealed Vessels is reduced by %s%%. | number | |
| 101 | 31 | yes | IncreaseXpGain | Experience gain is increased by %s%%. | number | 4 items |
| 101 | 32 | yes | DecreaseXpGain | Experience gain is reduced by %s%%. | number | |
| 101 | 41 | yes | IncreaseJXpGain | Job experience gain is increased by %s%%. | number | 3 items |
| 101 | 42 | yes | DecreaseJXpGain | Job experience gain is reduced by %s%%. | number | |
| 101 | 51 | yes | IncreaseDodge | Dodge is increased by %s%%. | number | 3 cards, 1 item |
| 101 | 52 | yes | DecreaseDodge | Dodge is reduced by %s%%. | number | 21 cards |
| 102 | 11 | yes | IncreaseSLDamage | Your specialist's attack skill points are increased by %s. | number | 11 items |
| 102 | 12 | yes | DecreaseSLDamage | Your specialist's attack skill points are reduced by %s. | number | |
| 102 | 21 | yes | IncreaseSLDefence | Your specialist's defence skill points are increased by %s. | number | 6 items |
| 102 | 22 | yes | DecreaseSLDefence | Your specialist's defence skill points are reduced by %s. | number | |
| 102 | 31 | yes | IncreaseSLElement | Your specialist's elemental skill points are increased by %s. | number | 27 items |
| 102 | 32 | yes | DecreaseSLElement | Your specialist's elemental skill points are reduced by %s. | number | |
| 102 | 41 | yes | IncreaseSLHp | Your specialist's HP/MP skill points are increased by %s. | number | 5 items |
| 102 | 42 | yes | DecreaseSLHp | Your specialist's HP/MP skill points are reduced by %s. | number | |
| 102 | 51 | yes | IncreaseHitRate | Hit rate is increased by %s%%. | number | 2 cards, 1 item |
| 102 | 52 | yes | DecreaseHitRate | Hit rate is reduced by %s%%. | number | 19 cards |
| 103 | 11 | yes | IncreaseAllAttack | All attacks are increased by %s%%. | number | 45 cards, 73 items |
| 103 | 12 | yes | DecreaseAllAttack | All attacks are reduced by %s%%. | number | 51 cards |
| 103 | 21 | yes | IncreaseMeleeAttack | Melee attacks are increased by %s%%. | number | 10 cards, 7 items |
| 103 | 22 | yes | DecreaseMeleeAttack | Melee attacks are reduced by %s%%. | number | |
| 103 | 31 | yes | IncreaseRangedAttack | Ranged attacks are increased by %s%%. | number | 4 cards, 4 items |
| 103 | 32 | yes | DecreaseRangedAttack | Ranged attacks are reduced by %s%%. | number | 1 card |
| 103 | 41 | yes | IncreaseMagicAttack | Magic attacks are increased by %s%%. | number | 12 cards, 4 items |
| 103 | 42 | yes | DecreaseMagicAttack | Magic attacks are reduced by %s%%. | number | 6 cards |
| 103 | 51 | yes | IncreaseConcentration | Concentration is increased by %s%%. | number | 1 item |
| 103 | 52 | yes | DecreaseConcentration | Concentration is reduced by %s%%. | number | |
| 104 | 11 | yes | ReflectOnDefence | When you're defending, there is a %s%% chance of %s%% of the damage being reflected at the enemy (up to 50%% of the max. HP of the player with the buff). | numbers | 25 cards |
| 104 | 12 | yes | ReflectOnDefenceNegated | When you're defending, there is a %s%% chance of %s%% of the damage being reflected at the opponent. | numbers | |
| 104 | 21 | yes | AreaDamageEachSecond | All opponents within %s space(s) take %s damage every 1.5 seconds. | numbers | 15 cards |
| 104 | 22 | yes | AreaDamageEachSecondNegated | All opponents within %s space(s) take %s damage every 1.5 seconds. | numbers | |
| 104 | 31 | yes | SummonMonsterOnDefence | When you're defending, there is a %s%% chance of summoning a(n) %s. | monster | 4 items, 2 monsters |
| 104 | 32 | yes | SummonTwoMonstersOnDefence | When you're defending, there is a %s%% chance of summoning two %s. | monster | 1 monster |
| 104 | 41 | yes | MateAttackIncreased | Increases the attack power of your NosMate by %s%%. | number | |
| 104 | 42 | yes | MateAttackIncreasedNegated | Increases the attack power of your NosMate by %s%%. | number | |
| 104 | 51 | yes | AreaBuffEachSecond | All opponents within %s space(s) suffer %s every 1.5 seconds. | card | 20 cards |
| 104 | 52 | yes | AreaBuffOnAlliesEachSecond | Allies within %s space(s) suffer [%s] every 1.5 seconds. | card | 3 cards |
| 105 | 11 | yes | ApocalypsePowerChance | When you're attacking, there is a %s%% chance (caster level * 18) of an opponent suffering damage from Apocalypse Power. They will also receive the corresponding debuff. | number | |
| 105 | 12 | yes | ApocalypsePowerChanceNegated | When you're attacking, there is a %s%% chance (caster level * 18) of an opponent suffering damage from Apocalypse Power. They will also receive the corresponding debuff. | number | |
| 105 | 21 | yes | ReflectionPowerChance | When you're attacking, there is a %s%% chance of receiving Reflection Power. | numbers | |
| 105 | 22 | yes | ReflectionPowerChanceNegated | When you're attacking, there is a %s%% chance of receiving Reflection Power. | numbers | |
| 105 | 31 | yes | WolfPowerChance | When you're attacking, there is a %s%% chance (caster level * 15) of an opponent suffering damage from Wolf Power. They will also receive the corresponding debuff. | number | |
| 105 | 32 | yes | WolfPowerChanceNegated | When you're attacking, there is a %s%% chance (caster level * 15) of an opponent suffering damage from Wolf Power. They will also receive the corresponding debuff. | number | |
| 105 | 41 | yes | KnockBackOnAttackChance | When you're attacking, there is a %s%% chance of the opponent being knocked back 4 spaces (only in PvP). | number | |
| 105 | 42 | yes | KnockBackOnDefenceChance | When you're defending, there is a %s%% chance of the opponent being knocked back 4 spaces (only in PvP). | number | |
| 105 | 51 | yes | ExplosionPowerChance | When you attack, there is a %s%% chance (caster level * 17) of an opponent suffering damage from Explosion Power. They will also receive the corresponding debuff. | number | |
| 105 | 52 | yes | ExplosionPowerChanceNegated | When you attack, there is a %s%% chance (caster level * 17) of an opponent suffering damage from Explosion Power. They will also receive the corresponding debuff. | number | |
| 106 | 11 | yes | AgilityPowerChance | When you're attacking, there is a %s%% chance of receiving Agility Power. | number | |
| 106 | 12 | yes | AgilityPowerChanceNegated | When you're attacking, there is a %s%% chance of receiving Agility Power. | number | |
| 106 | 21 | yes | LightningPowerChance | When you're attacking, there is a %s%% chance (caster level * 18) of an opponent suffering damage from Lightning Power. They will also receive the corresponding debuff. | number | |
| 106 | 22 | yes | LightningPowerChanceNegated | When you're attacking, there is a %s%% chance (caster level * 18) of an opponent suffering damage from Lightning Power. They will also receive the corresponding debuff. | number | |
| 106 | 31 | yes | CursePowerChance | When you're attacking, there is a %s%% chance of triggering Curse Power on the opponent. | number | |
| 106 | 32 | yes | CursePowerChanceNegated | When you're attacking, there is a %s%% chance of triggering Curse Power on the opponent. | number | |
| 106 | 41 | yes | BearPowerChance | When you're attacking, there is a %s%% chance (caster level * 23) of an opponent suffering damage from Bear Power. They will also receive the corresponding debuff. | number | |
| 106 | 42 | yes | BearPowerChanceNegated | When you're attacking, there is a %s%% chance (caster level * 23) of an opponent suffering damage from Bear Power. They will also receive the corresponding debuff. | number | |
| 106 | 51 | yes | FrostPowerChance | When you're attacking, there is a %s%% chance of receiving Frost Power. | number | |
| 106 | 52 | yes | FrostPowerChanceNegated | When you're attacking, there is a %s%% chance of receiving Frost Power. | number | |
| 107 | 11 | yes | MagicArmourFlat | Magic armour prevents %s damage. | numbers | 10 cards |
| 107 | 12 | yes | MagicArmourFlatNegated | Magic armour prevents %s damage. | numbers | |
| 107 | 21 | yes | ElementResistanceOnDefenceChance | When you're defending, there is a %s%% chance of your resistance to the element with which the opponent is attacking increasing by %s. | numbers | |
| 107 | 22 | yes | ElementResistanceOnDefenceChanceNegated | When you're defending, there is a %s%% chance of your resistance to the element with which the opponent is attacking decreasing by %s. | numbers | |
| 107 | 31 | yes | MaxAdditionalHpIncreased | The maximum additional HP increases by %s%%. | number | |
| 107 | 32 | yes | MaxAdditionalHpDecreased | The maximum additional HP decreases by %s%%. | number | |
| 107 | 41 | yes | IgnoreBlockChance | When your attack is blocked, there's a %s%% chance of ignoring the block. | number | |
| 107 | 42 | yes | IgnoreBlockChanceNegated | When your attack is blocked, there's a %s%% chance of ignoring the block. | number | |
| 107 | 51 | yes | DodgeIncreasedPercent | Dodge is increased by %s%%. | number | 1 card |
| 107 | 52 | yes | HitRateIncreasedPercent | Hit rate of all attacks is increased by %s%%. | number | 7 cards, 1 item |
| 108 | 11 | yes | ReflectCritOnDefence | When you receive a critical hit, there is a %s%% chance of %s%% being reflected to the opponent. | numbers | 10 cards |
| 108 | 12 | yes | ReflectCritOnDefenceNegated | When you receive a critical hit, there is a %s%% chance of %s%% being reflected to the opponent. | numbers | |
| 108 | 21 | yes | IncreaseDodgeByMissingHp | You have a (percent of HP missing * %s/100)%% probability of dodging attacks. | numbers | 10 cards |
| 108 | 22 | no | DecreaseDodgeByMissingHp |  | | |
| 108 | 31 | yes | IncreaseCritDamageWithCount | The final critical hit damage is increased by %s%% per critical hit (max. %s hits). | numbers | 10 cards |
| 108 | 32 | yes | IncreaseCritDamageWithCountNegated | The final critical hit damage is increased by %s%% per critical hit (max. %s hits). | numbers | |
| 108 | 41 | yes | TransferDamageToMp | When you're defending, there is a %s%% chance of %s%% of the damage being deducted from your MP instead of your HP. | numbers | |
| 108 | 42 | yes | TransferDamageToMpNegated | When you're defending, there is a %s%% chance of %s%% of the damage being deducted from your MP instead of your HP. | numbers | |
| 108 | 51 | yes | IncreaseAttackByMagicRes | Overall attack power is increased by %s%% of magic defence. | number | 10 cards |
| 108 | 52 | yes | IncreaseAttackByMagicResNegated | Overall attack power is increased by %s%% of magic defence. | number | |
| 109 | 11 | yes | LionLoaDamageChance | When attacking, there is a %s%% chance of %s%% additional damage being added by the lion loa. | numbers | 10 cards |
| 109 | 12 | yes | LionLoaDamageChanceNegated | When attacking, there is a %s%% chance of %s%% additional damage being added by the lion loa. | numbers | |
| 109 | 21 | yes | EagleLoaDamageChance | When attacking, there is a %s%% chance of %s%% additional damage being added by the eagle loa. | numbers | 10 cards |
| 109 | 22 | yes | EagleLoaDamageChanceNegated | When attacking, there is a %s%% chance of %s%% additional damage being added by the eagle loa. | numbers | |
| 109 | 31 | yes | SnakeLoaDamageChance | When attacking, there is a %s%% chance of %s%% additional damage being added by the snake loa. | numbers | 10 cards |
| 109 | 32 | yes | SnakeLoaDamageChanceNegated | When attacking, there is a %s%% chance of %s%% additional damage being added by the snake loa. | numbers | |
| 109 | 41 | yes | BearLoaDamageChance | When attacking, there is a %s%% chance of %s%% additional damage being added by the bear loa. | numbers | 10 cards |
| 109 | 42 | yes | BearLoaDamageChanceNegated | When attacking, there is a %s%% chance of %s%% additional damage being added by the bear loa. | numbers | |
| 109 | 51 | yes | IncreaseElementOnDebuff | When you receive a debuff, there is a %s%% chance of every element being increased by %s%%. | numbers | |
| 109 | 52 | yes | IncreaseElementOnDebuffNegated | When you receive a debuff, there is a %s%% chance of every element being increased by %s%%. | numbers | |
| 110 | 11 | yes | RecoveryHpOnDodge | Your HP increases by %s whenever you dodge. | number | 1 card |
| 110 | 12 | yes | RecoveryHpOnDodgeNegated | Your HP increases by %s whenever you dodge. | number | |
| 110 | 21 | yes | BeastKingTarget | The Beast King has chosen you as the target of his bite attack. | number | 1 card |
| 110 | 22 | yes | BeastKingTargetNegated | The Beast King has chosen you as the target of his bite attack. | number | |
| 110 | 31 | yes | MaxHpIncreased | Maximum HP is increased by %s%%. | number | 2 cards |
| 110 | 32 | yes | MaxHpDecreased | Maximum HP is decreased by %s%%. | number | |
| 110 | 41 | yes | MaxMpIncreased | Maximum MP is increased by %s%%. | number | |
| 110 | 42 | yes | MaxMpDecreased | Maximum MP is decreased by %s%%. | number | |
| 110 | 51 | yes | HpFromMissingHpOnDodge | Your HP increases by %s%% of missing HP when you dodge attacks. | number | 11 cards |
| 111 | 11 | yes | MateSynergyMateHpRestoredOnMonsterKill | If you or your NosMates defeat a monster, any NosMates who are currently active will be restored %s%% HP. | number | 1 card |
| 111 | 12 | yes | MateSynergyMateHpRestoredOnMonsterKillNegated | If you or your NosMates defeat a monster, any NosMates who are currently active will be restored %s%% HP. | number | |
| 111 | 21 | yes | MateSynergyOwnerHpRestoredOnMateDefeat | If one of your NosMates is defeated, you will be restored %s%% HP. | number | 1 card |
| 111 | 22 | yes | MateSynergyMateHpRestoredOnMateDefeat | If one of your NosMates is defeated, any NosMates who are currently active will be restored %s%% HP. | number | 1 card |
| 111 | 31 | yes | MateSynergyBuffOnSelfOnMonsterKillChance | If you defeat a monster, there is a %s%% chance of %s being cast on you. | card | 2 cards |
| 111 | 32 | yes | MateSynergyBuffOnMatesOnMonsterKillChance | If you defeat a monster, there is a %s%% chance of %s being cast on your NosMates. | card | |
| 111 | 41 | yes | MateSynergyMateAttackOnMonsterKillChance | If you defeat a monster, there is a %s%% chance of your NosMates' attack power increasing by %s%%. | numbers | 1 card |
| 111 | 42 | yes | MateSynergyMateDefenceOnMonsterKillChance | If you defeat a monster, there is a %s%% chance that all the defences of your NosMates will increase by %s%%. | numbers | 1 card |
| 111 | 51 | yes | MateSynergyAllMatesHpRestoredOnMonsterKillChance | If you defeat a monster, there is a %s%% chance of all your NosMates being restored %s%% HP. | numbers | 1 card |
| 111 | 52 | yes | MateSynergyAllMatesHpRestoredOnMonsterKillChanceNegated | If you defeat a monster, there is a %s%% chance of all your NosMates being restored %s%% HP. | numbers | |
| 112 | 11 | yes | MateAndSquadAttackOnMateMonsterKill | If your NosMates defeat a monster, your attack power will be increased by %s%%. | number | 1 card |
| 112 | 12 | yes | MateAndSquadDefenceOnMateMonsterKill | If your NosMates defeat a monster, your defences will be increased by %s%%. | number | 1 card |
| 112 | 21 | yes | MateAndSquadDebuffEnemiesOnDeath | If you're defeated, all opponents within %s spaces receive %s. | card | 1 card |
| 112 | 22 | yes | MateAndSquadBuffMatesOnDeath | If you're defeated, all of your NosMates within %s spaces receive %s. | card | 1 card |
| 112 | 31 | yes | MateAndSquadBuffOnSelfWhenAllMatesDefeatedChance | If all of your NosMates are defeated, there is a %s%% chance of %s being cast on you. | card | |
| 112 | 32 | yes | MateAndSquadBuffOnSelfWhenAllMatesDefeatedChanceNegated | If all of your NosMates are defeated, there is a %s%% chance of %s being cast on you. | card | |
| 112 | 41 | yes | MateAndSquadBuffMatesInRangeOnMonsterKill | If you defeat a monster, %s will be cast on any of your NosMates within %s spaces. | card | |
| 112 | 42 | yes | MateAndSquadBuffMatesInRangeOnMonsterKillNegated | If you defeat a monster, %s will be cast on any of your NosMates within %s spaces. | card | |
| 112 | 51 | yes | MateAndSquadSummonSquad | Summons Squad %s. | number | 5 cards |
| 112 | 52 | yes | MateAndSquadSummonSquadNegated | Summons Squad %s. | number | |
| 113 | 11 | yes | SquadAndGravitySquadAttackIncreased | Your squads' attack power is increased (%s + level x %s). | numbers | 3 cards |
| 113 | 12 | yes | SquadAndGravitySquadDefenceIncreased | Your squads' defence is increased (%s + level x %s). | numbers | 2 cards |
| 113 | 21 | yes | SquadAndGravityMateBuffChance | Your NosMates have a %s%% chance to receive %s. | card | 2 cards |
| 113 | 22 | yes | SquadAndGravityMateBuffChanceNegated | Your NosMates have a %s%% chance to receive %s. | card | |
| 113 | 31 | yes | SquadAndGravityGravPointsReducedPerBasicAttack | Your Grav Points reduce by %s each time you perform a basic attack. | number | 1 card |
| 113 | 32 | yes | SquadAndGravityAntiGravPointsReducedPerBasicAttack | Your Anti-Grav Points reduce by %s each time you perform a basic attack. | number | 1 card |
| 113 | 41 | yes | SquadAndGravityGravitationSkillsDisabled | All your gravitation skills are unavailable. | | 1 card |
| 113 | 42 | yes | SquadAndGravityAntiGravitationSkillsDisabled | All your anti-gravitation skills are unavailable. | | 1 card |
| 113 | 51 | yes | SquadAndGravityGravPointsReduced | Grav Points are reduced by %s. | number | 2 cards |
| 113 | 52 | yes | SquadAndGravityAntiGravPointsReduced | Anti-Grav Points are reduced by %s. | number | 2 cards |
| 114 | 11 | yes | FireDamageTakenIncreasedChance | If you are attacked with the fire element, there's a %s%% chance the damage will be increased by %s%%. | numbers | 3 cards |
| 114 | 12 | yes | FireDamageTakenReducedChance | If you are attacked with the fire element, there's a %s%% chance the damage will be reduced by %s%%. | numbers | 2 cards, 4 items |
| 114 | 21 | yes | WaterDamageTakenIncreasedChance | If you are attacked with the water element, there's a %s%% chance the damage will be increased by %s%%. | numbers | 2 cards |
| 114 | 22 | yes | WaterDamageTakenReducedChance | If you are attacked with the water element, there's a %s%% chance the damage will be reduced by %s%%. | numbers | 1 card, 16 items |
| 114 | 31 | yes | LightDamageTakenIncreasedChance | If you are attacked with the light element, there's a %s%% chance the damage will be increased by %s%%. | numbers | 3 cards |
| 114 | 32 | yes | LightDamageTakenReducedChance | If you are attacked with the light element, there's a %s%% chance the damage will be reduced by %s%%. | numbers | 1 card, 12 items |
| 114 | 41 | yes | ShadowDamageTakenIncreasedChance | If you are attacked with the shadow element, there's a %s%% chance the damage will be increased by %s%%. | numbers | 1 card |
| 114 | 42 | yes | ShadowDamageTakenReducedChance | If you are attacked with the shadow element, there's a %s%% chance the damage will be reduced by %s%%. | numbers | 9 cards, 12 items |
| 114 | 51 | yes | EnemySoftCritDamageReduced | Reduces enemies' soft crit damage by %s%%. | number | 11 cards, 6 items |
| 114 | 52 | yes | EnemySoftCritDamageReducedNegated | Reduces enemies' soft crit damage by %s%%. | number | |
| 115 | 11 | yes | FishingCatchChanceIncreased | The probability of catching a fish is increased by %s%%. | number | 4 items |
| 115 | 12 | yes | FishingCatchChanceReduced | The probability of catching a fish is reduced by %s%%. | number | |
| 115 | 21 | yes | FishingLineBreakChanceIncreased | The probability of your fishing line breaking is increased by %s%%. | number | |
| 115 | 22 | yes | FishingLineBreakChanceReduced | The probability of your fishing line breaking is reduced by %s%%. | number | 1 card, 4 items |
| 115 | 31 | yes | FishingBaitNotConsumedChance | There's a %s%% chance of the bait not being consumed when you cast your fishing line. | number | 1 card |
| 115 | 32 | yes | FishingBaitNotConsumedChanceNegated | There's a %s%% chance of the bait not being consumed when you cast your fishing line. | number | |
| 115 | 41 | yes | FishingFishSizeIncreasedChance | There's a %s%% chance that the size of the fish caught increases by %s%%. | numbers | 1 item |
| 115 | 42 | yes | FishingFishSizeReducedChance | There's a %s%% chance that the size of the fish caught decreases by %s%%. | numbers | |
| 115 | 51 | yes | FishingFishingExperienceIncreased | The fishing experience points you receive are increased by %s%%. | number | 1 card, 4 items |
| 115 | 52 | yes | FishingFishingExperienceReduced | The fishing experience points you receive are reduced by %s%%. | number | |
| 116 | 11 | yes | CleansingArmourPowerChance | %s%% chance to trigger Power of Cleansing Armour when defending. | number | |
| 116 | 12 | yes | CleansingArmourPowerChanceNegated | %s%% chance to trigger Power of Cleansing Armour when defending. | number | |
| 116 | 21 | yes | RegenerationPowerChance | %s%% chance to trigger Power of Regeneration when defending. | number | |
| 116 | 22 | yes | RegenerationPowerChanceNegated | %s%% chance to trigger Power of Regeneration when defending. | number | |
| 116 | 31 | yes | FlamePowerChance | %s%% chance to trigger Power of the Flame when defending. | number | |
| 116 | 32 | yes | FlamePowerChanceNegated | %s%% chance to trigger Power of the Flame when defending. | number | |
| 116 | 41 | yes | PurityPowerChance | %s%% chance to trigger Power of Purity when defending. | number | |
| 116 | 42 | yes | PurityPowerChanceNegated | %s%% chance to trigger Power of Purity when defending. | number | |
| 116 | 51 | yes | ResistancePowerChance | %s%% chance to trigger Power of Resistance when defending. | number | |
| 116 | 52 | yes | ResistancePowerChanceNegated | %s%% chance to trigger Power of Resistance when defending. | number | |
| 117 | 11 | yes | BloodPowerChance | %s%% chance to trigger Power of Blood when defending. | number | |
| 117 | 12 | yes | BloodPowerChanceNegated | %s%% chance to trigger Power of Blood when defending. | number | |
| 117 | 21 | yes | ConversionPowerChance | %s%% chance to trigger Power of Conversion when defending. | number | |
| 117 | 22 | yes | ConversionPowerChanceNegated | %s%% chance to trigger Power of Conversion when defending. | number | |
| 117 | 31 | yes | UnyieldingPowerChance | %s%% chance to trigger Power of Unyielding when defending. | number | |
| 117 | 32 | yes | UnyieldingPowerChanceNegated | %s%% chance to trigger Power of Unyielding when defending. | number | |
| 117 | 41 | yes | InstinctPowerChance | %s%% chance to trigger Power of Instinct when defending. | number | |
| 117 | 42 | yes | InstinctPowerChanceNegated | %s%% chance to trigger Power of Instinct when defending. | number | |
| 117 | 51 | yes | HealingPowerChance | %s%% chance to trigger Power of Healing when defending. | number | |
| 117 | 52 | yes | HealingPowerChanceNegated | %s%% chance to trigger Power of Healing when defending. | number | |
| 118 | 11 | yes | ArmourPiercingPierceArmour | Pierces armour. Increases damage of Pinpoint attacks. | | 1 card |
| 118 | 12 | yes | ArmourPiercingPierceArmourThoroughly | Pierces armour thoroughly. Significantly increases damage of Pinpoint attacks. | | 1 card |
| 118 | 21 | yes | ArmourPiercingCountsAsPinpoint | Counts as a Pinpoint attack. Damage against targets with pierced armour is increased by %s%%. | number | 4 skills |
| 118 | 22 | yes | ArmourPiercingCountsAsPinpointNegated | Counts as a Pinpoint attack. Damage against targets with pierced armour is increased by %s%%. | number | |
| 118 | 31 | yes | ArmourPiercingCriticalDamageWhileActive | Increases critical damage by %s%% if %s is active. | card | 1 skill |
| 118 | 32 | yes | ArmourPiercingCriticalDamageWhileActiveReduced | Reduces critical damage by %s%% if %s is active. | card | |
| 118 | 41 | yes | ArmourPiercingCriticalChanceWhileActive | Increases the chance of inflicting a critical hit by %s%% if %s is active. | card | 2 skills |
| 118 | 42 | yes | ArmourPiercingCriticalChanceWhileActiveReduced | Reduces the chance of inflicting a critical hit by %s%% if %s is active. | card | |
| 118 | 51 | yes | ArmourPiercingOnBlockWhileActive | You receive %s when you block while %s is active. | cards | |
| 118 | 52 | yes | ArmourPiercingOnAttackWhileActive | The target receives [%s] when you attack while [%s] is active. | cards | 3 skills |
| 119 | 11 | yes | HeatPointsAttackByHeatPoints | Depending on your Heat Points, your attack power is increased from %s%% to %s%%. | numbers | 1 card, 2 skills |
| 119 | 12 | yes | HeatPointsAttackByHeatPointsNegated | Depending on your Heat Points, your attack power is increased from %s%% to %s%%. | numbers | |
| 119 | 21 | yes | HeatPointsAttackRangeByHeatPoints | Depending on your Heat Points, your attack range is increased from %s to %s. | numbers | 1 card |
| 119 | 22 | yes | HeatPointsAttackRangeByHeatPointsNegated | Depending on your Heat Points, your attack range is increased from %s to %s. | numbers | |
| 119 | 31 | yes | HeatPointsAttackRadiusByHeatPoints | Depending on your Heat Points, your attack radius is increased from %s%% to %s%%. | numbers | |
| 119 | 32 | yes | HeatPointsAttackRadiusByHeatPointsNegated | Depending on your Heat Points, your attack radius is increased from %s%% to %s%%. | numbers | |
| 119 | 41 | yes | HeatPointsPullEnemiesOnHighHeating | If the High Heating effect is active, enemies from %s spaces around the target are pulled together in one place. | number | 1 skill |
| 119 | 42 | yes | HeatPointsPullEnemies | Pulls enemies from %s spaces around the target together in one place. | number | 2 skills |
| 119 | 51 | yes | HeatPointsEnemyHpReducedByDamageTakenOnHighHeating | If the High Heating effect or higher is active, the opponent's HP is reduced by %s%% of the damage you take. | number | 1 card |
| 119 | 52 | yes | HeatPointsEnemyHpReducedByDamageTakenOnHighHeatingNegated | If the High Heating effect or higher is active, the opponent's HP is reduced by %s%% of the damage you take. | number | |
| 120 | 11 | yes | HeatAndGravityConsumeHeatForDamage | All Heat Points are consumed. The damage increases by %s%% of the consumed Heat Points. | number | 1 skill |
| 120 | 12 | yes | HeatAndGravityConsumeHeatForDamageNegated | All Heat Points are consumed. The damage increases by %s%% of the consumed Heat Points. | number | |
| 120 | 21 | yes | HeatAndGravityGainSharpness | You receive %s Sharpness Points. | number | 6 skills |
| 120 | 22 | yes | HeatAndGravityLoseSharpness | You lose %s Sharpness Points. | number | 1 card |
| 120 | 31 | yes | HeatAndGravityGainGravity | You receive %s Grav Points and lose %s Antigrav Points. | numbers | 4 skills |
| 120 | 32 | yes | HeatAndGravityGainAntiGravity | You receive %s Anti-Grav Points and lose %s Grav Points. | numbers | 5 skills |
| 120 | 41 | yes | HeatAndGravityGravitationDamage | The damage of Gravitation skills is increased by %s%%. | number | |
| 120 | 42 | yes | HeatAndGravityAntiGravitationDamage | The damage of Anti-Gravitation skills is increased by %s%%. | number | |
| 120 | 51 | yes | HeatAndGravityDamageFromGravityPool | Increases damage by (current number of Grav and Anti-Grav Points) * %s%%. All Grav and Anti-Grav Points are consumed. | number | 1 skill |
| 120 | 52 | yes | HeatAndGravityDamageFromBothPools | Increases damage by (current number of Grav and Anti-Grav Points) * %s%%. All Grav and Anti-Grav Points are consumed. | number | |
| 121 | 11 | yes | DamageIncreasedWhileBuffActive | Increases damage by %s%% if %s is active. | card | |
| 121 | 12 | yes | DamageReducedWhileBuffActive | Reduces damage by %s%% if %s is active. | card | 3 cards |
| 121 | 21 | yes | MpCostIncreasedWhileBuffActive | MP consumption of skills (including magic) is increased by %s%% if %s is active. | card | |
| 121 | 22 | yes | MpCostReducedWhileBuffActive | MP consumption of skills (including magic) is reduced by %s%% if %s is active. | card | 1 skill |
| 121 | 31 | yes | WaterElementWhileBuffActive | Water element is increased by %s if %s is active. | card | |
| 121 | 32 | yes | AllResistancesWhileBuffActive | All elemental resistances are increased by %s if %s is active. | card | 1 card |
| 121 | 41 | yes | MaxMpSpentForFuelPoints | You lose %s%% of your max. MP and receive %s Fuel Points. | numbers | 1 card, 1 skill |
| 121 | 42 | yes | MaxMpSpentForFuelPointsNegated | You lose %s%% of your max. MP and receive %s Fuel Points. | numbers | |
| 121 | 51 | yes | FuelPointsSpentForDamage | You consume %s Fuel Points. Your damage is increased by %s%%. | numbers | 4 skills |
| 121 | 52 | yes | FuelPointsSpentForDamageNegated | You consume %s Fuel Points. Your damage is increased by %s%%. | numbers | 1 card |
| 122 | 11 | yes | FuelPointsConsumeForShadow | You consume %s Fuel Points. Your shadow element is increased by %s%%. | numbers | |
| 122 | 12 | yes | FuelPointsConsumeForShadowNegated | You consume %s Fuel Points. Your shadow element is increased by %s%%. | numbers | |
| 122 | 21 | yes | FuelPointsConsumeForEffect | You consume %s Fuel Points and receive the %s effect. | card | 2 skills |
| 122 | 22 | yes | FuelPointsLoseForEffectOnTarget | You lose %s Fuel Points and inflict %s to the target. | card | 1 skill |
| 122 | 31 | yes | FuelPointsConsumeForCooldownReset | You consume %s Fuel Points. There's a %s%% chance to reset the cooldown of the used skill. | numbers | 1 skill |
| 122 | 32 | yes | FuelPointsConsumeForCooldownResetNegated | You consume %s Fuel Points. There's a %s%% chance to reset the cooldown of the used skill. | numbers | |
| 122 | 41 | yes | FuelPointsConsumeForDefencePierce | You consume %s Fuel Points and ignore %s%% of the opponent's defence. | numbers | 1 skill |
| 122 | 42 | yes | FuelPointsConsumeForDefencePierceNegated | You consume %s Fuel Points and ignore %s%% of the opponent's defence. | numbers | |
| 122 | 51 | yes | FuelPointsGainHeat | You receive %s Heat Points. | number | 6 skills |
| 122 | 52 | yes | FuelPointsLoseHeat | You lose %s Heat Points. | number | 1 card, 3 skills |
| 123 | 11 | yes | TameStarPetChance | Tames %s-star pets with a %s%% chance. | numbers | 2 skills |
| 123 | 12 | yes | TameStarPetChanceNegated | Tames %s-star pets with a %s%% chance. | numbers | |
| 123 | 21 | yes | DebuffEndsAfterPlayerHits | This debuff disappears when you get hit %sx by other players. | number | 2 cards |
| 123 | 22 | yes | DebuffEndsAfterPlayerHitsNegated | This debuff disappears when you get hit %sx by other players. | number | |
| 123 | 31 | yes | UserHpRecovered | %s%% of the user's HP are recovered. | number | 2 cards |
| 123 | 32 | yes | UserHpRecoveredNegated | %s%% of the user's HP are recovered. | number | |
| 123 | 41 | yes | DiesOnAnyAction | You die as soon as you move, attack or use a skill. | | 1 card |
| 123 | 42 | yes | DiesOnAnyActionNegated | You die as soon as you move, attack or use a skill. | | |
| 123 | 51 | yes | Act9MonsterDamageIncreased | Increases damage to all monsters in Act 9 (excluding raids) and the Act 9 Land of Life by %s%%. | number | 1 card, 9 items |
| 123 | 52 | yes | Act9MonsterDamageTakenReduced | Reduces damage from all monsters in Act 9 (excluding raids) and the Act 9 Land of Life by %s%%. | number | 4 items |
| 124 | 11 | yes | TokenSystemRequiresTokens | Can only be cast if you have %s tokens. | number | 7 skills |
| 124 | 12 | yes | TokenSystemRequiresTokensNegated | Can only be cast if you have %s tokens. | number | |
| 124 | 21 | yes | TokenSystemChanceToGainTokens | Provides a %s%% chance of receiving %s token(s). | numbers | 4 skills |
| 124 | 22 | yes | TokenSystemChanceToGainTokensNegated | Provides a %s%% chance of receiving %s token(s). | numbers | |
| 124 | 31 | yes | TokenSystemEnhancementActive | Token enhancement buff active. | | 4 cards |
| 124 | 32 | yes | TokenSystemEnhancementActiveNegated | Token enhancement buff active. | | |
| 124 | 41 | yes | TokenSystemGaugeIncrease | Token gauge increased by %s. | number | 5 cards, 55 skills |
| 124 | 42 | yes | TokenSystemGaugeReduced | Token gauge reduced by %s. | number | |
| 124 | 51 | yes | TokenSystemSpendForGuaranteedReward | If you spend %s tokens, you are guaranteed to receive %s. | card | 11 skills |
| 124 | 52 | yes | TokenSystemSpendForGuaranteedEffect | If you spend %s tokens, you are guaranteed to deal %s to the target. | card | 6 skills |
| 125 | 11 | yes | AttackForSpentTokens | If you spend %s token(s), your attack power increases by %s%%. | numbers | 9 skills |
| 125 | 12 | yes | SpecialistElementForSpentTokens | If you spend %s tokens, your specialist's original element increases by %s%%. | numbers | |
| 125 | 21 | yes | AttackForMineralTokens | If you have %s Mineral tokens, your attack power is increased by %s%%. | numbers | |
| 125 | 22 | yes | DefenceForMineralTokens | If you have %s Mineral tokens, your defence power is increased by %s%%. | numbers | |
| 125 | 31 | yes | GaugeIncreasedOnDamageTaken | When you take damage, the token gauge increases by %s (max. %sx). | numbers | 8 cards |
| 125 | 32 | yes | GaugeIncreasedOnDamageTakenNegated | When you take damage, the token gauge increases by %s (max. %sx). | numbers | |
| 125 | 41 | yes | InflictOnEnemyOnAttackChance | On attack there is a %s%% chance of inflicting %s on your enemy. | card | |
| 125 | 42 | yes | TriggerOnAttackChance | On attack there is a %s%% chance of triggering %s. | card | 1 card |
| 125 | 51 | yes | AttackForExplosiveChargeTokens | If you have %s Explosive Charge tokens, your attack power is increased by %s%%. | numbers | |
| 125 | 52 | yes | DodgeForExplosiveChargeTokens | If you have %s Explosive Charge tokens, your dodge is increased by %s%%. | numbers | |
| 126 | 11 | yes | TriggerOnSelfAndOwnerChance | Has a %s%% probability of triggering %s on itself and its owner. | card | 4 skills |
| 126 | 12 | yes | RemoveFromSelfAndOwnerChance | Has a %s%% probability of removing %s from itself and its owner. | card | |
| 126 | 21 | yes | DamageFromMainWeaponAttack | When you cast an attack skill, the damage dealt is increased by %s%% of your main weapon's attack power. | number | |
| 126 | 22 | yes | DamageFromSecondaryWeaponAttack | When you cast an attack skill, the damage dealt is increased by %s%% of your secondary weapon's attack power. | number | |
| 126 | 31 | yes | ExtraRaidTokenChance | Provides a %s%% chance to gain an additional raid token (excluding hardcore raid tokens). | number | 1 item |
| 126 | 32 | yes | ExtraRaidTokenIncludingHardcoreChance | There is a %s%% chance that you'll get an additional raid token (including hardcore raid tokens). | number | 3 items |
| 126 | 41 | yes | ExtraRaidBoxChance | There is a %s%% chance that you'll get an additional raid box. | number | 1 card, 16 items, 1 skill |
| 126 | 42 | yes | ExtraRaidBoxChanceNegated | There is a %s%% chance that you'll get an additional raid box. | number | |
| 126 | 51 | yes | AttackForPyrosphereTokens | If you have %s Pyrosphere tokens, your attack power is increased by %s%%. | numbers | |
| 126 | 52 | yes | FireElementForPyrosphereTokens | If you have %s Pyrosphere tokens, your fire element is increased by %s%%. | numbers | |
| 127 | 11 | yes | NamedRaidAndHardcoreAttack | All attacks in the %s raid and hardcore raid are increased by %s%%. | raid | 21 cards |
| 127 | 12 | yes | NamedRaidAndHardcoreDefence | All defences in the %s raid and hardcore raid are increased by %s%%. | raid | |
| 127 | 21 | yes | AllHardcoreRaidsAttack | All attacks in all hardcore raids are increased by %s%%. | number | 1 card, 1 item |
| 127 | 22 | yes | AllHardcoreRaidsDefence | All defences in all hardcore raids are increased by %s%%. | number | |
| 127 | 31 | yes | AttackForSpareBatteryTokens | If you have %s Spare Battery tokens, your attack power is increased by %s%%. | numbers | 3 cards |
| 127 | 32 | yes | HitRateForSpareBatteryTokens | If you have %s Spare Battery tokens, your hit rate is increased by %s%%. | numbers | |
| 127 | 41 | yes | AttackInSealedVesselsAndGlacernon | Increases attack power by %s%% when fighting monsters from Sealed Vessels and by %s%% when fighting normal monsters in Glacernon. | numbers | 1 card |
| 127 | 42 | yes | AttackReducedInSealedVesselsAndGlacernon | Reduces attack power by %s%% when fighting monsters from Sealed Vessels and by %s%% when fighting normal monsters in Glacernon. | numbers | |
| 127 | 51 | yes | GlacernonPvpAttackIncreased | Increases PvP attack power in Glacernon by %s%%. | number | 7 items |
| 127 | 52 | yes | GlacernonPvpAttackReduced | Reduces PvP attack power in Glacernon by %s%%. | number | |
| 128 | 11 | yes | GlacernonPvpDamageIncreased | Increases damage in PvP in Glacernon by %s%%. | number | |
| 128 | 12 | yes | GlacernonPvpDamageTakenReduced | Reduces damage taken in PvP in Glacernon by %s%%. | number | 7 items |
| 128 | 21 | yes | CelestialSpireCatacombsAttack | All attacks in the Celestial Spire Catacombs are increased by %s%%. | number | 1 card, 4 items |
| 128 | 22 | yes | CelestialSpireCatacombsDefence | All defences in the Celestial Spire Catacombs are increased by %s%%. | number | |
| 128 | 31 | yes | Act10MonsterDamageIncreased | Increases damage to all monsters in Act 10 (excluding raids) by %s%%. | number | 10 items |
| 128 | 32 | yes | Act10MonsterDamageTakenReduced | Reduces damage received from all monsters in Act 10 (excluding raids) by %s%%. | number | 4 items |
| 128 | 41 | yes | GuaranteedBuffOnOwnerOnly | Provides a 100%% chance to receive %s. This effect is only applied if you (not your pet) has it. | cards | 7 items |
| 128 | 42 | yes | GuaranteedBuff | Provides a 100%% chance to receive %s. | cards | |
| 128 | 51 | yes | DodgeChanceLimitedUses | Provides a %s%% chance to dodge an enemy attack (max. %s times). | numbers | 2 cards |
| 128 | 52 | yes | NextAttackHitsChanceLimitedUses | Provides a %s%% chance that your next attack hits (max. %s times). | numbers | 2 cards |
| 129 | 11 | yes | PvpDodgeIncreased | Increases dodge in PvP by %s%%. | number | 1 card, 4 items |
| 129 | 12 | yes | PvpDodgeReduced | Reduces dodge in PvP by %s%%. | number | |
| 129 | 21 | yes | NezarunRaidDamageIncreased | Increases damage to all monsters in the Nezarun and Crusher Nezarun raids by %s%%. | number | 2 cards |
| 129 | 22 | yes | NezarunRaidDamageIncreasedNegated | Increases damage to all monsters in the Nezarun and Crusher Nezarun raids by %s%%. | number | |
| 129 | 31 | yes | NoExperience | Cannot earn experience of any kind. | | 1 card |
| 129 | 32 | yes | NoExperienceNegated | Cannot earn experience of any kind. | | |
| 129 | 41 | yes | TriggerOnAllyChance | Provides a %s%% chance to trigger %s on an ally. | card | 1 skill |
| 129 | 42 | yes | TriggerOnAllyChanceNegated | Provides a %s%% chance to trigger %s on an ally. | card | |
| 129 | 51 | no | AttackPerStack | All attacks are increased by %s%% per attack (max. %s stacks). | | 3 cards |
| 129 | 52 | no | DefencePerStack | All defences are increased by %s%% per attack (max. %s stacks). | | |
| 130 | 11 | no | HeroSummonAndSyncHeroSummonChanceOnAttackSkill | When you use an attack skill, there is a %s%% chance that a hero will be summoned to attack your target and deal an extra %s%% of the damage you have already inflicted. | | 12 cards |
| 130 | 12 | no | HeroSummonAndSyncHeroSummonChanceOnAttackSkillNegated | When you use an attack skill, there is a %s%% chance that a hero will be summoned to attack your target and deal an extra %s%% of the damage you have already inflicted. | | |
| 130 | 21 | no | HeroSummonAndSyncHeroSummonChanceIncreased | Increases the chance to summon a hero by %s%%. | | 4 cards |
| 130 | 22 | no | HeroSummonAndSyncHeroSummonChanceIncreasedNegated | Increases the chance to summon a hero by %s%%. | | |
| 130 | 31 | no | HeroSummonAndSyncSummonedHeroAttackIncreased | Increases the summoned hero's attack by %s%%. | | 4 cards |
| 130 | 32 | no | HeroSummonAndSyncSummonedHeroAttackIncreasedNegated | Increases the summoned hero's attack by %s%%. | | |
| 130 | 41 | no | HeroSummonAndSyncFinalDamagePerSyncBuffLevel | Final damage is increased by %s%% for each sync buff level. | | 4 skills |
| 130 | 42 | no | HeroSummonAndSyncFinalDamagePerSyncBuffLevelNegated | Final damage is increased by %s%% for each sync buff level. | | |
| 130 | 51 | no | HeroSummonAndSyncAttackWithDimensionalSynchronisation | If you have the Dimensional Synchronisation buff, all attacks are increased by %s%% (of the buff level). | | 4 cards |
| 130 | 52 | no | HeroSummonAndSyncDefenceWithDimensionalSynchronisation | If you have the Dimensional Synchronisation buff, all defences are increased by %s%% (of the buff level). | | 4 cards |
| 131 | 11 | yes | RaidAttackIncreased | All attacks in raids are increased by %s%%. | number | 1 card, 9 items |
| 131 | 12 | yes | RaidAttackIncreasedNegated | All attacks in raids are increased by %s%%. | number | |
| 131 | 21 | yes | DurationReducedOnBlackout | The duration is reduced by %s second(s) if a Daze is triggered. | number | 4 cards |
| 131 | 22 | yes | DurationReducedOnBlackoutNegated | The duration is reduced by %s second(s) if a Daze is triggered. | number | |
| 131 | 31 | yes | StoredDamageTakenAppliedOnExpiry | Stores %s%% of the damage taken while the debuff is active. After the debuff expires, the HP is reduced by this value (up to %s%% of max. HP). | numbers | 2 cards |
| 131 | 32 | yes | StoredDamageDealtAppliedOnExpiry | Stores %s%% of the damage dealt while the debuff is active. After the debuff expires, the HP is reduced by this value (up to %s%% of max. HP). | numbers | |
| 131 | 41 | yes | WieldShadowSword | You wield the sinister shadow sword which channels the shadow element. | number | 1 card |
| 131 | 42 | yes | WieldHolySword | You wield the holy sword which channels the light element. | number | 1 skill |
| 131 | 51 | yes | RemoveDebuffsUpToLevel | Removes %s debuffs up to level %s. | numbers | 1 card |
| 131 | 52 | yes | RemoveDebuffsUpToLevelNegated | Removes %s debuffs up to level %s. | numbers | |
| 132 | 11 | yes | DamageIncreasedOnLowHpTarget | Damage to targets with less than %s%% HP is increased by %s%%. | numbers | 3 cards |
| 132 | 12 | yes | DamageIncreasedOnLowHpTargetNegated | Damage to targets with less than %s%% HP is increased by %s%%. | numbers | |
| 132 | 21 | yes | RaidBoxRarity7And8ChanceIncreased | Increases the chance to get a raid box of rarity level 7 & 8 upon completing a regular or hardcore raid by %s%%. | number | 8 items |
| 132 | 22 | yes | RaidBoxRarity7And8ChanceIncreasedNegated | Increases the chance to get a raid box of rarity level 7 & 8 upon completing a regular or hardcore raid by %s%%. | number | |
