<!-- claude-projects-attribution: {"github_login":"erwan-joly"} -->
_Requested by **Erwan** · [project thread](https://claude.ai/code/project/chan_01XzuZn2QdLUPk6NnkwswmAJ?thread=cmsg_01XzuZn2QdLUPk6NnkwswmAJEPM4tHR5AteAXmce9sRtfM)_

Fixes #3943

## What
Adds 39 `Pack` rows to `BoxContents.All`. Each item's English description names exactly what it gives, and each name was matched to the lowest vnum carrying it:

- Costume chests 1468-1478, 1480, 1481 and costume boxes 1517-1532: costume + hat at the stated duration (two description typos resolved: "Emperor Chiapao" is Emperor Chipao 678, "Saint Bernhard Hat" is Saint Bernard Hat 863; "Fairy Hair Band" is Fairy Hairband 897).
- Bag Package 1448 (Extra Large Warehouse, Partner's Backpack, Adventurer's Knapsack, Pet Basket, 30 days) and 1449 (the last three, 10 days).
- Blessing Package 1450/1451: 10x/5x Ancelloan's Blessing and Guardian Angel's Blessing.
- Reward Box 1508: 3x Ancelloan's Blessing, 2x Guardian Angel's Blessing, Partner Medicine, 5x Wings of Friendship.
- Huge Warehouse Chest 13446 → Huge Warehouse (Permanent).
- Sealed Golden Specialist Card Holder 13811, Sealed Pet Bead 13812, Sealed Partner Bead 13813, Sealed Champion Blessing Amulet (Random) 5735 → the unsealed item.

The existing `ItemPackHandler` does the rest (room check, gives every line, uses up the pack).

Left out: NosMall Boxes 1683/1684 (their "Better Fortune Box" matches no item name) and the unnamed duplicates 1797/1854/1857.

## Tests
`BoxContentParserTests` pass (pack mechanism already covered). Needs a parser rerun to take effect: master's parser reports 529 boxes and packs, this branch 568.

## Client test (cloud client, Tester on Chicken Farm Path with a Spring Hanbok Treasure Chest and a Blessing Package (5 Units) in Main)

Double-clicking both items: on master nothing happens and both stay in Main; on the branch both are used up, the chest gives Spring Hanbok (Permanent) + Hogeon (Permanent) and the package gives 5x Ancelloan's Blessing + 5x Guardian Angel's Blessing, with a "You have received" line for each.

| Master | Branch |
|---|---|
| ![](./1-before-equip-nothing.png) | ![](./3-after-equip-costume.png) |
| After double-clicking the chest and the package, the Equip tab stays empty and no message appears | Spring Hanbok and Hogeon arrive in Equip, with a received line for each item |
| ![](./2-before-main-unopened.png) | ![](./4-after-main-blessings.png) |
| Both items are still in Main | Chest and package are used up; 5x Ancelloan's Blessing and 5x Guardian Angel's Blessing in Main |

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_014gSmkTCQ7iustj3HfMxjVz
