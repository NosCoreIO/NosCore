# monster.dat

```text
	AINFO	{ainfoDefType}	{DefenceUpgrade}
	ARMOR	{armorLvl}	{meleeDef}	{rangedDef}	{magicDef}	{dodge}
	ATTRIB	{Element}	{ElementRate}	{FireResistance}	{WaterResistance}	{LightResistance}	{DarkResistance}
	BASIC	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}
	CARD	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}
	EFF	{BasicSkill}	{EffectIdConstantly}	{EffectIdOnDeath}
	ETC	{CanWalk}	{ChatterGroup}	{IsPercentileDmg}	{CanOnlyBeDmgedByJajamaruLastSkill}	{unknown2}	{VisibleOnMinimapAsGreenDot}	{unknown3}	{IsValhallaPartner}
	EXP	{monsterXpBonus}	{JobXp}
	HP/MP	{monsterMaxHpBonus}	{monsterMaxMpBonus}
	ITEM	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}	{Drop}
	LEVEL	{monsterLevel}
	MODE	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{BCards}	{modeUnused1}	{modeUnused2}	{modeUnused3}	{modeUnused4}	{modeUnused5}	{AlwaysActive}	{Limiter}	{HpThreshold}	{RangeThreshold}	{CModeVNum}	{CellMinRange}	{HitsToKill}
	NAME	{NameI18NKey}
	PARTNER	{partnerUnused}
	PETINFO	{petInfoVal1}	{petInfoVal2}	{PetInfoVal3}	{PetInfoVal4}	{BaseStarRating}
	PREATT	{IsHostile}	{GroupAttack}	{NoticeRange}	{Speed}	{RespawnTime}
	RACE	{Race}	{RaceType}	{HeroLevel}
	SETTING	{IconId}	{SpawnMobOrColor}	{amountOrItem}	{SpriteSize}	{CellSize}	{unknown0}
	SKILL	{NpcMonsterSkill}	{NpcMonsterSkill}	{NpcMonsterSkill}	{NpcMonsterSkill}	{NpcMonsterSkill}	{NpcMonsterSkill}	{NpcMonsterSkill}	{NpcMonsterSkill}	{NpcMonsterSkill}	{NpcMonsterSkill}	{NpcMonsterSkill}	{NpcMonsterSkill}	{NpcMonsterSkill}	{NpcMonsterSkill}	{NpcMonsterSkill}
	VNUM	{NpcMonsterVNum}
	WEAPON	{weaponLvl}	{weaponRange}	{weaponDmgMin}	{weaponDmgMax}	{weaponHitRate}	{CriticalChance}	{CriticalRate}
	WINFO	{winfoAttType}	{unknown5}	{AttackUpgrade}
	ZSKILL	{AttackClass}	{BasicRange}	{BasicHitChance}	{BasicArea}	{BasicCooldown}	{DashSpeed}	{unknown4}
```

## AINFO

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | NonParsed | ainfoDefType |  | Defence-type override for ARMOR derivation. |
| 3 | Parsed | DefenceUpgrade | Byte | Armor upgrade level |

## ARMOR

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | CloseDefence | Int16 | Close defence |
| 2 | Parsed | DefenceDodge | Int16 | Dodge |
| 2 | Parsed | DistanceDefence | Int16 | Distance defence |
| 2 | Parsed | DistanceDefenceDodge | Int16 | Dodge against ranged attacks, the same as close dodge |
| 2 | Parsed | MagicDefence | Int16 | Magic defence |
| 3 | Parsed | CloseDefence | Int16 | Close defence |
| 3 | Parsed | CloseDefenceBonus | Int16 | Flat close defence added to the curve |
| 4 | Parsed | DistanceDefence | Int16 | Distance defence |
| 4 | Parsed | DistanceDefenceBonus | Int16 | Flat distance defence added to the curve |
| 5 | Parsed | MagicDefence | Int16 | Magic defence |
| 5 | Parsed | MagicDefenceBonus | Int16 | Flat magic defence added to the curve |
| 6 | Parsed | DefenceDodge | Int16 | Dodge |
| 6 | Parsed | DistanceDefenceDodge | Int16 | Dodge against ranged attacks, the same as close dodge |
| 6 | Parsed | DodgeBonus | Int16 | Flat dodge added to the curve |

