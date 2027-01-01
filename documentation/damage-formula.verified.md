# Damage formula

Generated from the code by `DamageFormulaPageTests`. The steps run from top to bottom, each on what the one
before it left. `skill.` marks what the skill brings; the rest are stats of either fighter. A hit that a step
makes miss stops there. What happens to the damage afterwards (marks, PvP, caps, shields) is in `HitQueue`.

## A player's hit

| | Step | What it does | Reads |
|---|---|---|---|
| 1 | SkillOwnEffects | Adds what the skill carries for its own hit to the attacker's stats. | Level, Class, IsPlayer, Buffs, ElementBoosts, IsMonster, SkillBonuses, skill.SkillVnum, skill.Element, skill.BCards, skill.ChargeBCards |
| 2 | PvpShells | Between players, applies both shells to the attack, defence, dodge and resistances. | Defence, DistanceDefence, MagicDefence, DefenceDodge, DistanceDefenceDodge, FireResistance, WaterResistance, LightResistance, DarkResistance, EnemyFireResistance, EnemyWaterResistance, EnemyLightResistance, EnemyDarkResistance, GuaranteedHitChance, PvpDodgePercent, ArmourDefence, ArmourDistanceDefence, ArmourMagicDefence, IsPlayer, ChanceDamage, PvpShell |
| 3 | WeaponAndDefence | Picks the attack (melee, ranged or magic) and the defence it meets from the skill's type. | Class, MinHit, MaxHit, HitRate, CriticalChance, CriticalRate, MeleeUpgrade, MinDistance, MaxDistance, DistanceRate, DistanceCriticalChance, DistanceCriticalRate, RangedUpgrade, Defence, DistanceDefence, MagicDefence, DefenceDodge, DistanceDefenceDodge, WeaponMinHit, WeaponMaxHit, WeaponMinDistance, WeaponMaxDistance, ArmourDefence, ArmourDistanceDefence, ArmourMagicDefence, IsPlayer, MinMagic, MaxMagic, skill.Type, skill.UsesSecondaryWeapon |
| 4 | PvpShellDodge | Between players, the armour shell's chance to dodge. It works on magic too. | IsPlayer, PvpShell |
| 5 | IgnoredDefence | Takes the ignored percentage off the defence. | DefenceIgnoredChance, skill.DefenceIgnoredPercent |
| 6 | Dodge | Melee and ranged skills can miss, and always do when the attacker cannot hit: the attacker's guaranteed hit rolls first, then the target's guaranteed dodge, then hit rate against dodge, and against a monster one level against the other. | Level, GuaranteedHitChance, GuaranteedDodgeChance, CannotDodge, PhysicalAttacksMiss, IsMonster, skill.Type |
| 7 | CriticalRoll | Rolls whether the hit is critical and how much it adds. Magic never is. | CriticalDamageReceived, CriticalReceivedChance, RaceCritical, Race, RaceType, CriticalChanceOverride, CriticalReceivedChanceOverride, CriticalDamageReceivedChance, CriticalFromSkills, skill.SkillVnum |
| 8 | PlayerAttackRoll | Rolls the weapon and the rest of the attack apart. A critical hit rolls the upper half of the weapon's range. |  |
| 9 | WeaponUpgradeLead | Whichever side is ahead on upgrades gets the bonus: the attacker's weapon or the target's armour, not the rest of its defence. | DefenceUpgrade |
| 10 | AttackBonuses | Adds the weapon, a flat 15, the skill's own attack and the attack against the target's race. | RaceAttack, SkillAttack, Race, RaceType |
| 11 | AttackPercent | Raises or lowers the whole attack by the attacker's percentages for its kind, in one sum. | AttackPercent |
| 12 | AttackSurge | Raises the attack by each percentage whose chance rolls. | AttackPowerChance |
| 13 | SkillAttackPercent | Raises the attack by its place in the combo and by what the caster's bar paid for. | skill.AttackPercent |
| 14 | AttackBecomesDamage | The damage starts as the attack. What changes the attack later on only reaches the elemental share. |  |
| 15 | LowUpgradeAttacks | Weakens or raises the attack by the target's percentages against weapons of a low upgrade, before its defence. The elemental share keeps the full attack. | DefenceUpgrade, LowUpgradeAttack |
| 16 | DefenceTakenOff | Takes the defence off the damage. |  |
| 17 | Distance | A ranged hit at close range keeps 70%, then the percentage per cell of distance applies. | NoCloseRangePenalty, TargetDistance, DamagePerCellPercent |
| 18 | FairySurge | Adds the points whose chance rolls to the worn fairy's element, for this hit. | ElementRate, FairyElementChance |
| 19 | ElementShare | Works out the elemental share from the attack, so the target's defence and level never cut it. | Element, ElementRate, ElementRateSp, FireResistance, WaterResistance, LightResistance, DarkResistance, EnemyFireResistance, EnemyWaterResistance, EnemyLightResistance, EnemyDarkResistance, FireResistancePercent, WaterResistancePercent, LightResistancePercent, DarkResistancePercent, IsPlayer, IsTransformed, ElementPercent, ElementalAttack, ElementNullified, IsMonster, IsNpc, skill.Element |
| 20 | ElementTakenPercent | Changes the elemental share by the target's percentages of elemental damage taken whose chance rolls, in one sum. | ElementalDamageTaken |
| 21 | CriticalBonus | Adds the critical bonus. The elemental share is not part of it. |  |
| 22 | PhysicalDamageTaken | Changes the physical part of the hit by the target's percentage of damage taken. The critical bonus, the levels and the elemental share are not part of it. | PhysicalDamageTakenPercent |
| 23 | LevelDifference | Adds the attacker's level and morale and takes off the target's. | Level, Morale, IgnoresEnemyMorale |
| 24 | ElementAdded | Adds the elemental share to whatever is left of the damage. |  |
| 25 | DamageDealtPercent | Adds every percentage that always applies, in one sum: all hits, bosses, monsters, Sealed Vessels, races and targets low on HP. | Race, RaceType, IsMapBoss, RaceDamage, MapBossDamagePercent, IsSealedVesselMonster, SealedVesselDamagePercent, IsMonster, MonsterDamagePercent, DamageDealtPercent, MonsterDamageTakenReducedPercent, HpPercent, LowHpTargetDamage |
| 26 | DamageDealtChances | Adds the attacker's percentages whose chance rolls, in one sum. | Level, ChanceDamage, IsMonster |
| 27 | DamageTakenPercent | Adds the target's percentages of damage taken, sure ones and rolled ones, in one sum. | ChanceDamageTaken, DamageTakenPercent |
| 28 | FinalCriticalPercent | On a critical hit, adds what both sides change in its final damage. | FinalCriticalDamagePercent, FinalCriticalDamageTakenPercent |
| 29 | WeakestBlow | A landed blow under 5 does 1 to 5 instead. |  |
| 30 | OnyxDragonCall | Rolls whether an Onyx Dragon strikes again. | OnyxDragonChance |
| 31 | MonsterLevelProtection | A monster takes the flat amount its level gives off the blows of players, pets, partners and allied NPCs, which still do 1 at least. | Level, IsPlayer, IsMonster, IsNpc, IsMate |
| 32 | HiddenAttackerPercent | Changes the damage of an attack made from hiding by what the target has against it, down to 1. | HiddenAttackerDamageTakenPercent, skill.FromHiding |
| 33 | PinpointPercent | Raises a pinpoint attack on a target with pierced armour. | Buffs, skill.BCards |
| 34 | ComboPercent | Raises a follow-up skill's damage by what the target takes more from combos. | ComboDamageTakenPercent, skill.IsFollowUp |
| 35 | FlatDamage | Adds the damage nothing scales: ambush, stored damage, hidden targets and the cards the target bears. | Buffs, IsHidden, HiddenTargetDamage, skill.BCards, skill.AmbushDamage, skill.StoredDamage |

