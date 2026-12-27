# Who a card effect works on

Generated from the code by `CardEffectBearerTests`, which puts each effect on a player, a partner, a pet and a
monster and measures the hits they deal and take, their maximum HP and MP, their speed and the terms of a
skill they cast. An effect that changes none of these is not listed.

## On some of them only

| Effect | Player | Partner | Pet | Monster | Why |
|---|---|---|---|---|---|
| RecoveryMaxHpIncreased | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| RecoveryMaxHpDecreased | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| RecoveryMaxMpIncreased | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| RecoveryMaxMpDecreased | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| MaxHpmpMaximumHpIncreased | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| MaxHpmpMaximumHpDecreased | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| MaxHpmpMaximumMpIncreased | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| MaxHpmpMaximumMpDecreased | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| MaxHpmpIncreasesMaximumHp | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| MaxHpmpDecreasesMaximumHp | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| MaxHpmpIncreasesMaximumMp | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| MaxHpmpDecreasesMaximumMp | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| MaxHpmpMaximumHpmpIncreased | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| MaxHpmpMaximumHpmpDecreased | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| NoDefeatAndNoDamageMaxHpIncreased | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| NoDefeatAndNoDamageMaxHpDecreased | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| BearSpiritDamageAgainstMonsters |  |  |  | hits | Its sentence is about monsters. |
| FrozenDebuffCriticalChanceByHeatPoints | hits |  |  |  | Only a player has heat points. |
| AttackSkillCooldownResetChance | cooldown |  |  |  | No recording shows a NosMate's or a monster's cooldown reset by a card. |
| UsesWithoutCooldown | cooldown |  |  |  | No recording shows a NosMate's or a monster's cooldown reset by a card. |
| MaxHpIncreased | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| MaxHpDecreased | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| MaxMpIncreased | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| MaxMpDecreased | maximum | maximum | maximum |  | No card a monster can get changes its maximum. |
| HeatPointsAttackByHeatPoints | hits |  |  |  | Only a player has heat points. |
| HeatPointsAttackRangeByHeatPoints | range |  |  |  | Only a player has heat points. |

## On all four