## ATTRIB

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | Element | Byte | Primary elemental alignment |
| 3 | Parsed | ElementRate | Int16 | Element rate % |
| 4 | Parsed | FireResistance | Int16 | Fire resistance |
| 5 | Parsed | WaterResistance | Int16 | Water resistance |
| 6 | Parsed | LightResistance | Int16 | Light resistance |
| 7 | Parsed | DarkResistance | Int16 | Dark resistance |

## BASIC

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 3 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 4 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 5 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 6 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 7 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 8 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 9 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 10 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 11 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 12 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 13 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 14 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 15 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 16 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 17 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 18 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 19 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 20 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 21 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 22 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 23 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 24 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 25 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 26 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 27 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 28 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 29 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 30 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 31 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 32 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 33 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 34 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 35 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 36 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 37 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 38 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 39 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 40 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 41 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 42 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 43 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 44 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 45 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 46 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 47 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 48 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 49 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 50 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 51 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |

## CARD

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 3 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 4 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 5 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 6 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 7 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 8 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 9 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 10 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 11 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 12 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 13 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 14 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 15 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 16 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 17 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 18 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 19 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 20 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 21 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |

## EFF

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | BasicSkill | Int16 | Basic on-attack effect id |
| 3 | Parsed | EffectIdConstantly | Int16 | Constantly-running aura effect id |
| 4 | Parsed | EffectIdOnDeath | Int16 | Effect id played on death |

## ETC

32-bit flag word stored as a decimal integer. Each bit flips a named gameplay behaviour; only a subset is documented in NSgtd.

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | AmountRequired | Byte | Amount of the required item; one per harvest for a harvestable object |
| 2 | Parsed | CanCatch | Boolean | ETC bit 3 -> catchable (mate) |
| 2 | Parsed | CanCollect | Boolean | Gathering object: race Object, subtype 7 or 8, with ETC bit 1 set |
| 2 | Parsed | CantBeMoved | Boolean | ETC bit 11 -> never pushed or pulled |
| 2 | Parsed | CantDebuff | Boolean | ETC bit 2 -> immune to debuffs |
| 2 | Parsed | CantTargetInfo | Boolean | ETC bit 31 -> hidden from target-info UI |
| 2 | Parsed | CanWalk | Boolean | ETC bit 0 clear -> can walk |
| 2 | Parsed | DisappearAfterHitting | Boolean | ETC bit 5 -> despawns after a hit |
| 2 | Parsed | DisappearAfterSeconds | Boolean | ETC bit 4 -> despawns on a timer |
| 2 | Parsed | DisappearAfterSecondsMana | Boolean | ETC bit 7 -> despawns when mana empties |
| 2 | Parsed | HasDash | Boolean | ETC bit 9 -> has a dash skill |
| 2 | Parsed | HasMode | Boolean | ETC bit 6 -> uses a MODE |
| 2 | Parsed | LosesHpOverTime | Boolean | ETC bit 28 -> loses HP every second and dies once none is left |
| 2 | Parsed | MonsterType | MonsterType | Categorisation (Boss when ETC bit 30 is set, Elite, Special or Unknown) |
| 2 | Parsed | NoAggresiveIcon | Boolean | Talkable / trap entities: suppress the aggressive icon |
| 2 | Parsed | OnDefenseOnlyOnce | Boolean | ETC bit 8 -> defensive AI fires once |
| 2 | Parsed | RegenerateHpOverTime | Boolean | ETC bit 10 -> regains 2% MP every 2 s |
| 2 | Parsed | VNumRequired | Int16 | VNum of the item required to tame/interact; for a harvestable object, the item a harvest uses up |
| 3 | Parsed | ChatterGroup | Byte | Monsters sharing a non-zero group shout the same lines |
| 4 | Parsed | IsPercentileDmg | Boolean | Every landed hit takes the same share of its max HP; no column says how big a share |
| 5 | Parsed | CanOnlyBeDmgedByJajamaruLastSkill | Boolean | Only damageable by Jajamaru's final skill (Namaju) |
| 6 | NonParsed | unknown2 |  | Always 0. |
| 7 | Parsed | VisibleOnMinimapAsGreenDot | Boolean | Renders as a green dot on the minimap |
| 8 | NonParsed | unknown3 |  | 1 on 192 raid and dungeon bosses, their summons and raid objects; the client never reads it. |
| 9 | Parsed | IsValhallaPartner | Boolean | Marks Valhalla raid partner mobs |