## A monster's, NPC's or NosMate's hit

| | Step | What it does | Reads |
|---|---|---|---|
| 1 | SkillOwnEffects | Adds what the skill carries for its own hit to the attacker's stats. | Level, Class, IsPlayer, Buffs, ElementBoosts, IsMonster, SkillBonuses, skill.SkillVnum, skill.Element, skill.BCards, skill.ChargeBCards |
| 2 | WeaponAndDefence | Picks the attack (melee, ranged or magic) and the defence it meets from the skill's type. | Class, MinHit, MaxHit, HitRate, CriticalChance, CriticalRate, MeleeUpgrade, MinDistance, MaxDistance, DistanceRate, DistanceCriticalChance, DistanceCriticalRate, RangedUpgrade, Defence, DistanceDefence, MagicDefence, DefenceDodge, DistanceDefenceDodge, WeaponMinHit, WeaponMaxHit, WeaponMinDistance, WeaponMaxDistance, ArmourDefence, ArmourDistanceDefence, ArmourMagicDefence, IsPlayer, MinMagic, MaxMagic, skill.Type, skill.UsesSecondaryWeapon |
| 3 | IgnoredDefence | Takes the ignored percentage off the defence. | DefenceIgnoredChance, skill.DefenceIgnoredPercent |
| 4 | MonsterMiss | Melee and ranged skills can miss, and always do when the attacker cannot hit: the attacker's guaranteed hit rolls first, then the target's guaranteed dodge, then hit rate against dodge and one level against the other. | Level, GuaranteedHitChance, GuaranteedDodgeChance, CannotDodge, PhysicalAttacksMiss, skill.Type |
| 5 | CriticalRoll | Rolls whether the hit is critical and how much it adds. Magic never is. | CriticalDamageReceived, CriticalReceivedChance, RaceCritical, Race, RaceType, CriticalChanceOverride, CriticalReceivedChanceOverride, CriticalDamageReceivedChance, CriticalFromSkills, skill.SkillVnum |
| 6 | MonsterAttackRoll | Rolls the attack and adds the skill's own attack. A monster's skill of another kind than its basic attack uses 30% of the roll, and a pet's or partner's critical hit rolls the upper half. | SkillAttack, OwnAttackKind, IsMate |
| 7 | AttackPercent | Raises or lowers the whole attack by the attacker's percentages for its kind, in one sum. | AttackPercent |
| 8 | AttackSurge | Raises the attack by each percentage whose chance rolls. | AttackPowerChance |
| 9 | AttackLevelDifference | Adds the attacker's level and morale to its attack and takes off the target's, so the elemental share follows them too. | Level, Morale, IgnoresEnemyMorale |
| 10 | MonsterUpgradeLead | Whichever side is ahead on upgrades gets the bonus: the monster's attack or the target's armour, not the rest of its defence. | DefenceUpgrade |
| 11 | AttackBecomesDamage | The damage starts as the attack. What changes the attack later on only reaches the elemental share. |  |
| 12 | LowUpgradeAttacks | Weakens or raises the attack by the target's percentages against weapons of a low upgrade, before its defence. The elemental share keeps the full attack. | DefenceUpgrade, LowUpgradeAttack |
| 13 | DefenceTakenOff | Takes the defence off the damage. |  |
| 14 | Distance | A ranged hit at close range keeps 70%, then the percentage per cell of distance applies. | NoCloseRangePenalty, TargetDistance, DamagePerCellPercent |
| 15 | ElementShare | Works out the elemental share from the attack, so the target's defence and level never cut it. | Element, ElementRate, ElementRateSp, FireResistance, WaterResistance, LightResistance, DarkResistance, EnemyFireResistance, EnemyWaterResistance, EnemyLightResistance, EnemyDarkResistance, FireResistancePercent, WaterResistancePercent, LightResistancePercent, DarkResistancePercent, IsPlayer, IsTransformed, ElementPercent, ElementalAttack, ElementNullified, IsMonster, IsNpc, skill.Element |
| 16 | CriticalBonus | Adds the critical bonus. The elemental share is not part of it. |  |
| 17 | PhysicalDamageTaken | Changes the physical part of the hit by the target's percentage of damage taken. The critical bonus, the levels and the elemental share are not part of it. | PhysicalDamageTakenPercent |
| 18 | WeakestBlowUnderElement | A blow whose own damage is under 5 does 1 to 5 before its elemental share is added. |  |
| 19 | ElementTakenPercent | Changes the elemental share by the target's percentages of elemental damage taken whose chance rolls, in one sum. | ElementalDamageTaken |
| 20 | ElementAdded | Adds the elemental share to whatever is left of the damage. |  |
| 21 | DamageDealtPercent | Adds every percentage that always applies, in one sum: all hits, bosses, monsters, Sealed Vessels, races and targets low on HP. | Race, RaceType, IsMapBoss, RaceDamage, MapBossDamagePercent, IsSealedVesselMonster, SealedVesselDamagePercent, IsMonster, MonsterDamagePercent, DamageDealtPercent, MonsterDamageTakenReducedPercent, HpPercent, LowHpTargetDamage |
| 22 | DamageDealtChances | Adds the attacker's percentages whose chance rolls, in one sum. | Level, ChanceDamage, IsMonster |
| 23 | MonsterLevelDamage | Against a player, and by a monster against anyone, adds the flat amount the attacker's level gives, critical or not. What the target takes less applies to it too. | Level, IsPlayer, IsMonster, IsNpc, IsMate |
| 24 | DamageTakenPercent | Adds the target's percentages of damage taken, sure ones and rolled ones, in one sum. | ChanceDamageTaken, DamageTakenPercent |
| 25 | FinalCriticalPercent | On a critical hit, adds what both sides change in its final damage. | FinalCriticalDamagePercent, FinalCriticalDamageTakenPercent |
| 26 | WeakestBlow | A landed blow under 5 does 1 to 5 instead. |  |
| 27 | MonsterLevelProtection | A monster takes the flat amount its level gives off the blows of players, pets, partners and allied NPCs, which still do 1 at least. | Level, IsPlayer, IsMonster, IsNpc, IsMate |
| 28 | HiddenAttackerPercent | Changes the damage of an attack made from hiding by what the target has against it, down to 1. | HiddenAttackerDamageTakenPercent, skill.FromHiding |
| 29 | PinpointPercent | Raises a pinpoint attack on a target with pierced armour. | Buffs, skill.BCards |
| 30 | ComboPercent | Raises a follow-up skill's damage by what the target takes more from combos. | ComboDamageTakenPercent, skill.IsFollowUp |
| 31 | FlatDamage | Adds the damage nothing scales: ambush, stored damage, hidden targets and the cards the target bears. | Buffs, IsHidden, HiddenTargetDamage, skill.BCards, skill.AmbushDamage, skill.StoredDamage |

