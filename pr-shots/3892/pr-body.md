Part of #3540

## What changed

The client reads a negative item vnum as a **limited** item: it takes the absolute value and appends its own "(Limited)" text to the name. Limited is a property of each item instance (two copies of the same vnum go out with opposite signs in the traces), not of the item row. NosCore.Packets already carries it as `IsLimited` on every item packet since 53.1.0, and the serializer writes the sign. This PR adds the marker on our side and sets those fields.

- `ItemInstance.IsLimited` (entity and generated DTO), with the migration `AddLimitedItemInstances` adding a non-null `boolean` column that defaults to `false`.
- The flag goes into `IsLimited` on:
  - `inv` at login and `ivn` pocket changes, for every pocket,
  - `stash` warehouse items (personal, partner and family warehouses all build items the same way),
  - `equip` worn items,
  - every `e_info` variant: weapon, armour, accessory, costume, costume hat, amulet, fairy, shell, jewellery, card holder and fairy bead (empty or full).
- `eq`, the appearance broadcast, stays unmarked, which matches the traces.
- Moves, stack splits, warehouse transfers and parcels copy the whole instance, so the flag carries over without extra code.
- A limited stack and an ordinary stack of the same vnum never merge: not when an item is added, not when one is moved onto the other (they swap), and the free-room checks for rewards (`HasRoomFor`) and trades (`EnoughPlace`) count them apart.

No NosCore.Packets change was needed.

## Tests

- `StartupInventoryTests` (+5): a limited costume and a limited main stack are listed as limited in `inv` and an ordinary stack is not; a limited item's `ivn` pocket change and its `stash` item are limited; a worn limited costume hat is limited in `equip`.
- `ItemInfoServiceTests` (+2): a limited costume hat's `e_info` is limited, and an ordinary weapon's is not.
- `InventoryServiceTests` (+4): a limited item does not join an ordinary stack; moving a limited stack onto an ordinary one swaps them; an ordinary stack's room is not counted for a limited item, for rewards and for trades. All four fail without the inventory change.
- Ran locally on the rebased head: `InventoryService*`, `StartupInventoryTests` and `ItemInfoServiceTests` **128 passed, 0 failed**; `NosCore.Database.Tests` `MigrationTests` **1 passed**. The full solution builds with 0 warnings.
- CI on the previous head (before the stacking commit) was green on every test job, the Persistence migration tests and the four end-to-end shards.

## Manual checks

Added "Limited items" under "Item info windows" in `documentation/manual-test-plan.md`. Nothing hands out a limited item yet, so the checks mark one in the database:

- [ ] Log back in: in the costume and main inventories the hat and the stack show " (Limited)" after their names, and the weapon does not
- [ ] With a packet logger, the `inv` lines carry those two vnums negative (`-4115`) and the weapon's positive
- [ ] Right-click the hat: its info window shows " (Limited)" and the `e_info` line carries `-4115`
- [ ] Wear the hat: the `equip` line carries it negative, and the `eq` broadcast seen by a second client carries it positive
- [ ] Move the stack to another slot and split it: both stacks are still limited
- [ ] Put the hat in the miniland warehouse: the `stash` line carries it negative, and taking it back out keeps it limited

## Client check

Tester holds a Wooden Sword (vnum 3) in EQUIP slot 0 and 10 Seeds of Power in MAIN slot 0, both marked `IsLimited` in the database; right-click opens their info windows. Master has no flag to read, so it shows plain names.

![info windows, master vs branch](./compare-info.png)

On the branch both names end with " (Limited)", and the client adds "[Drop], [Transactions], [Sale] False" under them by itself.

One edge case seen on the way: a limited item of vnum 1 (Wooden Stick) goes out as `-1`, which the client reads as an unknown item (red "?" icon, name "item"). No real item of vnum 1 is ever limited, so this is only a note.

<details><summary>Full screens</summary>

1. Master, weapon info:
![master weapon info](./1-master-weapon-info.png)
2. Branch, weapon info:
![branch weapon info](./2-branch-weapon-info.png)
3. Master, main stack info:
![master main stack info](./3-master-main-stack-info.png)
4. Branch, main stack info:
![branch main stack info](./4-branch-main-stack-info.png)

</details>

## Not done

- **Nothing sets the flag yet.** The sources the client's texts name (the champion gear boxes 13480/13481/13816/13817, crafting with limited materials, the "Moritius Obsidian (Limited)" rewards) need data the files and traces do not give: what each box contains per champion level, and a trace of a crafted limited result. Each will set `IsLimited` on the instance it creates when it is implemented. That is why this PR is "Part of", not "Fixes".
- **Specialist cards in holders.** A card put into a holder and taken out again is rebuilt from the holder. Whether the holder takes the card's limited mark (as it does with the binding) is not shown by any trace, so the mark is not carried across.
- **`slinfo` / `pslinfo`** have no `IsLimited` field in NosCore.Packets. No trace shows a negative vnum on them, so nothing is filed against the package.
- **The `stash` type for specialist cards** (equipment type against specialist type, from the issue) still needs a client check and is left as is.

https://claude.ai/code/session_01CUfJ45mDWaDJGrPunqkTHC

---
_Generated by [Claude Code](https://claude.ai/code)_