## EXP

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | HeroXp | Int32 | Hero-level XP award, scaled down from XP |
| 2 | Parsed | Xp | Int32 | Base XP award |
| 3 | Parsed | JobXp | Int32 | Base job XP award |

## HP/MP

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | HpBonus | Int32 | Flat HP added to the level-derived baseline |
| 2 | Parsed | MaxHp | Int32 | Flat HP on top of the race and level baseline |
| 3 | Parsed | MaxMp | Int32 | Flat MP on top of the race and level baseline |
| 3 | Parsed | MpBonus | Int32 | Flat MP added to the level-derived baseline |

## ITEM

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 3 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 4 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 5 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 6 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 7 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 8 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 9 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 10 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 11 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 12 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 13 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 14 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 15 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 16 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 17 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 18 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 19 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 20 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 21 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 22 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 23 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 24 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 25 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 26 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 27 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 28 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 29 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 30 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 31 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 32 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 33 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 34 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 35 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 36 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 37 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 38 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 39 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 40 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 41 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 42 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 43 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 44 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 45 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 46 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 47 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 48 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 49 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 50 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 51 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 52 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 53 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 54 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 55 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 56 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 57 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 58 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 59 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 60 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 61 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |

## LEVEL

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | CloseDefence | Int16 | Close defence |
| 2 | Parsed | Concentrate | Int16 | Hit rate |
| 2 | Parsed | DamageMaximum | Int16 | Max attack damage |
| 2 | Parsed | DamageMinimum | Int16 | Min attack damage |
| 2 | Parsed | DefenceDodge | Int16 | Dodge |
| 2 | Parsed | DistanceDefence | Int16 | Distance defence |
| 2 | Parsed | DistanceDefenceDodge | Int16 | Dodge against ranged attacks, the same as close dodge |
| 2 | Parsed | HeroXp | Int32 | Hero-level XP award, scaled down from XP |
| 2 | Parsed | JobXp | Int32 | Base job XP award |
| 2 | Parsed | Level | Byte | Parsed by Level(chunk) helper |
| 2 | Parsed | MagicDefence | Int16 | Magic defence |
| 2 | Parsed | MaxHp | Int32 | Flat HP on top of the race and level baseline |
| 2 | Parsed | MaxMp | Int32 | Flat MP on top of the race and level baseline |
| 2 | Parsed | Xp | Int32 | Base XP award |

## MODE

4 BCard groups of 5 + 7 mode-meta columns; AlwaysActive onwards is meta.

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 3 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 4 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 5 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 6 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 7 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 8 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 9 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 10 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 11 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 12 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 13 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 14 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 15 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 16 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 17 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 18 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 19 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 20 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 21 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 22 | NonParsed | modeUnused1 |  | 0 on every monster. |
| 23 | NonParsed | modeUnused2 |  | 0 on every monster. |
| 24 | NonParsed | modeUnused3 |  | 0 on every monster. |
| 25 | NonParsed | modeUnused4 |  | 0 on every monster. |
| 26 | NonParsed | modeUnused5 |  | 0 on every monster. |
| 27 | Parsed | AlwaysActive | Boolean | Mode always active when non-zero |
| 28 | Parsed | Limiter | Byte | Mode limiter |
| 29 | Parsed | HpThreshold | Int16 | HP% threshold that swaps the mode / item vnum |
| 30 | Parsed | RangeThreshold | Int16 | Range threshold for mode swap |
| 31 | Parsed | CModeVNum | Int16 | c_mode vnum (transform target) |
| 32 | Parsed | CellMinRange | Int16 | Minimum cells before the mode engages |
| 33 | Parsed | HitsToKill | Int32 | Positive: landed hits that kill the monster, each taking the same share of its max HP (Act 7 monsters, dimensional pillars) |
| 33 | Parsed | OwnerBlessingCardId | Int16 | Negative on a pet: the card it grants its owner |

