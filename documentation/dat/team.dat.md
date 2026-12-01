# team.dat

```text
	BUFF	{slot}	{Scope}	{Target}	{CardId}
	DESC	{description}
	TARGET	{Members}	{Members}	{Members}	{Members}
	TITLE	{name}
	VNUM	{Id}
```

## BUFF

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 1 | NonParsed | slot |  | Blessing: a slot number, 0 on every row. Prize: the BUFF columns are the amounts of the TARGET items |
| 2 | Parsed | Scope | TeamBlessingScope | Blessing: 0 everywhere, 1 in the Celestial Spire only |
| 3 | Parsed | Target | TeamBlessingTarget | Blessing: 0 everyone, 1 the character, 2 the pet, 3 the partner, 4 the pet and the partner |
| 4 | Parsed | CardId | Int16 | Blessing: the card granted |

## DESC

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 1 | NonParsed | description |  | Description key; prizes have none |

## TARGET

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 1 | Parsed | Members | Int16[] | Blessing: the NosMates of the team. Prize: the items handed out |
| 2 | Parsed | Members | Int16[] | Blessing: the NosMates of the team. Prize: the items handed out |
| 3 | Parsed | Members | Int16[] | Blessing: the NosMates of the team. Prize: the items handed out |
| 4 | Parsed | Members | Int16[] | Blessing: the NosMates of the team. Prize: the items handed out |

## TITLE

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 1 | NonParsed | name |  | Name key in _code_{lang}_team.txt |

## VNUM

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 1 | Parsed | Id | Int16 | Row id |