| Effect | Changes |
|---|---|
| SpecialAttackFailIfMiss | hits |
| SpecialDefenceAllDefenceNullified | hits |
| SpecialDefenceMeleeDefenceNullified | hits |
| SpecialDefenceRangedDefenceNullified | hits |
| SpecialDefenceMagicDefenceNullified | hits |
| SpecialDefenceNoDefence | hits |
| AttackPowerAllAttacksIncreased | hits |
| AttackPowerAllAttacksDecreased | hits |
| AttackPowerMeleeAttacksIncreased | hits |
| AttackPowerMeleeAttacksDecreased | hits |
| AttackPowerRangedAttacksIncreased | hits |
| AttackPowerRangedAttacksDecreased | hits |
| AttackPowerMagicalAttacksIncreased | hits |
| AttackPowerMagicalAttacksDecreased | hits |
| AttackPowerAttackLevelIncreased | hits |
| AttackPowerAttackLevelDecreased | hits |
| TargetAllHitRateIncreased | hits |
| TargetAllHitRateDecreased | hits |
| TargetMeleeHitRateIncreased | hits |
| TargetMeleeHitRateDecreased | hits |
| TargetRangedHitRateIncreased | hits |
| TargetRangedHitRateDecreased | hits |
| TargetDamageToMonstersIncreased | hits |
| CriticalInflictingIncreased | hits |
| CriticalInflictingReduced | hits |
| CriticalDamageIncreased | hits |
| CriticalDamageIncreasedInflictingReduced | hits |
| CriticalDamageIncreasingPropability | hits |
| CriticalDamageReducingPropability | hits |
| CriticalReceivingIncreased | hits |
| CriticalReceivingDecreased | hits |
| CriticalDamageFromCriticalIncreased | hits |
| CriticalDamageFromCriticalDecreased | hits |
| SpecialCriticalAlwaysInflict | hits |
| SpecialCriticalNeverInflict | hits |
| SpecialCriticalAlwaysReceives | hits |
| SpecialCriticalNeverReceives | hits |
| SpecialCriticalInflictingChancePercent | hits |
| SpecialCriticalReceivingChancePercent | hits |
| ElementFireIncreased | hits |
| ElementFireDecreased | hits |
| ElementAllIncreased | hits |
| ElementAllDecreased | hits |
| IncreaseDamageIncreasingPropability | hits |
| IncreaseDamageDecreasingPropability | hits |
| IncreaseDamageFireIncreased | hits |
| IncreaseDamageFireDecreased | hits |
| DefenceAllIncreased | hits |
| DefenceAllDecreased | hits |
| DefenceMeleeIncreased | hits |
| DefenceMeleeDecreased | hits |
| DefenceRangedIncreased | hits |
| DefenceRangedDecreased | hits |
| DefenceMagicalIncreased | hits |
| DefenceMagicalDecreased | hits |
| DefenceDefenceLevelIncreased | hits |
| DefenceDefenceLevelDecreased | hits |
| DodgeAndDefencePercentDodgeIncreased | hits |
| DodgeAndDefencePercentDodgeDecreased | hits |
| DodgeAndDefencePercentDodgingMeleeIncreased | hits |
| DodgeAndDefencePercentDodgingMeleeDecreased | hits |
| DodgeAndDefencePercentDodgingRangedIncreased | hits |
| DodgeAndDefencePercentDodgingRangedDecreased | hits |
| DodgeAndDefencePercentDefenceIncreased | hits |
| DodgeAndDefencePercentDefenceReduced | hits |
| DamageTakenChanceAllIncreased | hits |
| DamageTakenChanceAllDecreased | hits |
| DamageTakenChanceMeleeIncreased | hits |
| DamageTakenChanceMeleeDecreased | hits |
| DamageTakenChanceRangedIncreased | hits |
| DamageTakenChanceRangedDecreased | hits |
| DamageTakenChanceMagicalIncreased | hits |
| DamageTakenChanceMagicalDecreased | hits |
| AbsorptionAllAttackIncreased | hits |
| AbsorptionAllAttackDecreased | hits |
| AbsorptionMeleeAttackIncreased | hits |
| AbsorptionMeleeAttacklDecreased | hits |
| AbsorptionRangedAttackIncreased | hits |
| AbsorptionRangedAttackDecreased | hits |
| AbsorptionMagicalAttackIncreased | hits |
| AbsorptionMagicalAttacksDecreased | hits |
| ElementResistanceAllIncreased | hits |
| ElementResistanceAllDecreased | hits |
| ElementResistanceFireIncreased | hits |
| ElementResistanceFireDecreased | hits |
| ElementResistanceWaterIncreased | hits |
| ElementResistanceWaterDecreased | hits |
| ElementResistanceLightIncreased | hits |
| ElementResistanceLightDecreased | hits |
| ElementResistanceDarkIncreased | hits |
| ElementResistanceDarkDecreased | hits |
| EnemyElementResistanceAllIncreased | hits |
| EnemyElementResistanceAllDecreased | hits |
| EnemyElementResistanceFireIncreased | hits |
| EnemyElementResistanceFireDecreased | hits |
| EnemyElementResistanceWaterIncreased | hits |
| EnemyElementResistanceWaterDecreased | hits |
| EnemyElementResistanceLightIncreased | hits |
| EnemyElementResistanceLightDecreased | hits |
| EnemyElementResistanceDarkIncreased | hits |
| EnemyElementResistanceDarkDecreased | hits |
| DamageDamageIncreased | hits |
| DamageDamageDecreased | hits |
| DamageMeleeIncreased | hits |
| DamageMeleeDecreased | hits |
| DamageRangedIncreased | hits |
| DamageRangedDecreased | hits |
| DamageMagicalIncreased | hits |
| DamageMagicalDecreased | hits |
| GuarantedDodgeRangedAttackAttackHitChance | hits |
| GuarantedDodgeRangedAttackAttackHitChanceNegated | hits |
| GuarantedDodgeRangedAttackAlwaysDodgePropability | hits |
| GuarantedDodgeRangedAttackAlwaysDodgePropabilityNegated | hits |
| GuarantedDodgeRangedAttackNoPenalty | hits |
| MoraleMoraleIncreased | hits |
| MoraleMoraleDecreased | hits |
| MoraleSkillCooldownIncreased | cooldown |
| MoraleSkillCooldownDecreased | cooldown |
| MoraleIgnoreEnemyMorale | hits |
| CastingEffectDurationIncreased | cast time |
| CastingManaForSkillsIncreased | MP cost |
| CastingManaForSkillsDecreased | MP cost |
| MoveMovementImpossible | speed |
| MoveMoveSpeedIncreased | speed |
| MoveMoveSpeedDecreased | speed |
| MoveMovementSpeedIncreased | speed |
| MoveMovementSpeedDecreased | speed |
| SpecialisationBuffResistanceIncreaseDamageAgainst | hits |
| SpecialisationBuffResistanceReduceDamageAgainst | hits |
| SpecialisationBuffResistanceIncreaseCriticalAgainst | hits |
| SpecialisationBuffResistanceReduceCriticalAgainst | hits |
| SpecialDamageAndExplosionsExplosionCauses | hits |
| SpecialDamageAndExplosionsSurroundingDamage | hits |
| CalculatingLevelMeleeDefenceIncreased | hits |
| CalculatingLevelMeleeDefenceReduced | hits |
| CalculatingLevelRangedDefenceIncreased | hits |
| CalculatingLevelRangedDefenceReduced | hits |
| CalculatingLevelMagicDefenceIncreased | hits |
| CalculatingLevelMagicDefenceReduced | hits |
| MultAttackAllAttackIncreased | hits |
| MultAttackAllAttackDecreased | hits |
| MultAttackMeleeAttackIncreased | hits |
| MultAttackMeleeAttackDecreased | hits |
| MultAttackRangedAttackIncreased | hits |
| MultAttackRangedAttackDecreased | hits |
| MultAttackMagicalAttackIncreased | hits |
| MultAttackMagicalAttackDecreased | hits |
| MultDefenceAllDefenceIncreased | hits |
| MultDefenceAllDefenceDecreased | hits |
| MultDefenceMeleeDefenceIncreased | hits |
| MultDefenceMeleeDefenceDecreased | hits |
| MultDefenceRangedDefenceIncreased | hits |
| MultDefenceRangedDefenceDecreased | hits |
| MultDefenceMagicalDefenceIncreased | hits |
| MultDefenceMagicalDefenceDecreased | hits |
| TimeCircleSkillsDisableHpConsumption | hits |
| TimeCircleSkillsDisableMpConsumption | MP cost |
| RecoveryAndDamagePercentDecreaseSelfHp | hits |
| CountFinalCriticalDamageIncreased | hits |
| CountCriticalDamageReduced | hits |
| CountCriticalDamageTakenIncreased | hits |
| CountCriticalDamageTakenReduced | hits |
| NoDefeatAndNoDamageDecreaseHpNoDeath | hits |
| NoDefeatAndNoDamageDecreaseHpNoKill | hits |
| NoDefeatAndNoDamageTransferAttackPower | hits |
| SpecialActionsHide | hits |
| LightAndShadowAdditionalDamageWhenHidden | hits |
| ItemAttackIncreased | hits |
| ItemDefenceIncreased | hits |
| HugeSnowmanHighLevelDragonDamageIncreased | hits |
| LordHatusDamageCap | hits |
| LordHatusNamedEffectCriticalChance | hits |
| LordCalvinasSummonDragonChance | hits |
| LordCalvinasSummonFireDragonChance | hits |
| LordCalvinasSummonIceDragonChance | hits |
| LordCalvinasSummonMoonlightDragonChance | hits |
| SeSpecialistSummonLightDragonChance | hits |
| FourthGlacernonFamilyRaidInvisibleEvenWhenAttacked | hits |
| SummonedMonsterAttackNoHpMpConsumption | hits, MP cost |
| HideBarrelSkillNoHpConsumption | hits |
| HideBarrelSkillDamageByDistanceIncreased | hits |
| TauntSkillReflectsMaximumDamageFrom | hits |
| TauntSkillReflectsMaximumDamageFromNegated | hits |
| DamageConvertingSkillAdditionalDamageCombo | hits |
| DamageConvertingSkillReflectMaximumReceivedDamage | hits |
| FalconSkillHide | hits |
| AbsorptionAndPowerSkillDamageIncreasedSkill | hits |
| AbsorptionAndPowerSkillDamageDecreasedSkill | hits |
| AbsorptionAndPowerSkillCriticalIncreasedSkill | hits |
| AbsorptionAndPowerSkillCriticalDecreasedSkill | hits |
| LeonaPassiveSkillIncreaseDamageAgainst | hits |
| LeonaPassiveSkillDefenceIncreasedInPvp | hits |
| LeonaPassiveSkillDefenceDecreasedInPvp | hits |
| LeonaPassiveSkillAttackIncreasedInPvp | hits |
| LeonaPassiveSkillAttackDecreasedInPvp | hits |
| FearSkillAttackRangedIncreased | range |
| FearSkillAttackRangedDecreased | range |
| JumpBackPushMeleeDurationIncreased | cast time |
| JumpBackPushRangedDurationIncreased | cast time |
| JumpBackPushMagicalDurationIncreased | cast time |
| TeamArenaBuffSecondBasicAttackChance | hits |
| AbsorbedSpiritResistForcedMovement | hits |
| AbsorbedSpiritMagicCooldownIncreased | cooldown |
| AbsorbedSpiritMagicCooldownDecreased | cooldown |
| StealBuffIgnoreDefenceChance | hits |
| StealBuffReduceCriticalReceivedChance | hits |
| StealBuffChanceSummonOnyxDragon | hits |
| IncreaseDamageVsAngelPlayers | hits |
| IncreaseDamageVsDemonPlayers | hits |
| IncreaseDamageVsHigherLevelMonster | hits |
| DecreaseDamageVsHigherLevelMonster | hits |
| IncreaseDamageVsHidden | hits |
| IncreaseDamageFromHidden | hits |
| DecreaseDamageFromHidden | hits |
| FireAttackDamageIncreasedChance | hits |
| FireAttackDamageReducedChance | hits |
| IncreaseDamageVsSealed | hits |
| IncreaseDamageVsSealedAndGlacernonMonsters | hits |
| ElementPercentageIncreaseFireElement | hits |
| ElementPercentageDecreaseFireElement | hits |
| ElementPercentageIncreaseAllElements | hits |
| ElementPercentageDecreaseAllElements | hits |
| ElementResistancePercentageIncreaseAllElementsRes | hits |
| ElementResistancePercentageDecreaseAllElementsRes | hits |
| ElementResistancePercentageIncreaseFireRes | hits |
| ElementResistancePercentageDecreaseFireRes | hits |
| ElementResistancePercentageIncreaseWaterRes | hits |
| ElementResistancePercentageDecreaseWaterRes | hits |
| ElementResistancePercentageIncreaseLightRes | hits |
| ElementResistancePercentageDecreaseLightRes | hits |
| ElementResistancePercentageIncreaseDarkRes | hits |
| ElementResistancePercentageDecreaseDarkRes | hits |
| IncreaseFairyElement | hits |
| DecreaseFairyElement | hits |
| IncreaseFairyElementOnAttack | hits |
| DecreaseFairyElementOnAttack | hits |
| IncreaseDamageToMonsters | hits |
| DecreaseDamageToMonsters | hits |
| AllElementalDamageIncreasedChance | hits |
| AllElementalDamageReducedChance | hits |
| FireDamageIncreasedChance | hits |
| FireDamageReducedChance | hits |
| WaterDamageIncreasedChance | hits |
| WaterDamageReducedChance | hits |
| LightDamageIncreasedChance | hits |
| LightDamageReducedChance | hits |
| ShadowDamageIncreasedChance | hits |
| ShadowDamageReducedChance | hits |
| IncreaseDamageToLowLevelPlant | hits |
| DecreaseDamageToLowLevelPlant | hits |
| IncreaseDamageToLowLevelAnimal | hits |
| DecreaseDamageToLowLevelAnimal | hits |
| IncreaseDamageToLowLevelMonster | hits |
| DecreaseDamageToLowLevelMonster | hits |
| IncreaseDamageToKovolt | hits |
| DecreaseDamageToKovolt | hits |
| IncreaseDamageToCatsie | hits |
| DecreaseDamageToCatsie | hits |
| IncreaseDamageToLowLevelSpirit | hits |
| DecreaseDamageToLowLevelSpirit | hits |
| IncreaseDamageToAngel | hits |
| DecreaseDamageToAngel | hits |
| IncreaseDamageToDemon | hits |
| DecreaseDamageToDemon | hits |
| IncreaseDamageToLowLevelUndead | hits |
| DecreaseDamageToLowLevelUndead | hits |
| IncreaseDamageToSealed | hits |
| IncreaseDodge | hits |
| DecreaseDodge | hits |
| IncreaseHitRate | hits |
| DecreaseHitRate | hits |
| IncreaseAllAttack | hits |
| DecreaseAllAttack | hits |
| IncreaseMeleeAttack | hits |
| DecreaseMeleeAttack | hits |
| IncreaseRangedAttack | hits |
| DecreaseRangedAttack | hits |
| IncreaseMagicAttack | hits |
| DecreaseMagicAttack | hits |
| DodgeIncreasedPercent | hits |
| HitRateIncreasedPercent | hits |
| IncreaseAttackByMagicRes | hits |
| LionLoaDamageChance | hits |
| EagleLoaDamageChance | hits |
| SnakeLoaDamageChance | hits |
| BearLoaDamageChance | hits |
| FireDamageTakenIncreasedChance | hits |
| FireDamageTakenReducedChance | hits |
| WaterDamageTakenIncreasedChance | hits |
| WaterDamageTakenReducedChance | hits |
| LightDamageTakenIncreasedChance | hits |
| LightDamageTakenReducedChance | hits |
| ShadowDamageTakenIncreasedChance | hits |
| ShadowDamageTakenReducedChance | hits |
| FuelPointsSpentForDamageNegated | hits |
| AttackInSealedVesselsAndGlacernon | hits |
| AttackReducedInSealedVesselsAndGlacernon | hits |
| PvpDodgeIncreased | hits |
| PvpDodgeReduced | hits |
| HeroSummonAndSyncHeroSummonChanceOnAttackSkill | hits |
| DamageIncreasedOnLowHpTarget | hits |
