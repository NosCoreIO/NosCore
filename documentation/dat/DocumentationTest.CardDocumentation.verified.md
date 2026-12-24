# Card.dat

```text
	EFFECT	{EffectId}
	GROUP	{GroupId}	{Level}
	LAST	{TimeoutBuff}	{TimeoutBuffChance}
	NAME	{NameI18NKey}
	STYLE	{Kind}	{BuffType}	{unused}	{HasLastingEffect}	{partnerSkillRank}
	TIME	{Duration}	{Delay}
	VNUM	{CardId}
```

## EFFECT

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | EffectId | Int32 | Visual effect id |

## GROUP

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | GroupId | Int16 | Buff family: a new buff replaces an active one of the same family, except in family 0 |
| 3 | Parsed | Level | Byte | Card level tier |

## LAST

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | TimeoutBuff | Int16 | Follow-up buff id when card expires |
| 3 | Parsed | TimeoutBuffChance | Byte | % chance the follow-up buff fires |

## NAME

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | NameI18NKey | String | Localization key (zts##e) |

## STYLE

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | Kind | CardKind | 0 general, 1 magic (freeze, sleep, haste), 2 poison, 3 bleeding, burns and diseases |
| 3 | Parsed | BuffType | BuffType | Good, neutral or bad |
| 4 | NonParsed | unused |  | 4 on card 90 only; the client never reads it. |
| 5 | Parsed | HasLastingEffect | Boolean | The EFFECT stays on the bearer until the card ends |
| 6 | NonParsed | partnerSkillRank |  | 1-6 (E to S) on the early partner skill card families, 0 elsewhere; the client never reads it. A partner skill names the F card of a family and its rank picks the card: card + rank - 1 for cards 2000-3999. |

## TIME

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | Duration | Int32 | Duration in deciseconds |
| 3 | Parsed | Delay | Int32 | Activation delay |

## VNUM

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | CardId | Int16 | Card vnum |

## Computed / multi-section fields

| DTO property | Type | Source | Description |
|---|---|---|---|
| BCards | ICollection`1 | 1ST + 2ST (5 groups of 6) | Up to 5 BCards, first 3 from 1ST then 2 from 2ST |
| MateExperienceBonus | Int16 | MateExperienceBonuses | Extra experience, in percent, the bearer's team NosMates earn |
| SpecialistExperienceBonus | Int16 | SpecialistExperienceBonuses | Extra experience, in percent, the bearer's worn specialist earns |