## Which step a card effect joins

| Stat | Steps | Card effects |
|---|---|---|
| Morale | LevelDifference, AttackLevelDifference | MoraleMoraleIncreased, MoraleMoraleDecreased |
| MinHit, MaxHit | WeaponAndDefence | AttackPowerAllAttacksIncreased, AttackPowerAllAttacksDecreased, AttackPowerMeleeAttacksIncreased, AttackPowerMeleeAttacksDecreased, MultAttackAllAttackIncreased, MultAttackAllAttackDecreased, MultAttackMeleeAttackIncreased, MultAttackMeleeAttackDecreased, IncreaseAttackByMagicRes |
| HitRate | WeaponAndDefence | TargetAllHitRateIncreased, TargetAllHitRateDecreased, TargetMeleeHitRateIncreased, TargetMeleeHitRateDecreased, IncreaseHitRate, DecreaseHitRate, HitRateIncreasedPercent |
| CriticalChance, DistanceCriticalChance | WeaponAndDefence | CriticalInflictingIncreased, CriticalInflictingReduced, FrozenDebuffCriticalChanceByHeatPoints, ArmourPiercingCriticalChanceWhileActive, ArmourPiercingCriticalChanceWhileActiveReduced |
| CriticalRate, DistanceCriticalRate | WeaponAndDefence | CriticalDamageIncreased, CriticalDamageIncreasedInflictingReduced, ArmourPiercingCriticalDamageWhileActive, ArmourPiercingCriticalDamageWhileActiveReduced |
| MeleeUpgrade, RangedUpgrade | WeaponAndDefence | AttackPowerAttackLevelIncreased, AttackPowerAttackLevelDecreased |
| MinDistance, MaxDistance | WeaponAndDefence | AttackPowerAllAttacksIncreased, AttackPowerAllAttacksDecreased, AttackPowerRangedAttacksIncreased, AttackPowerRangedAttacksDecreased, MultAttackAllAttackIncreased, MultAttackAllAttackDecreased, MultAttackRangedAttackIncreased, MultAttackRangedAttackDecreased, IncreaseAttackByMagicRes |
| DistanceRate | WeaponAndDefence | TargetAllHitRateIncreased, TargetAllHitRateDecreased, TargetRangedHitRateIncreased, TargetRangedHitRateDecreased, IncreaseHitRate, DecreaseHitRate, HitRateIncreasedPercent |
| ElementRate | FairySurge, ElementShare | GuarantedDodgeRangedAttackFairyDamagePerDebuff, AbsorbedSpiritFairyElementWhenActive, IncreaseFairyElement, DecreaseFairyElement |
| Defence | PvpShells, WeaponAndDefence | SpecialDefenceAllDefenceNullified, SpecialDefenceMeleeDefenceNullified, DefenceAllIncreased, DefenceAllDecreased, DefenceMeleeIncreased, DefenceMeleeDecreased, DodgeAndDefencePercentDefenceIncreased, DodgeAndDefencePercentDefenceReduced, CalculatingLevelMeleeDefenceIncreased, CalculatingLevelMeleeDefenceReduced, MultDefenceAllDefenceIncreased, MultDefenceAllDefenceDecreased, MultDefenceMeleeDefenceIncreased, MultDefenceMeleeDefenceDecreased, ItemDefenceIncreased, AttackAndDefencePerDebuff, HeroSummonAndSyncDefenceWithDimensionalSynchronisation |
| DistanceDefence | PvpShells, WeaponAndDefence | SpecialDefenceAllDefenceNullified, SpecialDefenceRangedDefenceNullified, DefenceAllIncreased, DefenceAllDecreased, DefenceRangedIncreased, DefenceRangedDecreased, DodgeAndDefencePercentDefenceIncreased, DodgeAndDefencePercentDefenceReduced, CalculatingLevelRangedDefenceIncreased, CalculatingLevelRangedDefenceReduced, MultDefenceAllDefenceIncreased, MultDefenceAllDefenceDecreased, MultDefenceRangedDefenceIncreased, MultDefenceRangedDefenceDecreased, ItemDefenceIncreased, AttackAndDefencePerDebuff, HeroSummonAndSyncDefenceWithDimensionalSynchronisation |
| MagicDefence | PvpShells, WeaponAndDefence | SpecialDefenceAllDefenceNullified, SpecialDefenceMagicDefenceNullified, DefenceAllIncreased, DefenceAllDecreased, DefenceMagicalIncreased, DefenceMagicalDecreased, DodgeAndDefencePercentDefenceIncreased, DodgeAndDefencePercentDefenceReduced, CalculatingLevelMagicDefenceIncreased, CalculatingLevelMagicDefenceReduced, MultDefenceAllDefenceIncreased, MultDefenceAllDefenceDecreased, MultDefenceMagicalDefenceIncreased, MultDefenceMagicalDefenceDecreased, ItemDefenceIncreased, AttackAndDefencePerDebuff, HeroSummonAndSyncDefenceWithDimensionalSynchronisation |
| DefenceDodge | PvpShells, WeaponAndDefence | DodgeAndDefencePercentDodgeIncreased, DodgeAndDefencePercentDodgeDecreased, DodgeAndDefencePercentDodgingMeleeIncreased, DodgeAndDefencePercentDodgingMeleeDecreased, IncreaseDodge, DecreaseDodge, DodgeIncreasedPercent |
| DistanceDefenceDodge | PvpShells, WeaponAndDefence | DodgeAndDefencePercentDodgeIncreased, DodgeAndDefencePercentDodgeDecreased, DodgeAndDefencePercentDodgingRangedIncreased, DodgeAndDefencePercentDodgingRangedDecreased, IncreaseDodge, DecreaseDodge, DodgeIncreasedPercent |
| DefenceUpgrade | WeaponUpgradeLead, LowUpgradeAttacks, MonsterUpgradeLead | DefenceDefenceLevelIncreased, DefenceDefenceLevelDecreased |
| FireResistance | PvpShells, ElementShare | ElementResistanceAllIncreased, ElementResistanceAllDecreased, ElementResistanceFireIncreased, ElementResistanceFireDecreased, AllResistancesWhileBuffActive |
| WaterResistance | PvpShells, ElementShare | ElementResistanceAllIncreased, ElementResistanceAllDecreased, ElementResistanceWaterIncreased, ElementResistanceWaterDecreased, AllResistancesWhileBuffActive |
| LightResistance | PvpShells, ElementShare | ElementResistanceAllIncreased, ElementResistanceAllDecreased, ElementResistanceLightIncreased, ElementResistanceLightDecreased, AllResistancesWhileBuffActive |
| DarkResistance | PvpShells, ElementShare | ElementResistanceAllIncreased, ElementResistanceAllDecreased, ElementResistanceDarkIncreased, ElementResistanceDarkDecreased, AllResistancesWhileBuffActive |
| EnemyFireResistance | PvpShells, ElementShare | EnemyElementResistanceAllIncreased, EnemyElementResistanceAllDecreased, EnemyElementResistanceFireIncreased, EnemyElementResistanceFireDecreased |
| EnemyWaterResistance | PvpShells, ElementShare | EnemyElementResistanceAllIncreased, EnemyElementResistanceAllDecreased, EnemyElementResistanceWaterIncreased, EnemyElementResistanceWaterDecreased |
| EnemyLightResistance | PvpShells, ElementShare | EnemyElementResistanceAllIncreased, EnemyElementResistanceAllDecreased, EnemyElementResistanceLightIncreased, EnemyElementResistanceLightDecreased |
| EnemyDarkResistance | PvpShells, ElementShare | EnemyElementResistanceAllIncreased, EnemyElementResistanceAllDecreased, EnemyElementResistanceDarkIncreased, EnemyElementResistanceDarkDecreased |
| FireResistancePercent | ElementShare | ElementResistancePercentageIncreaseAllElementsRes, ElementResistancePercentageDecreaseAllElementsRes, ElementResistancePercentageIncreaseFireRes, ElementResistancePercentageDecreaseFireRes |
| WaterResistancePercent | ElementShare | ElementResistancePercentageIncreaseAllElementsRes, ElementResistancePercentageDecreaseAllElementsRes, ElementResistancePercentageIncreaseWaterRes, ElementResistancePercentageDecreaseWaterRes |
| LightResistancePercent | ElementShare | ElementResistancePercentageIncreaseAllElementsRes, ElementResistancePercentageDecreaseAllElementsRes, ElementResistancePercentageIncreaseLightRes, ElementResistancePercentageDecreaseLightRes |
| DarkResistancePercent | ElementShare | ElementResistancePercentageIncreaseAllElementsRes, ElementResistancePercentageDecreaseAllElementsRes, ElementResistancePercentageIncreaseDarkRes, ElementResistancePercentageDecreaseDarkRes |
| GuaranteedHitChance | PvpShells, Dodge, MonsterMiss | GuarantedDodgeRangedAttackAttackHitChance, GuarantedDodgeRangedAttackAttackHitChanceNegated |
| GuaranteedDodgeChance | Dodge, MonsterMiss | GuarantedDodgeRangedAttackAlwaysDodgePropability, GuarantedDodgeRangedAttackAlwaysDodgePropabilityNegated, IncreaseDodgeByMissingHp, DecreaseDodgeByMissingHp |
| CriticalDamageReceived | CriticalRoll | CriticalDamageFromCriticalIncreased, CriticalDamageFromCriticalDecreased |
| CriticalReceivedChance | CriticalRoll | CriticalReceivingIncreased, CriticalReceivingDecreased |
| PvpDodgePercent | PvpShells | PvpDodgeIncreased, PvpDodgeReduced |
| ChanceDamage | PvpShells, DamageDealtChances | CriticalDamageIncreasingPropability, CriticalDamageReducingPropability, IncreaseDamageDecreasingPropability, IncreaseDamageVsHigherLevelMonster, DecreaseDamageVsHigherLevelMonster, LionLoaDamageChance, EagleLoaDamageChance, SnakeLoaDamageChance, BearLoaDamageChance |
| ChanceDamageTaken | DamageTakenPercent | DamageTakenChanceAllIncreased, DamageTakenChanceAllDecreased, DamageTakenChanceMeleeIncreased, DamageTakenChanceMeleeDecreased, DamageTakenChanceRangedIncreased, DamageTakenChanceRangedDecreased, DamageTakenChanceMagicalIncreased, DamageTakenChanceMagicalDecreased, FireDamageTakenIncreasedChance, FireDamageTakenReducedChance, WaterDamageTakenIncreasedChance, WaterDamageTakenReducedChance, LightDamageTakenIncreasedChance, LightDamageTakenReducedChance, ShadowDamageTakenIncreasedChance, ShadowDamageTakenReducedChance |
| ElementalDamageTaken | ElementTakenPercent | FireAttackDamageIncreasedChance, FireAttackDamageReducedChance, AllElementalDamageIncreasedChance, AllElementalDamageReducedChance, FireDamageIncreasedChance, FireDamageReducedChance, WaterDamageIncreasedChance, WaterDamageReducedChance, LightDamageIncreasedChance, LightDamageReducedChance, ShadowDamageIncreasedChance, ShadowDamageReducedChance |
| LowUpgradeAttack | LowUpgradeAttacks | AbsorptionAllAttackIncreased, AbsorptionAllAttackDecreased, AbsorptionMeleeAttackIncreased, AbsorptionMeleeAttacklDecreased, AbsorptionRangedAttackIncreased, AbsorptionRangedAttackDecreased, AbsorptionMagicalAttackIncreased, AbsorptionMagicalAttacksDecreased |
| RaceAttack | AttackBonuses | SpecialisationBuffResistanceIncreaseDamageAgainst, SpecialisationBuffResistanceReduceDamageAgainst |
| RaceCritical | CriticalRoll | SpecialisationBuffResistanceIncreaseCriticalAgainst, SpecialisationBuffResistanceReduceCriticalAgainst |
| AttackPercent | AttackPercent | TeamArenaBuffLowHpAttackBonus, AttackAndDefencePerDebuff, IncreaseAllAttack, DecreaseAllAttack, IncreaseMeleeAttack, DecreaseMeleeAttack, IncreaseRangedAttack, DecreaseRangedAttack, IncreaseMagicAttack, DecreaseMagicAttack, HeatPointsAttackByHeatPoints, AttackForSpareBatteryTokens, HeroSummonAndSyncAttackWithDimensionalSynchronisation |
| RaceDamage | DamageDealtPercent | HugeSnowmanHighLevelDragonDamageIncreased, LeonaPassiveSkillIncreaseDamageAgainst, IncreaseDamageToLowLevelPlant, DecreaseDamageToLowLevelPlant, IncreaseDamageToLowLevelAnimal, DecreaseDamageToLowLevelAnimal, IncreaseDamageToLowLevelMonster, DecreaseDamageToLowLevelMonster, IncreaseDamageToKovolt, DecreaseDamageToKovolt, IncreaseDamageToCatsie, DecreaseDamageToCatsie, IncreaseDamageToLowLevelSpirit, DecreaseDamageToLowLevelSpirit, IncreaseDamageToAngel, DecreaseDamageToAngel, IncreaseDamageToDemon, DecreaseDamageToDemon, IncreaseDamageToLowLevelUndead, DecreaseDamageToLowLevelUndead |
| SealedVesselDamagePercent | DamageDealtPercent | IncreaseDamageVsSealed, IncreaseDamageVsSealedAndGlacernonMonsters, IncreaseDamageToSealed, AttackInSealedVesselsAndGlacernon, AttackReducedInSealedVesselsAndGlacernon |
| MinMagic, MaxMagic | WeaponAndDefence | AttackPowerAllAttacksIncreased, AttackPowerAllAttacksDecreased, AttackPowerMagicalAttacksIncreased, AttackPowerMagicalAttacksDecreased, MultAttackAllAttackIncreased, MultAttackAllAttackDecreased, MultAttackMagicalAttackIncreased, MultAttackMagicalAttackDecreased, IncreaseAttackByMagicRes |
| OnyxDragonChance | OnyxDragonCall | StealBuffChanceSummonOnyxDragon |
| FinalCriticalDamagePercent | FinalCriticalPercent | CountFinalCriticalDamageIncreased, CountCriticalDamageReduced |
| FinalCriticalDamageTakenPercent | FinalCriticalPercent | CountCriticalDamageTakenIncreased, CountCriticalDamageTakenReduced |
| IgnoresEnemyMorale | LevelDifference, AttackLevelDifference | MoraleIgnoreEnemyMorale |
| CannotDodge | Dodge, MonsterMiss | SpecialDefenceNoDefence |
| PhysicalAttacksMiss | Dodge, MonsterMiss | SpecialAttackFailIfMiss |
| ComboDamageTakenPercent | ComboPercent | DamageConvertingSkillAdditionalDamageCombo |
| NoCloseRangePenalty | Distance | GuarantedDodgeRangedAttackNoPenalty |
| DamagePerCellPercent | Distance | HideBarrelSkillDamageByDistanceIncreased |
| CriticalChanceOverride | CriticalRoll | SpecialCriticalAlwaysInflict, SpecialCriticalNeverInflict, SpecialCriticalInflictingChancePercent |
| CriticalReceivedChanceOverride | CriticalRoll | SpecialCriticalAlwaysReceives, SpecialCriticalNeverReceives, SpecialCriticalReceivingChancePercent |
| ElementPercent | ElementShare | ElementPercentageIncreaseFireElement, ElementPercentageDecreaseFireElement, ElementPercentageIncreaseWaterElement, ElementPercentageDecreaseWaterElement, ElementPercentageIncreaseLightElement, ElementPercentageDecreaseLightElement, ElementPercentageIncreaseShadowElement, ElementPercentageDecreaseShadowElement, ElementPercentageIncreaseAllElements, ElementPercentageDecreaseAllElements |
| ElementalAttack | ElementShare | ElementFireIncreased, ElementFireDecreased, ElementWaterIncreased, ElementWaterDecreased, ElementLightIncreased, ElementLightDecreased, ElementDarkIncreased, ElementDarkDecreased, ElementAllIncreased, ElementAllDecreased, IncreaseDamageFireIncreased, IncreaseDamageFireDecreased, IncreaseDamageWaterIncreased, IncreaseDamageWaterDecreased, IncreaseDamageLightIncreased, IncreaseDamageLightDecreased, IncreaseDamageDarkIncreased, IncreaseDamageDarkDecreased |
| ElementNullified | ElementShare | NoCharacteristicValueDarkElementNullified |
| ElementBoosts | SkillOwnEffects | ElementFireIncreased, ElementFireDecreased, ElementWaterIncreased, ElementWaterDecreased, ElementLightIncreased, ElementLightDecreased, ElementDarkIncreased, ElementDarkDecreased, ElementAllIncreased, ElementAllDecreased, IncreaseDamageFireIncreased, IncreaseDamageFireDecreased, IncreaseDamageWaterIncreased, IncreaseDamageWaterDecreased, IncreaseDamageLightIncreased, IncreaseDamageLightDecreased, IncreaseDamageDarkIncreased, IncreaseDamageDarkDecreased, NoCharacteristicValueDarkElementNullified, ElementPercentageIncreaseFireElement, ElementPercentageDecreaseFireElement, ElementPercentageIncreaseWaterElement, ElementPercentageDecreaseWaterElement, ElementPercentageIncreaseLightElement, ElementPercentageDecreaseLightElement, ElementPercentageIncreaseShadowElement, ElementPercentageDecreaseShadowElement, ElementPercentageIncreaseAllElements, ElementPercentageDecreaseAllElements |
| MonsterDamagePercent | DamageDealtPercent | TargetDamageToMonstersIncreased, DodgeAndDefencePercentAct8MonsterDamageIncreased, IncreaseDamageToMonsters, DecreaseDamageToMonsters, Act9MonsterDamageIncreased, Act10MonsterDamageIncreased |
| DamageDealtPercent | DamageDealtPercent | MultAttackDamageDealtIncreasedByMissingHp, ItemAttackIncreased, DamageReducedWhileBuffActive, FuelPointsSpentForDamageNegated |
| DamageTakenPercent | DamageTakenPercent | MultAttackDamageTakenReducedByMissingHp, MultDefenceDamageReducedPerDebuffStack, MultDefenceDamageIncreasedPerDebuffStack, TeamArenaBuffLowHpDamageReduction |
| PhysicalDamageTakenPercent | PhysicalDamageTaken | DamageDamageIncreased, DamageDamageDecreased, DamageMeleeIncreased, DamageMeleeDecreased, DamageRangedIncreased, DamageRangedDecreased, DamageMagicalIncreased, DamageMagicalDecreased |
| MonsterDamageTakenReducedPercent | DamageDealtPercent | DodgeAndDefencePercentAct8MonsterDamageTakenReduced, Act9MonsterDamageTakenReduced, Act10MonsterDamageTakenReduced |
| DefenceIgnoredChance | IgnoredDefence | StealBuffIgnoreDefenceChance |
| CriticalDamageReceivedChance | CriticalRoll | StealBuffReduceCriticalReceivedChance |
| IsHidden | FlatDamage | SpecialActionsHide, FourthGlacernonFamilyRaidInvisibleEvenWhenAttacked, FalconSkillHide |
| HiddenTargetDamage | FlatDamage | IncreaseDamageVsHidden |
| HiddenAttackerDamageTakenPercent | HiddenAttackerPercent | IncreaseDamageFromHidden, DecreaseDamageFromHidden |
| SkillBonuses | SkillOwnEffects | AbsorptionAndPowerSkillDamageIncreasedSkill, AbsorptionAndPowerSkillDamageDecreasedSkill, AbsorptionAndPowerSkillCriticalIncreasedSkill, AbsorptionAndPowerSkillCriticalDecreasedSkill |
| CriticalFromSkills | CriticalRoll | LordHatusNamedEffectCriticalChance |
| FairyElementChance | FairySurge | IncreaseFairyElementOnAttack, DecreaseFairyElementOnAttack |
| AttackPowerChance | AttackSurge | IncreaseDamageIncreasingPropability |
| LowHpTargetDamage | DamageDealtPercent | DamageIncreasedOnLowHpTarget |

