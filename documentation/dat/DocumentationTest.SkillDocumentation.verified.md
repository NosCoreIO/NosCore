# Skill.dat

```text
	COST	{CpCost}	{Price}	{secondCost}
	DATA	{UpgradeSkill}	{UpgradeType}	{secondAmount}	{MinimumLevelIsChampionLevel}	{CastTime}	{Cooldown}	{dataUnknown7}	{areaOffsetX}	{MpCost}	{dashDistance}	{ItemVNum}	{rangeCopy}	{targetRangeCopy}	{areaOffsetY}	{areaOffsetSwitch}
	EFFECT	{icon}	{CastEffect}	{CastAnimation}	{Effect}	{AttackAnimation}	{secondEffect}	{finisher}	{effectFlag}	{effectUnused}
	LEVEL	{LevelMinimum}	{MinimumAdventurerLevel}	{MinimumSwordmanLevel}	{MinimumArcherLevel}	{MinimumMagicianLevel}
	NAME	{NameI18NKey}
	TARGET	{TargetType}	{HitType}	{Range}	{TargetRange}	{Kind}
	TYPE	{SkillType}	{CastId}	{Class}	{Type}	{UsesSecondaryWeapon}	{Element}
	VNUM	{SkillVNum}
```

## COST

Columns 5 to 34 continue the CELL area pattern for the few skills whose area does not fit in CELL.

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | CpCost | Byte | Skill points (CP) to learn it |
| 3 | Parsed | Price | Int32 | Price in gold |
| 4 | NonParsed | secondCost |  | 999 on 42 specialist skills, 20 000 to 400 000 on the upgrade and advanced passives. The client never reads it; meaning unknown. |

## DATA

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | UpgradeSkill | Int16 | On an upgrade (TYPE[2] = 2), the skill it upgrades; on a passive, the points of a Strength, Speed or Intelligence course and the tier of any other |
| 3 | Parsed | UpgradeType | Int16 | On a specialist skill, the card's morph; on an upgrade, its slot; on a passive, the amount it adds |
| 4 | NonParsed | secondAmount |  | On a passive, the second amount (tomes that raise two stats). On 20 active skills, 1 that goes with DATA[9], DATA[15] and DATA[16]; the client never reads it. |
| 5 | Parsed | MinimumLevelIsChampionLevel | Boolean | 999 when the level requirement is a champion level |
| 6 | Parsed | CastTime | Int16 | Cast time in tenths of a second |
| 7 | Parsed | Cooldown | Int16 | Cooldown in tenths of a second |
| 8 | NonParsed | dataUnknown7 |  | 2 on Death Cage and Dragon's Breath only. The client never reads it. |
| 9 | NonParsed | areaOffsetX |  | Small numbers, mostly negative, on 13 skills that all have DATA[4] = 1. The client never reads it. |
| 10 | Parsed | MpCost | Int16 | MP cost |
| 11 | NonParsed | dashDistance |  | 40 to 200 on the dash and charge skills (Dash Attack 60, Rocket Charge 80). The client never reads it. |
| 12 | Parsed | ItemVNum | Int16 | Item consumed by each cast |
| 13 | NonParsed | rangeCopy |  | Equals TARGET[4] on all but a few rows. The client never reads it. |
| 14 | NonParsed | targetRangeCopy |  | Equals TARGET[5] on all but a few rows. The client never reads it. |
| 15 | NonParsed | areaOffsetY |  | Small numbers on the 10 skills that have DATA[16] = 1. The client never reads it. |
| 16 | NonParsed | areaOffsetSwitch |  | 1 on 10 skills (Wing Blast, Dragon Harpoon, Typhoon, Full Bloom, Dragon's Breath...). The client never reads it; meaning unknown. |

## EFFECT

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | NonParsed | icon |  | Skill icon: 5000 + vnum on the early skills, one shared icon on families of passives (7070 on 57 books). |
| 3 | Parsed | CastEffect | Int16 | Effect played while casting |
| 4 | Parsed | CastAnimation | Int16 | Caster animation while casting |
| 5 | Parsed | Effect | Int16 | Effect played on the target |
| 6 | Parsed | AttackAnimation | Int16 | Caster animation on release |
| 7 | NonParsed | secondEffect |  | A second effect id on 15 skills; the client stores it. |
| 8 | NonParsed | finisher |  | 1 on 161 skills: the specialist finishers and many monster skills. The client never reads it; meaning unknown. |
| 9 | NonParsed | effectFlag |  | 1 on 6 skills (Jack O'Lantern Summons 2, Hide in Rum Barrel, Hunting Horn, Cannon Shot, Targeted Stab, Dragon Spear). The client never reads it; meaning unknown. |
| 10 | NonParsed | effectUnused |  | 0 on every skill. |

## LEVEL

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | LevelMinimum | Byte | Level required |
| 3 | Parsed | MinimumAdventurerLevel | Byte | Level required in the skill window; a champion level when DATA[5] is 999 |
| 4 | Parsed | MinimumSwordmanLevel | Byte | Swordsman level required |
| 5 | Parsed | MinimumArcherLevel | Byte | Archer level required |
| 6 | Parsed | MinimumMagicianLevel | Byte | Magician level required |

## NAME

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | NameI18NKey | String | Localization key (zts##e) |

## TARGET

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | TargetType | Byte | 0 a target, 1 the caster, 2 an ally, 3 the ground |
| 3 | Parsed | HitType | Byte | How many it hits, see TargetHitType |
| 4 | Parsed | Range | Byte | Cast range |
| 5 | Parsed | TargetRange | Int16 | Radius of the area it hits |
| 6 | Parsed | Kind | SkillKind | 0 attack, 1 debuff without damage, 2 support, 3 emote; the client never reads it |

## TYPE

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | SkillType | Byte | 0 passive, 1 class or specialist skill, 2 upgrade of another skill, 3 menu action or emote, 4 monster skill, 5 partner skill |
| 3 | Parsed | CastId | Int16 | Slot on the skill bar; on a passive, which stat the course or tome raises |
| 4 | Parsed | Class | Byte | Owning class: 0-3 the four classes, 31 monsters, 32 and up a specialist card |
| 5 | Parsed | Type | Byte | Attack kind: 0 melee, 1 ranged, 2 magic, 3 and 5 follow the caster's class, 4 a charge; 0 and 1 can be dodged |
| 6 | Parsed | UsesSecondaryWeapon | Boolean | Fired with the secondary weapon; the client never reads it |
| 7 | Parsed | Element | Byte | Element: 0 none, 1 fire, 2 water, 3 light, 4 dark |

## VNUM

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | SkillVNum | Int16 | Skill vnum |

## Computed / multi-section fields

| DTO property | Type | Source | Description |
|---|---|---|---|
| BCards | ICollection`1 | BASIC (5 rows) or DATA | One BCard per BASIC row (slot, type, subtype, first, second, who it lands on: 0 and 2 the caster, 1 the target, 3 everyone hit, 4 everyone in the area, 5 the group). Courses and tomes have none: their TYPE[3] kind and DATA amounts give them |
| CellPattern | String | CELL[4..93] + COST[5..34] | Area cells as dx,dy pairs: thirty (dx, dy, on) triples in CELL, continued in COST for the few larger areas |
| CellsAroundTarget | Boolean | CELL[94] | 1 centres the area on the target instead of the caster |
| Combo | ICollection`1 | FCOMBO | A switch, then five (hit, animation, effect) steps of the combo chain; the client never reads it |

