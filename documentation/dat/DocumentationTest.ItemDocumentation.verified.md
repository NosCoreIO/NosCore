# Item.dat

```text
	FLAG	{Unused}	{Unused}	{NotAvailable}	{IsSoldable}	{IsDroppable}	{IsTradable}	{IsMinilandActionable}	0	{Flag9}	{Flag1}	{Flag2}	{Flag3}	{Flag4}	{RequireBinding}	{IsColored}	{FemaleOnly}	{MaleOnly}	{Unused}	{Flag6}	{ReputationPrice}	{IsHeroic}	{Flag7}	{Flag8}	{Unused}	{IsRaidItem}
	INDEX	{Pocket}	{Category}	{ItemSubType}
	NAME	{NameI18NKey}
	TYPE	{AttackType}	{Class}
	VNUM	{VNum}	{Price}
```

## FLAG

25 boolean bits. The last one identifies raid-inventory items (seals, boxes, chests, drops).

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | NonParsed | Unused |  | 0 on every item; the client reads it as a number, not a flag. |
| 3 | NonParsed | Unused |  | 0 on every item. |
| 4 | NonParsed | NotAvailable |  | The shop tooltip adds "Not available"; set on 3 items only (333, 334, 1225). |
| 5 | Parsed | IsSoldable | Boolean | Inverted: 1 = no sale. Gates selling to an NPC, private shops and the NosBazaar; the client never reads it |
| 6 | Parsed | IsDroppable | Boolean | Inverted: 1 = cannot be put down on the ground |
| 7 | Parsed | IsTradable | Boolean | Inverted: 1 = no trading. Gates the trade window, private shops and the family warehouse; the client itself refuses such an item in the trade and private shop windows |
| 8 | Parsed | IsMinilandActionable | Boolean | Miniland-actionable object |
| 9 | Unknown |  |  |  |
| 10 | Parsed | Flag9 | Boolean | FLAG bit 9 (appears on beads, medals, raid seals) |
| 11 | Parsed | Flag1 | Boolean | Set on Mysterious Box (1098) only |
| 12 | Parsed | Flag2 | Boolean | FLAG bit 11 (set on mounts + raid items + partner equipment) |
| 13 | Parsed | Flag3 | Boolean | On a miniland object the tooltip shows "In use" or "Not used"; set on 1418 items, most of them mall goods |
| 14 | Parsed | Flag4 | Boolean | Used on another item: double-clicking it picks a target item instead of sending u_i |
| 15 | Parsed | RequireBinding | Boolean | Binds to its wearer, after the client's question |
| 16 | Parsed | IsColored | Boolean | Uses design slot for color |
| 17 | NonParsed | FemaleOnly |  | Set together with FLAG[18]=0 to mark a female-only item; rolled up into Sex. |
| 18 | NonParsed | MaleOnly |  | Set together with FLAG[17]=0 to mark a male-only item; rolled up into Sex. |
| 19 | NonParsed | Unused |  | 0 on every item. |
| 20 | Parsed | Flag6 | Boolean | Set on 17 upgrade materials (soul gems, dragon parts, completion stones, guardian angels); the client never reads it |
| 21 | NonParsed | ReputationPrice |  | The shop tooltip labels the price "Reputation"; read into ReputPrice. |
| 22 | Parsed | IsHeroic | Boolean | Heroic item |
| 23 | Parsed | Flag7 | Boolean | Headgear that also hides the mask; only changes what the client draws |
| 24 | Parsed | Flag8 | Boolean | Variant of another item (INDEX[6] holds the original's icon); the client appends a fixed word to its name |
| 25 | NonParsed | Unused |  | 0 on every item. |
| 26 | Parsed | IsRaidItem | Boolean | Raid seals, raid boxes, chests and drops: kept in the raid inventory, not in the Main one |

## INDEX

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | NonParsed | Pocket |  | The pocket the item goes to (8, 9, 10 are Equipment, Main, Etc); read into Type. |
| 3 | NonParsed | Category |  | The kind of item within its pocket; read with the pocket into ItemType. |
| 4 | Parsed | ItemSubType | Byte | Subtype within item category |

## NAME

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | NameI18NKey | String | Localization key (zts##e) |

## TYPE

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | NonParsed | AttackType |  | The attack type the equipment is made for (0 melee, 1 ranged, 2 magic); read into AttackType. |
| 3 | Parsed | Class | Byte | Class restriction bitmask; 0 = every class |

## VNUM

| Column | Status | Name | Type | Description |
|---:|---|---|---|---|
| 2 | Parsed | VNum | Int16 | Item vnum |
| 3 | Parsed | Price | Int64 | NPC shop sell price |

## Computed / multi-section fields

| DTO property | Type | Source | Description |
|---|---|---|---|
| AmmunitionVNum | Int16 | WeaponAmmunition | Box a weapon reloads its ammo from |
| AnyShellMaximumRarity | Byte | AnyShellMaterials | On a recipe material that stands for any shell, the highest rarity it accepts |
| AnyShellMinimumRarity | Byte | AnyShellMaterials | On a recipe material that stands for any shell, the lowest rarity it accepts |
| AttackType | AttackType | TYPE[2], or DATA[19] on partner specialist cards | Attack type of the wearer the equipment is made for; partners only wear their own |
| BasicUpgrade | Byte | DATA[varies] | Base upgrade level |
| BCards | ICollection`1 | BUFF[0..24] | Up to 5 BCard groups (5 fields each) |
| CloseDefence | Int16 | DATA[varies] | Melee defence |
| CriticalLuckRate | Byte | DATA[6] (weapon) | Critical hit chance, in percent |
| CriticalRate | Int16 | DATA[7] (weapon) | Extra damage of a critical hit, in percent |
| DamageMaximum | Int16 | DATA[varies] | Max weapon damage |
| DamageMinimum | Int16 | DATA[varies] | Min weapon damage |
| DarkResistance | Int16 | DATA[11] or DATA[18] | Dark resistance; DATA[11] on fashion pieces, DATA[18] on specialist cards |
| DefenceDodge | Int16 | DATA[varies] | Dodge chance |
| DistanceDefence | Int16 | DATA[varies] | Ranged defence |
| DistanceDefenceDodge | Int16 | DATA[varies] | Ranged dodge chance |
| Effect | ItemEffectType | DATA[varies] per ItemType | ItemEffectType enum |
| EffectValue | Int32 | DATA[varies] per ItemType | Effect numeric argument, including basic specialist points on fruit meals |
| Element | ElementType | DATA[2] (fairy) or DATA[3] (partner specialist card); other cards take their strongest resistance | Primary elemental alignment |
| ElementRate | Int16 | DATA[varies] | Element rate % |
| EquipmentSlot | EquipmentType | INDEX[3] | Equipment slot |
| FireResistance | Int16 | DATA[7] or DATA[15] | Fire resistance; DATA[7] on fashion pieces, DATA[15] on specialist cards |
| HealsNpcsWithin | Byte | NpcHealingItems | Cells around the user within which every NPC gets EffectValue HP back |
| Height | Byte | DATA[4] (miniland only) | Miniland object footprint height |
| HiddenTimeSpaceMapId | Int16 | DATA[5] on hidden time-space stones | Map whose energy field the stone rises on |
| HitRate | Int16 | DATA[varies] | Hit rate |
| Hp | Int16 | DATA[varies] | Hp bonus on equip |
| IsHardcoreRaidSeal | Boolean | DATA[5] on raid seals | 1 on the seals that open a raid's hardcore version |
| IsWarehouse | Boolean | FLAG[6] + FLAG[7] | Miniland object that opens a warehouse; the Tree House sets FLAG[7] alone |
| ItemType | ItemType | INDEX[0,1] | ItemType composite enum, built from the INDEX pocket even for Raid and Mount items |
| ItemValidTime | Int64 | DATA[13] (amulet, costume, weapon or wing skin, mini pet), DATA[3] (amulet) or DATA[4] (speed booster) | Expiration duration in seconds; DATA[13] and DATA[4] are the usage time in hours. The 30-day warehouses and masks come from a table |
| LevelJobMinimum | Byte | DATA[varies] | Minimum job level to use/equip |
| LevelMinimum | Byte | DATA[varies] | Minimum level to equip/use, per-ItemType |
| LightResistance | Int16 | DATA[9] or DATA[17] | Light resistance; DATA[9] on fashion pieces, DATA[17] on specialist cards |
| MagicDefence | Int16 | DATA[varies] | Magic defence |
| MaxCellon | Byte | DATA[varies] | Max cellons slotted |
| MaxCellonLvl | Byte | DATA[varies] | Max cellon level |
| MaximumAmmo | Byte | DATA[varies] | Max ammo |
| MinilandObjectPoint | Int32 | DATA[2] (miniland only) | Miniland point value |
| Morph | Int16 | DATA[4] (partner or specialist skin) or INDEX[7] | Morph id: a skin's look, else the item's own |
| Mp | Int16 | DATA[varies] | Mp bonus on equip |
| OnlyForBoundItems | Boolean | BoundItemsOnly | Only works on equipment bound to its user's character |
| OnlyInTalentArena | Boolean | TalentArenaItems | Only works during an Arena of Talents match |
| PartnerSkillSet | Byte | DATA[14] (partner SP only) | Partner SP skill set: the UpgradeType shared by its three partner skills, one more than the raw value |
| RemovesDebuffsUpToLevel | Byte | SpecialPotions | Negative effects up to this card level end on use |
| ReputationMinimum | Byte | DATA[varies] | Minimum reputation tier |
| ReputPrice | Int64 | FLAG[20] + VNUM[1] | Reputation price when FLAG[20] is set |
| RestoresAllHp | Boolean | FullRestorePotions | Potion that fills the HP bar |
| RestoresAllMp | Boolean | FullRestorePotions | Potion that fills the MP bar |
| RestoresPercent | Byte | SpecialPotions | HP and MP restored on use, in percent of the maximum |
| RollsShellOptions | Boolean | ShellOptionRollers | A bet with it gives champion gear new shell options |
| Sex | Byte | FLAG[16] + FLAG[17], or DATA[3] (hair waxes) | Genders allowed, one bit per GenderType: 1=male only, 2=female only, 0=any |
| ShellType | Nullable`1 | DATA[5] (shell only) | Shell kind, which decides the options it rolls |
| SpecialistUpgradeMaterial | SpecialistUpgradeMaterial | INDEX[7] (player SP only) | Materials the SP upgrade window takes, by the card's morph |
| Speed | Byte | DATA[varies] | Movement speed bonus / vehicle speed |
| SpType | Byte | DATA[varies] (SP only) | SP transformation type |
| TransformsOnlyInTimeSpace | Nullable`1 | TimeSpaceSpecialists | Time-space a lent specialist card transforms in only |
| Type | NoscorePocketType | DATA[0] + INDEX[0,1] | Pocket type: DATA[0]==1000 && INDEX[1]==4 -> Mount, else legacy INDEX[0] map |
| WaitDelay | Int16 | DATA[varies] | Cooldown / use delay |
| WaterResistance | Int16 | DATA[8] or DATA[16] | Water resistance; DATA[8] on fashion pieces, DATA[16] on specialist cards |
| Width | Byte | DATA[3] (miniland only) | Miniland object footprint width |
| WornEffect | Int16 | INDEX[7] of an amulet, else AmuletEffects | Effect replayed on the wearer while the amulet is worn |
| WornEffectFollowsClass | Boolean | AmuletEffects | The worn effect is the Swordsman's; the Archer's and the Magician's follow it |