## Card effects used outside the formula

| Stat | Card effects |
|---|---|
| PvpAttackPercent | LeonaPassiveSkillAttackIncreasedInPvp, LeonaPassiveSkillAttackDecreasedInPvp |
| PvpDefencePercent | LeonaPassiveSkillDefenceIncreasedInPvp, LeonaPassiveSkillDefenceDecreasedInPvp |
| AngelDamagePercent | IncreaseDamageVsAngelPlayers |
| DemonDamagePercent | IncreaseDamageVsDemonPlayers |
| ForcedMovementResistance | AbsorbedSpiritResistForcedMovement |
| SurroundingDamageChance, SurroundingDamageRadius | SpecialDamageAndExplosionsSurroundingDamage |
| ExplosionRadius, ExplosionDamage | SpecialDamageAndExplosionsExplosionCauses |
| AmbushDamage | LightAndShadowAdditionalDamageWhenHidden |
| MaxHpPercentPerHit | RecoveryAndDamagePercentDecreaseSelfHp |
| SecondBasicAttackChance, SecondBasicAttackPercent | TeamArenaBuffSecondBasicAttackChance |
| DragonStrikes | LordCalvinasSummonDragonChance, LordCalvinasSummonFireDragonChance, LordCalvinasSummonIceDragonChance, LordCalvinasSummonMoonlightDragonChance, SeSpecialistSummonLightDragonChance |
| HeroStrike | HeroSummonAndSyncHeroSummonChanceOnAttackSkill |
| CannotDie | NoDefeatAndNoDamageDecreaseHpNoDeath |
| KeepsHp | SummonedMonsterAttackNoHpMpConsumption, HideBarrelSkillNoHpConsumption, TauntSkillReflectsMaximumDamageFrom, TauntSkillReflectsMaximumDamageFromNegated, DamageConvertingSkillReflectMaximumReceivedDamage |
| HpLocked | TimeCircleSkillsDisableHpConsumption |
| AbsorbsBlows | NoDefeatAndNoDamageTransferAttackPower |
| CannotKill | NoDefeatAndNoDamageDecreaseHpNoKill |
| DamageCap | LordHatusDamageCap |

