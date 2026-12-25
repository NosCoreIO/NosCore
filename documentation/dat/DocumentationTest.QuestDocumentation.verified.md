# quest.dat

```text
	DATA	{QuestObjective}	{QuestObjective}	{QuestObjective}	{QuestObjective}
	DESC	{DescI18NKey}
	LEVEL	{LevelMin}	{LevelMax}	{unknown}
	LINK	{NextQuestId}	{SwordsmanNextQuestId}	{ArcherNextQuestId}	{MageNextQuestId}	{MartialArtistNextQuestId}
	PRIZE	{QuestQuestReward}	{QuestQuestReward}	{QuestQuestReward}	{QuestQuestReward}
	TALK	{StartDialogId}	{EndDialogId}	{InterimNpcVNum}	{InterimDialogId}
	TARGET	{TargetX}	{TargetY}	{TargetMap}
	TITLE	{TitleI18NKey}
	VNUM	{QuestId}	{QuestType}	{AutoFinish}	{QuestLineId}	{RequiredQuestId}	{IsSecondary}
```

## DATA

As many DATA rows as the quest has objectives. What each column holds depends on the quest type.

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 1 | Parsed | QuestObjective | ICollection`1 | One objective per DATA row, skipped when the first column is -1 |
| 2 | Parsed | QuestObjective | ICollection`1 | One objective per DATA row, skipped when the first column is -1 |
| 3 | Parsed | QuestObjective | ICollection`1 | One objective per DATA row, skipped when the first column is -1 |
| 4 | Parsed | QuestObjective | ICollection`1 | One objective per DATA row, skipped when the first column is -1 |

## DESC

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 1 | Parsed | DescI18NKey | String | Description key in _code_{lang}_quest.txt |

## LEVEL

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 1 | Parsed | LevelMin | Byte | Lowest level that can take the quest |
| 2 | Parsed | LevelMax | Byte | Highest level that can take the quest; no limit where it is below the lowest |
| 3 | NonParsed | unknown |  | On 536 quests only: 2 on 500 of them between 4530 and 7178, 1 on 36. The client skips it. |

## LINK

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 1 | Parsed | NextQuestId | Nullable`1 | Quest that follows, -1 for none, 9999 for one quest per class in the next columns |
| 2 | Parsed | SwordsmanNextQuestId | Nullable`1 | After LINK 9999 |
| 3 | Parsed | ArcherNextQuestId | Nullable`1 | After LINK 9999 |
| 4 | Parsed | MageNextQuestId | Nullable`1 | After LINK 9999 |
| 5 | Parsed | MartialArtistNextQuestId | Nullable`1 | After LINK 9999 |

## PRIZE

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 1 | Parsed | QuestQuestReward | ICollection`1 | qstprize.dat ids, -1 for none |
| 2 | Parsed | QuestQuestReward | ICollection`1 | qstprize.dat ids, -1 for none |
| 3 | Parsed | QuestQuestReward | ICollection`1 | qstprize.dat ids, -1 for none |
| 4 | Parsed | QuestQuestReward | ICollection`1 | qstprize.dat ids, -1 for none |

## TALK

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 1 | Parsed | StartDialogId | Nullable`1 | Dialog shown when the quest starts |
| 2 | Parsed | EndDialogId | Nullable`1 | Dialog shown when the quest is handed in |
| 3 | Parsed | InterimNpcVNum | Nullable`1 | NPC to talk to on the way; the client skips this column |
| 4 | Parsed | InterimDialogId | Nullable`1 | Dialog that NPC shows; the client skips this column |

## TARGET

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 1 | Parsed | TargetX | Nullable`1 | Cell the quest arrow points at |
| 2 | Parsed | TargetY | Nullable`1 | Cell the quest arrow points at |
| 3 | Parsed | TargetMap | Nullable`1 | Map of the target; 0 and -1 mean none |

## TITLE

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 1 | Parsed | TitleI18NKey | String | Title key in _code_{lang}_quest.txt |

## VNUM

Rows 9000-9199 and 9400-9499 are family missions and achievements, read by FamilyQuestParser with their own layout. Rows 9200-9299 are character achievements in that layout too; nothing reads them.

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 1 | Parsed | QuestId | Int16 | Quest id |
| 2 | Parsed | QuestType | QuestType | What the objectives count; it decides how the DATA rows read |
| 3 | Parsed | AutoFinish | Boolean | 1 on 259 quests, mostly dialog (12), time-space point (11) and time-space (7) quests; the server does not use it yet |
| 4 | Parsed | QuestLineId | Int16 | First quest of the line; the client skips this column. Worked out from LINK where it is 1 or -1 |
| 5 | Parsed | RequiredQuestId | Nullable`1 | Quest to complete first, -1 for none |
| 6 | Parsed | IsSecondary | Boolean | Anything but -1 marks a side quest |

## Computed / multi-section fields

| DTO property | Type | Source | Description |
|---|---|---|---|
| IsDaily | Boolean | DailyQuests | No column says it: the quests whose title ends in (Daily) or that a Daily Quests menu offers |
| IsSoundFlowerOffer | Boolean | SoundFlowerQuests | No column says it: the standing hunts a time-space's Sound Flower can hold |
| OfferedBy | Nullable`1 | DialogQuestOffers | NPC whose dialog hands the quest out |
| OfferOption | Nullable`1 | DialogQuestOffers | Dialog option that hands it out |
| QuestCardReward | ICollection`1 | QuestCardRewards | Cards the quest ends with, one picked at random |