## NAME

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | NameI18NKey | String | Localization key (zts##e) |

## PARTNER

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | NonParsed | partnerUnused |  | PARTNER block is always 20 zeros in vanilla; unused. |

## PETINFO

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | PetInfoVal1 | Int32 | Pet stat factor 1 (collectable: harvests it gives per period; teleporter: itemVnum; mate: HP/melee factor) |
| 2 | Parsed | VNumRequired | Int16 | VNum of the item required to tame/interact; for a harvestable object, the item a harvest uses up |
| 3 | Parsed | AmountRequired | Byte | Amount of the required item; one per harvest for a harvestable object |
| 3 | Parsed | PetInfoVal2 | Int32 | Pet stat factor 2 (collectable: that period in seconds, from its first harvest; teleporter: amount; mate: ranged/dodge factor) |
| 4 | Parsed | PetInfoVal3 | Int32 | Pet stat factor 3 (collectable: needItem flag; teleporter: removeItem; mate: magic/MP factor) |
| 5 | Parsed | PetInfoVal4 | Int32 | Pet stat factor 4 (harvestable object: harvest time in seconds; mate: level threshold) |
| 6 | Parsed | BaseStarRating | Byte | Star rating a pet starts with, 1 to 5; 0 for a pet without one |

## PREATT

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | IsHostile | Boolean | Non-zero means the mob aggroes on sight |
| 2 | Parsed | QuestWaveSize | Byte | Monsters per wave a quest-giving monster calls up |
| 2 | Parsed | SummonsForQuestId | Nullable`1 | Above 20000: the monster calls up waves for the holder of quest (value - 20000) |
| 3 | Parsed | GroupAttack | Byte | Group-aggro mode (1 = with allies, 5 = with group) |
| 4 | Parsed | NoticeRange | Int16 | Aggro radius in cells |
| 5 | Parsed | Speed | Byte | Movement speed |
| 6 | Parsed | RespawnTime | Int32 | Respawn delay, deciseconds |

## RACE

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | AmountRequired | Byte | Amount of the required item; one per harvest for a harvestable object |
| 2 | Parsed | CanCollect | Boolean | Gathering object: race Object, subtype 7 or 8, with ETC bit 1 set |
| 2 | Parsed | CloseDefence | Int16 | Close defence |
| 2 | Parsed | Concentrate | Int16 | Hit rate |
| 2 | Parsed | DamageMaximum | Int16 | Max attack damage |
| 2 | Parsed | DamageMinimum | Int16 | Min attack damage |
| 2 | Parsed | DefenceDodge | Int16 | Dodge |
| 2 | Parsed | DistanceDefence | Int16 | Distance defence |
| 2 | Parsed | DistanceDefenceDodge | Int16 | Dodge against ranged attacks, the same as close dodge |
| 2 | Parsed | MagicDefence | Int16 | Magic defence |
| 2 | Parsed | MaxHp | Int32 | Flat HP on top of the race and level baseline |
| 2 | Parsed | MaxMp | Int32 | Flat MP on top of the race and level baseline |
| 2 | Parsed | MonsterType | MonsterType | Categorisation (Boss when ETC bit 30 is set, Elite, Special or Unknown) |
| 2 | Parsed | NoAggresiveIcon | Boolean | Talkable / trap entities: suppress the aggressive icon |
| 2 | Parsed | Race | Byte | Race group (plant, animal, monster, dragon, …) |
| 2 | Parsed | VNumRequired | Int16 | VNum of the item required to tame/interact; for a harvestable object, the item a harvest uses up |
| 3 | Parsed | AmountRequired | Byte | Amount of the required item; one per harvest for a harvestable object |
| 3 | Parsed | CanCollect | Boolean | Gathering object: race Object, subtype 7 or 8, with ETC bit 1 set |
| 3 | Parsed | MonsterType | MonsterType | Categorisation (Boss when ETC bit 30 is set, Elite, Special or Unknown) |
| 3 | Parsed | NoAggresiveIcon | Boolean | Talkable / trap entities: suppress the aggressive icon |
| 3 | Parsed | RaceType | Byte | Subtype within the race group |
| 3 | Parsed | VNumRequired | Int16 | VNum of the item required to tame/interact; for a harvestable object, the item a harvest uses up |
| 4 | Parsed | HeroLevel | Byte | Champion level, shown after the level as (+N) |

## SETTING

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | IconId | Int16 | Target-info avatar index (NSip) |
| 3 | Parsed | SpawnMobOrColor | Int32 | When hostility>20000: spawn-mob vnum, else packed RGBA color |
| 4 | Parsed | AmountRequired | Byte | Amount of the required item; one per harvest for a harvestable object |
| 4 | Parsed | QuestWaveSize | Byte | Monsters per wave a quest-giving monster calls up |
| 4 | Parsed | VNumRequired | Int16 | VNum of the item required to tame/interact; for a harvestable object, the item a harvest uses up |
| 5 | Parsed | SpriteSize | Int16 | Sprite scale bonus % (negative shrinks, positive grows) |
| 6 | Parsed | CellSize | Byte | Cells its size adds to the reach of an area skill that strikes it |
| 7 | NonParsed | unknown0 |  | Always 0. |

## SKILL

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | NpcMonsterSkill | ICollection`1 | Up to 5 NpcMonsterSkill entries (vnum / cast chance in percent / 2 for the skill used as the basic attack) |
| 3 | Parsed | NpcMonsterSkill | ICollection`1 | Up to 5 NpcMonsterSkill entries (vnum / cast chance in percent / 2 for the skill used as the basic attack) |
| 4 | Parsed | NpcMonsterSkill | ICollection`1 | Up to 5 NpcMonsterSkill entries (vnum / cast chance in percent / 2 for the skill used as the basic attack) |
| 5 | Parsed | NpcMonsterSkill | ICollection`1 | Up to 5 NpcMonsterSkill entries (vnum / cast chance in percent / 2 for the skill used as the basic attack) |
| 6 | Parsed | NpcMonsterSkill | ICollection`1 | Up to 5 NpcMonsterSkill entries (vnum / cast chance in percent / 2 for the skill used as the basic attack) |
| 7 | Parsed | NpcMonsterSkill | ICollection`1 | Up to 5 NpcMonsterSkill entries (vnum / cast chance in percent / 2 for the skill used as the basic attack) |
| 8 | Parsed | NpcMonsterSkill | ICollection`1 | Up to 5 NpcMonsterSkill entries (vnum / cast chance in percent / 2 for the skill used as the basic attack) |
| 9 | Parsed | NpcMonsterSkill | ICollection`1 | Up to 5 NpcMonsterSkill entries (vnum / cast chance in percent / 2 for the skill used as the basic attack) |
| 10 | Parsed | NpcMonsterSkill | ICollection`1 | Up to 5 NpcMonsterSkill entries (vnum / cast chance in percent / 2 for the skill used as the basic attack) |
| 11 | Parsed | NpcMonsterSkill | ICollection`1 | Up to 5 NpcMonsterSkill entries (vnum / cast chance in percent / 2 for the skill used as the basic attack) |
| 12 | Parsed | NpcMonsterSkill | ICollection`1 | Up to 5 NpcMonsterSkill entries (vnum / cast chance in percent / 2 for the skill used as the basic attack) |
| 13 | Parsed | NpcMonsterSkill | ICollection`1 | Up to 5 NpcMonsterSkill entries (vnum / cast chance in percent / 2 for the skill used as the basic attack) |
| 14 | Parsed | NpcMonsterSkill | ICollection`1 | Up to 5 NpcMonsterSkill entries (vnum / cast chance in percent / 2 for the skill used as the basic attack) |
| 15 | Parsed | NpcMonsterSkill | ICollection`1 | Up to 5 NpcMonsterSkill entries (vnum / cast chance in percent / 2 for the skill used as the basic attack) |
| 16 | Parsed | NpcMonsterSkill | ICollection`1 | Up to 5 NpcMonsterSkill entries (vnum / cast chance in percent / 2 for the skill used as the basic attack) |

## VNUM

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | BCards | ICollection`1 | BCards from BASIC (10 groups of 5), CARD (4 groups of 5) and MODE (4 groups of 5, taken when the mode engages) |
| 2 | Parsed | Drop | ICollection`1 | 20 group drops, vnum/chance/amount triples, merged with the per-monster drop DAO |
| 2 | Parsed | MonsterType | MonsterType | Categorisation (Boss when ETC bit 30 is set, Elite, Special or Unknown) |
| 2 | Parsed | NpcMonsterSkill | ICollection`1 | Up to 5 NpcMonsterSkill entries (vnum / cast chance in percent / 2 for the skill used as the basic attack) |
| 2 | Parsed | NpcMonsterVNum | Int16 | Monster vnum |

## WEAPON

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | Concentrate | Int16 | Hit rate |
| 2 | Parsed | DamageMaximum | Int16 | Max attack damage |
| 2 | Parsed | DamageMinimum | Int16 | Min attack damage |
| 3 | NonParsed | weaponRange |  | Always equal to ZSKILL[3], the basic attack range. |
| 4 | Parsed | DamageMinimum | Int16 | Min attack damage |
| 4 | Parsed | DamageMinimumBonus | Int16 | Flat minimum damage added to the curve |
| 5 | Parsed | DamageMaximum | Int16 | Max attack damage |
| 5 | Parsed | DamageMaximumBonus | Int16 | Flat maximum damage added to the curve |
| 6 | Parsed | Concentrate | Int16 | Hit rate |
| 6 | Parsed | ConcentrateBonus | Int16 | Flat hit rate added to the curve |
| 7 | Parsed | CriticalChance | Byte | Critical hit chance |
| 8 | Parsed | CriticalRate | Int16 | Critical hit damage multiplier |

## WINFO

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | NonParsed | winfoAttType |  | Attack type (0 melee, 1 ranged, 2 magic), the same as ZSKILL[2]. |
| 3 | NonParsed | unknown5 |  | 0 except on five monsters (Amora 3, Exterminator Bushi 6, Suspicious Spirit Swordsman 1). |
| 4 | Parsed | AttackUpgrade | Byte | Weapon upgrade level |

## ZSKILL

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | AttackClass | Byte | Attack class (melee/ranged/magic) |
| 2 | Parsed | Concentrate | Int16 | Hit rate |
| 2 | Parsed | DamageMaximum | Int16 | Max attack damage |
| 2 | Parsed | DamageMinimum | Int16 | Min attack damage |
| 3 | Parsed | BasicRange | Byte | Basic attack range in cells |
| 4 | Parsed | BasicHitChance | Byte | How readily it strikes again: 5 as soon as its cooldown ends, lower values often a second or more later |
| 5 | Parsed | BasicArea | Byte | Basic attack cast time in fifths of a second, plus one |
| 6 | Parsed | BasicCooldown | Int16 | Basic attack cooldown, deciseconds |
| 7 | Parsed | DashSpeed | Byte | Dash visual speed |
| 8 | NonParsed | unknown4 |  | 0 except on 13 bosses (1, 2, 3 or 5); the client never reads it. |