## Card effects that need a situation this page does not set up

A raid, PvP, a mage, a stack of hits, a summon at one's side or another effect to act on.

- TargetMagicalConcentrationIncreased
- TargetMagicalConcentrationDecreased
- BlockCriticalDamageReducedPerHit
- GuarantedDodgeRangedAttackNoPenaltyNegated
- MoraleLockMorale
- MoraleLockMoraleNegated
- MoraleIgnoreEnemyMoraleNegated
- CalculatingLevelCalculatedDefenceLevel
- BossMonstersSkillSunchaserAttackWhenSunWolfHealthy
- BearSpiritDamageAgainstMonsters
- RainbowBattleDamageAndSpeedBoost
- RainbowBattleDamageAndSpeedReduced
- IncreaseDamageToLODMonster
- DecreaseDamageToLODMonster
- IncreaseConcentration
- DecreaseConcentration
- IncreaseCritDamageWithCount
- NamedRaidAndHardcoreAttack
- AllHardcoreRaidsAttack
- AllHardcoreRaidsDefence
- GlacernonPvpAttackIncreased
- GlacernonPvpAttackReduced
- GlacernonPvpDamageIncreased
- GlacernonPvpDamageTakenReduced
- AttackPerStack
- HeroSummonAndSyncHeroSummonChanceIncreased
- HeroSummonAndSyncSummonedHeroAttackIncreased
- RaidAttackIncreased
