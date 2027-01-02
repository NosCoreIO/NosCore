# Manual test plan

Most of what changes in this project is only observable in a running client. Automated
tests cover the arithmetic; this covers the part where a bar moves, a monster walks, or a
skill does what its description says.

Work through the sections that touch what you changed. Tick as you go.

## What runs on every pull request

The end-to-end scenarios in `test/NosCore.EndToEnd.Tests` start the real master, login and
world servers and play the game's protocol against them. They check what the servers send
and store, on every pull request. They do not open a client, so they say nothing about what
is drawn: a check below that is about a bar, an animation or a window still needs a client
even when its packets are covered here.

| Covered without a client | Scenarios |
|---|---|
| Login: handover to the world, a wrong password, the character list, the same account twice | `LoginToWorldTests` |
| The servers refusing to start on a database that is behind its migrations | `StartupTests` |
| Each server's pre-generated message handlers matching what it handles | `GeneratedHandlersTests` |
| Character screen: creating, a name that is taken, deleting, the wait before the slot can be used again, a creation that cannot be stored, a client that never starts the game | `CharacterScreenTests` |
| The map: seeing someone arrive, walk and talk, portals and their delay, the position saved on leaving | `MapTests` |
| Items: what a character carries on entering, dropping and picking up, an NPC shop selling and buying back | `ItemTests` |
| Trade: gold changing hands and stored at once, a declined trade | `TradeTests` |
| Chat: whispers, many whispers in a row arriving in order, a whisper to nobody, a muted account, a game master's shout | `ChatTests` |
| Friends and groups: a request accepted, friend and group messages | `SocialTests` |
| Two channels: the channel list, players apart, a whisper across, one account on one channel | `ChannelTests` |
| Combat: a hit and its `su`, a kill and its experience, a dead monster on arrival, a main-weapon card marking what it hits, the second and third blow of a streak hitting harder | `CombatTests` |
| Families: founding and its conditions, chat on one channel and across two, inviting, leaving, disbanding, dismissing, the notice, the shout, deputies | `FamilyTests`, `FamilyManagementTests` |
| Job level: an adventurer's level that teaches a skill, told in the chat and across the screen before the skill list and the quick bar, while a swordsman learns nothing by itself; an adventurer reaching job level 20 told the class change is open | `JobLevelTests` |
| Family experience: a member reaching level 30, the history lines, the level-up at the bar, what members on both channels are sent, a purchase the new level allows, a level reached from a time-space's reward | `FamilyExperienceTests`, `TimeSpaceRunTests` |
| NosBazaar: listing and its tax, finding, buying, taking back, packages, a changed price, its limits, opening it with a medal while sitting | `BazaarTests` |
| Parcels: a gift taken from its parcel, taken once, thrown away | `ParcelTests` |
| Warehouses: depositing and withdrawing, the pet basket, the family warehouse and its permissions | `WarehouseTests` |
| The bag: moving, splitting and merging stacks, sorting, wearing and taking off, costumes, potions, dropping, destroying | `InventoryTests` |
| Hiding hats for the wearer on the map and on the character list while others see them | `CostumeTests` |
| The bank: depositing, withdrawing and its fee, every limit, a window that is not open | `BankTests` |
| Groups: delayed and repeated invitations, declining, blocking, leaving, disbanding, a full group, a member leaving the world, shared experience | `GroupTests` |
| Fights: a monster hitting back, death and what the dead cannot do, both revivals, range, cooldown and MP, an attack on an NPC, a taunt drawing a monster off another player, a charge sliding its caster, a monster forgetting a target that got away | `FightTests` |
| Sacrifice cast on a friendly player: the card for its target and the one for its caster | `SacrificeTests` |
| Loot: whose a drop is, loot in turn and shared loot, how far a drop can be picked up from | `LootTests` |
| Minilands: entering, friends and strangers, locking, placing and taking away objects, what visitors see, invitations | `MinilandTests` |
| Private shops: opening one and its refusals, browsing, buying, selling out, closing, what both sides keep | `PrivateShopTests` |
| NPC shops: buying and its refusals, a full bag, selling up to the gold limit, refusing a sale that would exceed it, what cannot be sold, reputation prices | `NpcShopTests` |
| Friends and the blacklist: requests, deleting, blacklisting, what a blacklisted player can no longer send | `FriendTests` |
| Raid team invitations: a player blocking group requests or on either side of a blacklist is not asked to join; listing a team calls the other players and their yes opens the board; opening or joining a team for a raid limited per day tells the wins left; a kick asks the leader first, who holds the list of members it can kick | `RaidTests` |
| Whole raid teams: a full team's win rewarding every member, a leader leaving or dropping out, falls and lives, a member coming back after dropping out, a late invite, two teams in the same raid, the marks over a team before and after it starts | `RaidTeamPlayTests` |
| Specialist skins: the skin used up, the look another player sees on transforming, the skin kept after relogging | `SpecialistSkinTests` |
| Score quests: a band's button hands out its quest, a band above the character's level is refused, the button sent to an NPC whose dialog has none is refused | `ScoreQuestTests` |
| Finishing quests: a quest ended by its last kill, items shown to an NPC and kept, a talk quest handed out by a hand-in waiting for its own talk, both item draws of quest 219 waiting for two parcel slots | `QuestCompletionTests` |
| Instant Combat winners receive only the additional specialist points that fit and see no points line at the limit | `InstantCombatTests` |
| Story chapters: a full bag holds the reward and the next step until the player returns with space, the NPC that hands out the next chapter named when one ends, and cleared once it is taken; picking one asks first, and answering Yes mid-chapter says a main quest is underway | `StoryChapterTests` |
| Dialog buttons naming their quest: the Merling's Curse button hands out the quest it names | `NamedQuestButtonTests` |
| The ship to Moritius: boarding from the dialog, the countdown and the landing | `MoritiusShipTests` |
| Sunset Teleport, its five-second bar, landing cell and remaining stack after reconnecting | `MapTests` |
| The place of revival of Act 8: set at Captain Enrico, kept apart from the one of Act 1, reviving there after a death on another map of the act, standing up on open ground beside a wall | `DragonveilRevivalTests` |
| Protection scrolls: the menu a scroll opens away from an NPC, the protected upgrade spending the scroll or its event copy, none of it at the blacksmith | `UpgradeTests`, `GamblerTests` |
| Cards that take or give HP over time: what each pulse changes, and how many times a short burn takes HP | `BuffPulseTests` |
| What others see of a player and their mates: gear, title, icon, hair, class, size, cards, specialist, mount, sitting, hiding, a fall, another channel, a shop and a party, the same for who stood by and who came later | `SeenByOthersTests` |
| Pet food: Gourmet Pet Food eaten (its line and effects) before the pet levels up, and refused five levels under the owner | `PetTests` |

Everything else in this file has no scenario yet. When a change adds a check here whose
outcome is a packet or a stored row, add a scenario for it as well (`test/README.md`).

## Setup

- [ ] LoginServer, MasterServer and WorldServer all start and stay up
- [ ] The banner prints and the character list loads
- [ ] Log in with the account password from a client not started by the launcher: the
      character list loads
- [ ] With a packet logger, log in with a character that owns two NosMates: its `clist` line
      carries exactly 26 pet values, the two mates' skin and monster first (`0.333.0.9.-1…`)
- [ ] Log in on a GM account (`$Help` lists the commands; if it does nothing, the account
      is not GM and none of the rest will work)

Useful commands: `$CreateItem <vnum> [amount] [upgrade]`, `$SetLevel`, `$SetJobLevel`,
`$Teleport`, `$Position`, `$Kill`, `$ChangeClass`, `$Invisible`,
`$SpawnMonster <vnum> <count>`, `$KillMonsters [radius]`.

Avoid `$Speed` while testing movement — it overrides the value the mount and buff paths
compute and will mask a regression.

### Connections

- [ ] Log in, pick a character and play for a few minutes: nothing disconnects
- [ ] Enter the game: the clock window at the top right, above "Channel : N", shows the server's
      time and keeps running
- [ ] Leave the client on the character list for ten minutes, then pick a character: the
      session is still open
- [ ] Stand still in the world for six minutes: the keep-alive holds the session open
- [ ] Open a busy map (many monsters and players) right after login: everything appears
      and the session stays up
- [ ] Close the client while in the world, log back in at once: the character is not
      reported as already connected and loads normally, where it stood when the client closed
- [ ] Stay in the world on one client and log in on the same account from a second client
      (same channel, then the other channel): the first client is disconnected, the second one
      gets the server list and its character loads where the first one left it
- [ ] Change channel: the character still arrives on the new channel, and logging in on the
      account from a second client afterwards disconnects the first one there
- [ ] With two channels and the Act 4 channel running, go to Glacernon from the second channel and leave it again: you are
      back on the second channel, and on another one with room when it has filled up meanwhile
- [ ] On an account with a second factor, type five wrong codes (in the launcher or the game's code
      window, across reconnects): the right code is refused until five minutes have passed, then accepted
- [ ] Set `ConnectedAccountLimit` to 2 in one channel's `world.yml`, keep one client in the world on it and
      open the server list from a second client: that channel's colour has moved off the empty
      one, and the server's other channels still show empty
- [ ] Log in with an account that has characters on the server: the server list shows the server
      as `S1-NosCore (n)`, n being its number of characters; a server where it has none shows no count
- [ ] Change the character's level, job level, hero level and experience, gold, reputation,
      dignity, compliment, SP points, hair, faction, biography and a few game options, move on a
      base map, log out and back in: every value comes back as it was, HP and MP included
- [ ] Raise the level with `$SetLevel`, or finish a quest whose reward is a level: the HP and MP
      bars fill to the new level's maximum at once, without a relog
- [ ] Do it again with Character Info open: attack, defence and hit rate follow at once, and the family window shows
      the new level. `$SetJobLevel 20` as an Adventurer adds the skills learned up to that job level; as a
      Swordsman it adds none

### Character list

- [ ] Wear a weapon, armour, a hat and a fairy, own a pet and a partner, then log out: on the
      character list the character shows that gear, with the pet and the partner beside it
- [ ] Keep a weapon in the bag only: the character list shows the character without it
- [ ] Wear a weapon skin over the weapon: the character list shows the skin, not the weapon
- [ ] Start the game: the inventory is full as it was, after the character appears on the map
- [ ] Start the game in a group with a pet and a partner out: the party panel lists the group,
      the pet and the partner with their bars, as it does after a map change
- [ ] In a party with a partner and a pet out: the partner and the pet stay above the members of the
      party, who keep their own bars. In a party of three, let the second leave: the third stays where they were
- [ ] Stand beside a player who forms a party with somebody on another map: you see them grouped at once
- [ ] With a level 80 character and a martial artist on the account, create another martial
      artist: the client shows "You can only have one Martial Artist character per server." and
      no character is added
- [ ] With a level 80 character on the account, create a martial artist and enter the game: it
      wears the Steel Fist, the Trainee Martial Artist's Uniform and the One-Horse Bronze Token at
      rare 5 and +7, the Equip bag holds the four 30% fairies, the amulet, the glacier stone and the Shining gloves and boots,
      the Main bag 99 Huge Recovery Potions, and the skill window lists the class skills with
      Standard Punch and Side Kick on the basic attack slots, its Training tab the best course of
      each kind, and 140 CP left. Its HP and MP bars are full from the first moment
- [ ] With `AllClassAvailableOnCreate: true` in `configuration/world.yml`, create a Mage and enter the game: level 81
      with job level 80 in NosVille, the story at the first step of chapter 23, reputation 10 000, worn Fair'losue,
      Ray Spell Gun and Ridy'arce at rare 5 and +7, and in the Equip bag the Red Magician and Holy Mage cards at +5
      and level 50, the six champion pieces, the four 30% fairies and the Shining gloves and boots
- [ ] The same Mage wears a specialist card: the specialist bar reads 10,000 points and 50,000 additional ones. An Archer
      created there has 100 arrows in the Etc bag and a Swordsman 100 bolts, all "(Limited)"
- [ ] Skill Info > Training of a Swordsman and an Archer created there: the Swordsman has the advanced Speed Course and HP
      Recovery and Natural Healing; the Archer has the advanced course of every kind, and Natural Healing
- [ ] The same with a Martial Artist: also reputation 10 000 and the story of chapter 23, the Draconic Fist and Mystic Arts
      cards at +5 and level 50, and five champion pieces
- [ ] Create an Archer (Lv. 56) and enter the game: the character stands in Western Krem wearing the Bow of
      Courage, the Scrammer and the Sentinel Look, all rare 5 and +7, the reputation is 10 000, the Ranger and
      Assassin cards in the bag are level 21 and +5, and the story opens with "Set up a NosCamp outpost on
      Mt. Krem!". The worn pieces read "(Limited)". The same for a Swordsman (Katzbalger, Crossbow of Courage, Brave Defender) and a Mage
      (Loon's Wand, Magic Spell Gun, Blue Robe of the Wise)
- [ ] Skill Info > Skill of that new character shows "Remaining CP" 140, whatever its class
- [ ] Character Info of any character created with a class shows the Angels' side, and the ship to Glacernon takes
      it aboard. A new Adventurer has no side until it takes a class
- [ ] Create a Mage with every class open (level 81, job level 80): "Remaining CP" is 140 too, and stays 140
      after logging in again
- [ ] With a character created at level 56 step on a time-space stone for a level below 56: its window shows it as cleared

- [ ] Delete a character and create another in the same slot: the client shows "This character slot can
      be used again once 7 days have elapsed since the character was deleted (168 hour(s) remaining)" and
      the slot stays empty. The other slots can be used
- [ ] Delete a Martial Artist and create another one in any slot: the client shows "You must wait before
      creating a new Martial Artist character (30 days remaining)"

### NPCs after an import

Run the parser on an empty database, and again on a database an earlier parser filled; both
should give the same NPCs.

- [ ] NosVille: the Mimi Mentor at (90, 45) is one NPC, and clicking it opens one dialog
- [ ] Port Alveus Market (map 146): Sarakael, Leika Passage, Isalin, Lilith and the other stall
      keepers all stand on the map, and the minimap shows them
- [ ] The shops, skill shops and teleporters of the NPCs above still open and work
- [ ] Rerun the parser on a filled database: the town teleporter in NosVille takes no gold for
      any destination, as its menu's "(Free)" labels say
- [ ] NosVille's Time Circle (50, 65): Teleport > To Western Krem (Free) carries you to Western Krem
- [ ] Priestess Serizad's trip to Grenigas Temple uses one Rune Piece and says so; without one the
      player stays and "Following item is required: Rune Piece" shows
- [ ] The champion area tower does not answer a player without a champion level; the volunteers'
      guard asks for champion level 60 and 25 000 gold
- [ ] Once a capture of the trip has been parsed: the Land of Life entrance (dialog 552) takes a
      champion of level 30 to the Land of Life, 60 to the Advanced and 80 to the Expert one, for
      free; a champion below the level is told "You must be champion level 30 (60, 80) or above to enter
      this region." with that land's own level, and one above 64 (82, 90) that their level is too high
- [ ] After a re-parse, below champion level 10 the ship to Moritius does not leave with you, below 60 no way leads to
      the invaded Western Mine or the Undercity (265 to 283), and below 80 none to the dimensions (293 to 307): each
      names the level. A player already inside walks through the area's portals at any level
- [ ] At the Land of Life entrance without a family: "Only family members can enter the Land of Life." and you stay
- [ ] In an even hour of the server's clock (12:xx) a family member gets in; in an odd hour (13:xx) nobody does, and
      kills inside give twice the experience
- [ ] "Check Remaining Land of Life Time" writes "Remaining Land of Life Time: 120 min." in the chat, and less after some
      minutes inside
- [ ] Set `LandOfLifeMinutes` to 119 in the database and stay inside for a minute: "You must leave the Land of Life as
      your time has run out.", you land beside the portal, and going back in is refused until the next day
- [ ] A teleportation stone that leads across its own map (vnum 856) shows a five-second bar when
      talked to, and the bar running out carries you and your pet to its destination cell
- [ ] Step on the portal of Ancelloan's Will 3 (65, 246): you land on the deck of the Airship, the
      Airship Captain stands on it and you can walk around
- [ ] Where the packet.txt places them in Dragonveil, open Captain Enrico's Rainbow Shop, Ain, the Quartermaster,
      the Rancher and the Transport Supervisor: each sign shows a name, never "NONAME", and the shops that sell list their stock
- [ ] Where the packet.txt places them, Elias and Eldin in Tart Hapendam, Fisherman Wade, Chef Terry, the
      Raid Token Manager, the Shell Master and the Undercity traders open their shop: what they sell can be
      bought, and their crafting tabs list products that can be made
- [ ] Where the packet.txt places the Guard in Tart Hapendam, stay beside him: he walks around, leaves after about
      85 seconds and is back 4 seconds later somewhere else inside the walls
- [ ] Pet Trainer Lucy's shop opens with nothing for sale, and its cooking tab still lists a recipe

### Quests after an import

Run the parser twice on the same database, or once on a database an older parser filled
several times.

- [ ] Take quest 1510 and talk to Guard Sam: the quest completes and the next one is offered
- [ ] A quest with several objectives lists each objective once in the quest window
- [ ] With all five main quest slots taken, take another main quest from an NPC: the chat and
      the centre of the screen say "You cannot accept any more quests." and the quest window is unchanged
- [ ] Take Priestess Serizad's daily quest (5514), meet its goal without claiming the reward, then press
      "Daily Quest" and "Yes, I understand." again: the quest window still holds one copy of it
- [ ] At level 90, talk to Mimi Mentor in NosVille and open the page with Lord Cuarry's letter: its
      button hands out To the Front (4530)

### Story chapter deliveries and rewards

Update all worlds together. An older world can skip a reward when the bag is full.
Once it saves the next step, updating again cannot recover the skipped reward.

Before release, prepare a fallback build of the previous version. Rebuild it with the
following files from the update under `src/NosCore.GameObject/Services`.

- `QuestService/IScriptRunRewardService.cs`, `QuestService/ScriptRunRewardService.cs` and `QuestService/StoryScriptService.cs`
- `InventoryService/IItemDeliveryService.cs` and `InventoryService/ItemDeliveryService.cs`

Run the updated `ScriptRunRewardServiceTests` and `StoryChapterTests` on that build.
Check that a full bag leaves the step open and that signing back in with space pays once.

For a rollback, stop every world and wait for saves to finish. Save the following as
`check-runs.sql`. Replace `game_db` with the game database name and run
`psql -X -v ON_ERROR_STOP=1 -d game_db -f check-runs.sql` before starting any older world.

```sql
DO $$
BEGIN
    IF EXISTS (
        SELECT 1
        FROM "Character" c
        JOIN "ScriptRunReward" r ON r."ScriptId" = c."CurrentScriptId"
        WHERE c."CurrentScriptId" IS DISTINCT FROM c."RewardedScriptRunId"
    ) THEN
        RAISE EXCEPTION 'Unpaid story run. Use the world build that keeps the reward check.';
    END IF;
END $$;
```

Only start the original build if the command succeeds. On any failure use the tested fallback
on all worlds. Offline players can then collect their rewards when they return. Repeat the
check with worlds stopped before removing the fix.

- [ ] Talk to Flake the Snow Fairy about Bigfoot and answer "Oh, wonderful. I'll do that.": The Search for
      Bigfoot appears in the quest window
- [ ] Die while a story talk is open, then close the talk before reviving: the story goes on to its next
      step, and no relog is needed
- [ ] On quest 1598 (Suspicious Guard) talk to the NPC carrying only some of the five items: the items
      carried are taken, the chat says "<item> delivered to: n/m" for each, the quest window counts
      them and no dialog opens; a later talk with the rest completes the quest
- [ ] On quest 1615 (Rival) each Mandra flower picked up says "<item> collected: n/3", and the third
      completes the quest and hands out quest 1616 without a talk
- [ ] On quest 1621 (Rival, chapter 4) a red arrow points at Jerico in Sunny Meadows; once Jerico is talked
      to, the arrow is gone while the hunt that follows runs
- [ ] Win a story time-space such as quest 1630's, leave the game before taking the reward and come back: no red
      arrow points at the time-space, before or after the reward is taken
- [ ] On quest 1736 (chapter 11) the quest window counts the Holy Branch as 0/1; harvesting it from a
      Sacred Shrub on Fernon Temple 1 says "<item> collected: 1/1", completes the quest, keeps the
      branch in the bag and hands out the next story quest
- [ ] On quest 3078 (The Death of the Kenkos, chapter 15) harvest the object 869 on map 5 for its
      item (1180): the objective goes from 0/1 to 1/1 and the quest completes
- [ ] On quest 5023 (Defence of the Harbour) use the Bag of Poisoned Prickly Pears with nothing selected:
      the quest stays open. Select a Bag of Prickly Pears (1264) on map 173 and use it again: the quest
      completes and hands out the next one
- [ ] Claim quest 1600 or 1601 from the quest window: the reward window shows the experience, job
      experience and level icons without numbers; a gold reward still shows its amount
- [ ] Play the tutorial from its start (or put a character without the beginner courses on script 1
      step 171): run 4 teaches the four beginner courses, the chat shows one yellow "Learned ..." line
      per course and the centre line says the basic skills were learned. Later runs hand over Strong
      Hit, the Adventurer's Uniform, the Wooden Sword, Spinning Hit, the Adventurer's Shoes and the
      Delicious Lunch with their own lines; relogging on the same run step gives nothing twice
- [ ] Start chapter 1 step 369 with a full Equipment bag. The inventory-full line appears and the
      conversation at step 370 waits. Equip an item to free a slot and sign in again. The Adventurer's
      Uniform arrives once and the conversation starts
- [ ] With the bag full and 20 parcels waiting, claim a quest whose reward is an item: a box says there is
      no space in the inventory and postbox, and the quest stays in the quest window. Free a slot and claim
      it again: the reward window opens and the item is in the bag
- [ ] Claim quest 219 with every bag full, no room on stacks and only one parcel slot free. Both item
      prizes must wait. Free a second parcel slot and claim again. One item from each draw arrives
- [ ] Capture the pet of quest 1513 and finish it: the story takes you to your own Miniland by itself, with
      your pet beside you, before the talk about the Miniland starts
- [ ] Play the story past step 703 (run 15) at level 9: you reach level 10 with no experience, full HP and MP and
      the level-up line. Steps 1145, 1290, 1500 and 1660 raise the level and the job level, step 1950 only the job level
- [ ] Change class before step 1950 (quest 1550) and play past it: the job level stays what the class has reached
- [ ] On arriving in the Miniland for the first time (script 1 step 545, a five second pause) the story goes
      on about five seconds later, not ten, and sitting down or walking to an object answers all along
- [ ] Win time-space 4 for quest 1526 and play on without pressing its Rewards button: taking quest 1527 pays the
      1,000 gold by itself, the quest window shows 1527 alone, and the story goes on past quest 1535.
      A character already past it is paid on login, and one that logs in after finishing the quest its story
      waits for goes straight on
- [ ] Play the tutorial past the Dander hunt (quest 1504): the second "Conversation with Calvin Coach"
      (quest 1998, script 1 step 192) appears in the quest window, and each later talk with Mimi Mentor
      (quest 1999) is handed out again too
- [ ] On quest 1560 (Hunt Vampie, chapter 2) walk to the quest giver at Mine Plains 146,126: a Vampie
      appears next to you and attacks; killing it completes the quest. Stand there without the quest,
      or after the kill: nothing more appears
- [ ] On quest 1563 (three Vampies at Mine Plains 52,86) stay next to the quest giver and shoot each Vampie as it
      appears: all three are drawn and can be targeted, however fast the next one follows the kill
- [ ] On quest 1586 (four Underworld Devils per wave) kill the wave next to the quest giver: about four seconds
      later the next wave of four appears, until the count is reached; a wave still alive holds the
      next one back
- [ ] On the same quest hit the wave with an area skill (Swordsman: Blow Wield) while standing next to the quest
      giver: only the devils are struck, and the next wave still comes about four seconds after they are dead
- [ ] On quest 1655 (Whirl of War, chapter 6) click the Broken Red Plate at Mount Krem (5) 102,154 carrying the
      Magic Powder: the powder is taken and the quest completes; without it nothing happens
- [ ] On quest 5499 (The Burning Sword, chapter 23) talk to Priestess Serizad in Aster Temple (179) carrying the
      Raid Seals of Kertos and Valakus: the quest completes and both seals stay in the bag; without them
      the quest stays open

### Quest counts and links from quest.dat

- [ ] Take quest 703 (Destroy Undead!, hunt range 32-42) a few times on fresh characters: the quest
      window asks for a count between 32 and 42, not always 32; the count stays the same after a relog
- [ ] Take one of Malcolm Mix's collection quests (1100-1139, range 10-15): the count asked is between
      10 and 15, and talking to him with that many hands them in
- [ ] The Training Uniform of quest 1500 and the Wooden Stick of quest 1502 arrive at rarity 2 (their names
      start with their rarity word)
- [ ] Take a tutorial quest whose target is "0 0 0" (quest 1500): no target marker is sent
- [ ] As a Mage, finish quest 4853 (The Open Dimensional Portal): quest 4878 (Travel to Britain!) is
      handed out; a Swordsman gets 4854, an Archer 4866 and a Martial Artist 4890

---

### Harvesting map objects

- [ ] Open a harvestable object (the well in NosVille, with an Empty Bottle): a six second bar runs, then the item comes
      into the bag, "You have received" shows in the middle of the screen and in chat, and the
      object stays standing
- [ ] Open the same object again straight away: a new bar runs and gives another item
- [ ] A Blossom Tree gives two harvests in 30 seconds: at the end of a third bar the message says to try again in so many
      seconds and nothing comes, until 30 seconds after the first one. The limit is the object's own, so
      another tree still gives, and a second player is refused at the same tree
- [ ] A harvest that misses its chance says the attempt failed and gives nothing
- [ ] Each object's bar lasts its own harvest time: a Blossom Tree 4 s, a Big Red Flower 5 s, the
      NosVille well 6 s, a deeper well 12 s
- [ ] Open the NosVille well without an Empty Bottle: "Following item is required: Empty Bottle" shows
      and no bar runs; with bottles, a harvest uses up one bottle and a failed attempt keeps it

## Movement

### Walking pace

The server allows each walk packet only once the time since the last accepted one covers the
cells it moves, at 2500 / speed milliseconds a cell with some slack. That rate is the one the
walk check has always assumed; it has not been timed against a client, so this section is what
confirms it. The server log line `walk dropped` names every refused packet.

- [ ] Walk across a large open map by clicking far ahead, then by holding the mouse down, for a
      minute each: the character never snaps back and the log shows no `walk dropped`
- [ ] Do the same on a vehicle, and with a speed buff active: no snap-back
- [ ] Let a speed buff run out, or dismount, in the middle of a long walk: the walk carries on
- [ ] On a laggy connection, use a mount in the last step of a walk: once the bar has filled, the character rides
- [ ] Click a monster to attack it while riding: nothing is cast and no MP goes, and the next attack after
      dismounting works straight away
- [ ] Use a Speed Booster (5119) on foot: "Can only be used if you are mounted." shows in yellow in the
      chat and the booster stays in the inventory
- [ ] Walk with a second client watching: the walker moves smoothly on both screens and stops on
      the same cell on both
- [ ] Walk along and around walls, through doorways and round corners: nothing is refused
- [ ] In the Mine Plains (map 3), stand at (165, 127) and click the ground at (166, 135): the character slips
      between the two blocked corners at (164, 129) and (165, 130) and is not pulled back
- [ ] On a laggy connection (throttle the client's network), walk for a while: no snap-back, not even
      after the connection hung for three seconds. Where players fight or compete, a pause longer
      than half a second may put the character back
- [ ] Cast skills while walking: the casts land and the character is not pulled back
- [ ] Not verifiable from a stock client: packets sent faster than the character walks, or to a
      cell behind a wall, are refused and the client is put back on the server's cell

### NosMates changing map with their owner

- [ ] With a pet out, invite a player to your party, then leave it: the pet's bars in the party panel stay full both times
- [ ] With a hurt pet and partner in the team, walk through a portal: both stand beside you on the
      new map, and their bars in the party panel and above their heads keep the HP they had
- [ ] Give a pet a buff (a partner skill or a potion card), change map: the buff icon is still on
      its party panel entry and runs out at the same time
- [ ] Use a pet skill, change map at once: the skill stays on cooldown
- [ ] A watching second client sees the mates leave the old map and appear beside you on the new one
- [ ] In your Miniland, the mates outside the team stay there when you leave

### Arriving on a map

- [ ] Walk left or right through a portal: on the new map the character and its mates face the
      screen, and a second client sees them facing the screen too
- [ ] With a second client watching, walk onto its map: you appear without the yellow summon circle.
      Log in there: the circle plays
- [ ] Arrive on a map full of monsters: they are simply standing there, none plays the summon
      animation; a monster that respawns while you watch still does
- [ ] Drop an item, leave the map and come back: it still lies there and can be picked up
- [ ] With a second client standing beside a drop, let it pick the item up just before you click it:
      your character stops trying to reach it, and the packet log shows `cancel 1 <item> -1`. Picking
      up gold that is still there sends no `cancel`
- [ ] Stand in NosVille by Slugg's shop for a minute: Slugg stays at his door, while the villagers
      who walk about still do

---

## Combat

### Worn equipment contributes to stats

- [ ] Naked, open the stat window and note min/max attack and the three defences: they are
      the level and class values, not zeros
- [ ] `$CreateItem` a weapon and an armour, equip both
- [ ] The stat window changes as soon as each piece goes on, and again when it comes off,
      and the numbers include the piece's own values
- [ ] Level up with the window open: the base attack and defences go up
- [ ] Naked, compare a swordsman, an archer and a mage of the same level: each has its own hit
      rate, dodge and three defences, and the ranged defence and ranged dodge differ from the
      melee ones where the class tables differ
- [ ] Hit a monster before and after equipping — the damage is visibly different
- [ ] An upgraded piece (`$CreateItem <vnum> 1 <upgrade>`) contributes more than a +0 of
      the same vnum
- [ ] Transformed into the Ninja card with a water fairy, hit a monster, then wear wing skin
      4442 ("+20 to the equipped fairy's element") and hit again: the second hit is higher
- [ ] As a transformed Ninja, let a monster hit you and cast Blade Protection (the fifth skill) just before its blow:
      the blow shows as a miss, HP does not move and Improved Charging appears among the buffs. The next attack that
      lands is critical and Improved Charging goes away; an attack that misses leaves it
- [ ] With an elemental SP and a fairy of its element, use the same elemental skill on a low-level
      monster and on a high-level monster of the same element and resistance: the high-level one
      takes less only by its extra defence and the level gap, not by a multiple of them, because
      the target's defence only cuts the physical share
- [ ] In heavy armour, let a neutral monster and an elemental monster of the same level, both below
      level 45, hit you: the neutral one does 1 to 5, the elemental one still does visible damage,
      which moves by a few points from hit to hit
- [ ] Let a melee or ranged monster of your level hit you, then one 25 levels under you: both miss at least one
      time in ten, and the weaker one misses more than half of its swings when your dodge is no lower than
      its hit rate
- [ ] In heavy armour with no resistance, let the same elemental monster hit you at its own level and again
      40 levels above it: the elemental damage is lower the second time
- [ ] Let an elemental monster with a neutral skill hit you (a fire monster such as 33 with skill 402): the
      skill does the monster's elemental damage too, as its normal attack does
- [ ] Let a dark monster's fire skill hit you (244 with skill 431): it deals fire damage, with the skill's 800
      fire points on top, so it hits far harder than its basic attack; only your fire resistance lowers it
- [ ] Weaken a dark monster that takes bad effects and has the same fire skill (278 with skill 431) with skill
      1132, whose card 586 lowers every element by 10 for 10 seconds: its fire skill hits for a little less, and
      as before once the card is gone
- [ ] Let a melee monster with a magic skill hit you (469 with skill 508): the skill uses 30% of its attack, so it
      does far less than its basic attack
- [ ] With items imported by the current parser, untransformed and with no maximum HP effect
      active, wear the Hellhound Necklace (331), "Maximum HP is increased by 100": the maximum
      HP in the character window goes up by exactly 100
- [ ] With items imported by the current parser, wear the Winter Wonderland Costume (8928) and Hat
      (8930): the character walks one step faster than with either piece alone, and attacks now and
      then put Magical Snowflake on you. Take the hat off: both stop
- [ ] In the same set, keep shooting one monster with others within 3 cells of it: about one hit in
      twenty also deals half its damage to each of the others
- [ ] Wear the Ice Witch Hat (4534), Costume (4536) and Wings (4538) and let a strong monster hit you:
      about one hit in ten gives back 3% of your maximum HP. Without the wings none does
- [ ] As a martial artist, wear any fairy (Fire Fairy 800): it goes on like it does for the
      other classes
- [ ] Wear a Blessing Amulet (282) and gamble a weapon's rarity three times: the amulet is gone
      after the third use; a Double Use amulet (498) after the second
- [ ] With an Amulet of Betting Protection (Weapon) (257) in the bag and no amulet worn, gamble a
      sword until a gamble fails: the sword stays, "Item survived" is shown, and the amulet is gone
      after its third failed gamble. The Equipment one (258) does the same for armour only
- [ ] Wear an Amulet for Improving Fixed-Level Weapons (260) and upgrade a fixed weapon: it is
      upgraded, and a fixed armour is still refused; the Amulet of Reinforced Equipment (261) is the
      other way round
- [ ] With items imported by the current parser, look at a Wooden Stick (1) in the inventory: its
      critical damage reads 70 %. Equip it and open the character window: the critical damage
      there goes up by 70 too, and comes back down when the stick is taken off. A wand shows none
- [ ] Log in wearing Joseon Naval Armour (8831): the Sea Dragon's Ritual icon is in the buff bar.
      Take the armour off: the icon goes. The other champion pieces whose description says "Provides
      a 100% chance to receive" (8829, 8833, 8835, 8850, 8853, 8856) do the same with their own card

Both the item model and the instance count. A +0 and a +10 of the same vnum giving the
same damage means only one of the two is being read.

### Natural regeneration

- [ ] Below max HP and MP, standing out of combat: HP rises every 2 seconds, MP every 4 seconds
- [ ] Sitting (rest): HP rises every 2 seconds, MP every 4 seconds, both by more than standing
- [ ] A hit stops standing HP regeneration for 4 seconds
- [ ] A team pet or partner below max HP, with its owner standing out of combat, regains the owner's own standing
      amount every 2 seconds (MP every 4 seconds); with the owner sitting it regains 20
- [ ] A mate that attacked or was hit, or whose owner attacked or was hit, in the last 4 seconds regains nothing
- [ ] In the level 18 time-space (8), the guard's bar rises by 1 % every 2 seconds after the imps hit him, also
      while he fights and after he joins you; a damaged monster stays at its HP however long you wait
- [ ] Eating a meal (food, not a snack) while standing sits the character down and uses the meal up
- [ ] A meal used on a mount says "You can only use HP and MP potions when mounted.", the rider stays
      mounted and the meal stays in the bag; a Wing of Return or a refiner does the same
- [ ] HP and MP potions, snacks and the Speed Booster work on a mount
- [ ] Press the specialist button on a mount: the transformation bar fills, then you stand on foot as the
      specialist; mount again and press it: "Not possible while mounted."
- [ ] A meal used within 3 seconds of an attack does nothing and stays in the bag; once that time is over it sits the
      character down
- [ ] Target Ginseng (284) and fight it: its recovery costs 30 000 MP, then its MP bar gains 2 % every 2 seconds,
      also while you hit it; its HP gains nothing. An ordinary monster's MP stays where its skills left it

### A player's hit on a monster

- [ ] A level 30 swordsman wielding a +0 Short Sword (1), untransformed and with no buff, hits a
      level 1 Baby Dander with the basic attack: every non-critical hit is between 108 and 116
- [ ] A naked adventurer's hit is its stat window's attack plus 15, less the monster's defence,
      plus the level gap: no further flat bonus on top
- [ ] With skills imported by the current parser, a mage's basic attack (260, "magic attack +60")
      hits 60 harder than the same mage's attack with a skill that carries no attack bonus
- [ ] A level 90 mage wearing Robber Gang's Shining Robe (4020, "magic attack +100") hits a
      defenceless monster about 100 harder with the basic attack than the same mage in another
      robe. A "melee attacks increased" buff does not change a mage's magic hits
- [ ] Upgrade the weapon from +0 to +5: the damage goes up by a share of the weapon's own attack,
      not of the whole attack
- [ ] Hit a defenceless monster with the same weapon at +10, then at +11, +12 and +13
      (`$CreateItem <vnum> 1 <upgrade>`): each step past +10 hits harder than the one before,
      instead of the damage stopping at the +10 value
- [ ] A critical hit adds its bonus on top of a normal hit; the level gap is not multiplied
- [ ] A Martial Artist's Fluid Reload and Power Charge (card 8715) grow with the token in the
      secondary slot and not with the fist; Sonic Rush (card 911) with the bow,
      and Ocean Slash (card 8890) with the dagger
- [ ] With a weapon of a wide range, critical hits stay in the upper half of it: a 100 to 1,100
      sword's never fall near the damage a 100 roll would give
- [ ] With a weapon that has a chance to raise attack power, attack a monster with a lot of defence: when
      the effect goes off, the hit gains that share of the whole attack, not of what is left after defence
- [ ] A level 30 swordsman with a +0 Crossbow (68) fires Crossbow Shot at a level 30 Baby Dander
      from range: every non-critical hit is between 132 and 137
- [ ] A level 80 swordsman holding a Beginner's Sword (18) and a Ballista (761) fires Stun Shot (298)
      at a level 1 Baby Dander: it hits about 200 harder than the basic attack, because Stun Shot
      fires the crossbow
- [ ] The same swordsman fires Taunting Shot (230) at the Baby Dander: no damage number appears and its
      HP bar does not move, as for every skill that only puts a debuff on its target (Provoke, Sleep,
      Intimidate)
- [ ] Every hit, a monster's on a player included, draws the skill's impact on the target, not
      only the damage number
- [ ] Hit a monster with a class skill, then again once its upgrade is learned: the impact
      changes with the upgrade
- [ ] As a Martial Artist who knows "Increased Range" (1562), cast Shockwave (1533) from 8 cells away: it
      hits. Without the upgrade it only reaches 4 cells
- [ ] Cast a ranged skill several times at a monster that is wandering away: every cast goes off, none is cancelled
- [ ] As a Mage, cast Energy Bolt (260) before and after learning its upgrade 370: it is free without it and
      takes 5 MP with it
- [ ] As a Mage, cast Energy Bolt (260) at one of two monsters standing on the same cell: both take a hit, and a
      monster on the next cell does not until "Range" (371) is learned

### What a monster's data shows

- [ ] Target a champion monster (Nezarun, a Purified hero): its window shows its champion level next
      to its level
- [ ] Kill a monster with a death effect (a Neil's Patrol Bomber, a Bomber Mummy): the effect plays
      where it fell; an ordinary monster plays none

### Monsters killed by a number of hits

- [ ] Hit an Exterminator Bushi (2611) in Moritius with anything, a basic attack or your strongest skill,
      critical or not: every hit shows the same number and takes a 28th of its bar. A pet's hit takes
      as much as yours
- [ ] A Red Jelly (2606) there dies in 12 landed hits; one that misses takes nothing
- [ ] Every hit on a Broken Seal takes a 30th of its bar, on a Guardian Stone a 50th
- [ ] An ordinary Red Jelly outside Moritius still takes the damage you deal

### Effects that grow with level

- [ ] As a level 90 character, give a level 20 pet or party member an attack buff that grows with the
      level: their hits rise by the value times 90, not times 20
- [ ] A low monster's weakening effect takes little from a level 90 character

### Missing a monster

- [ ] With a melee or ranged skill, hit a monster of your level or below whose dodge is under your hit
      rate: about one blow in ten misses. One ten levels above you is missed 20 points more often, and
      none more than six times in ten
- [ ] As a Swordsman, a better crossbow makes every ranged skill miss less, a better sword does not

### Attacks weakened by the weapon's upgrade

- [ ] Hit Mother Cuby (282) with a +8 weapon and then with the same weapon at +9: the +8 one loses 60 % of its
      attack before her defence, the +9 one loses nothing. Your level does not matter
- [ ] With an elemental skill and a fairy, the elemental share is the same with both weapons

### Armour upgraded further than the weapon

- [ ] Hit a monster with +10 armour (a level 70 one, 1500) with a +0 weapon and with the same weapon at +10:
      the +0 one loses twice the defence of the monster's armour, not twice its whole defence
- [ ] Let a monster with a low weapon upgrade hit you in +0 and in +10 armour: only the armour's own defence
      counts more, the rest of the defence in your character window does not
- [ ] With a +0 weapon, a card that lowers your attack level does not change your hits; with a +5 one it does

### Pets and partners hitting monsters

- [ ] Let the same pet hit a level 44 monster and one of level 70 or more with about the same defence: the
      second takes about 350 less per blow, and never less than 1 to 5
- [ ] A pet's critical hits come from the upper half of its attack, so the weakest one is well above its
      weakest ordinary hit

### Where a monster comes back

- [ ] Kill the same wandering monster (a Dander on NosVille's fields) several times and watch it
      come back: each time on a random open cell up to five cells from its spawn point on each
      axis (the same cell twice is possible), then it drifts back toward that point as it wanders. It never
      comes back on the far side of a wall or fence, where it would be cut off from that point
- [ ] Kill a monster that never moves (a Mandra or a training dummy) several times: it comes back
      on exactly the same cell every time
- [ ] On Fernon Outpost (map 5) stand at (91, 160) beside the big tree: the Koaren Sword Fighter
      recorded inside the trunk at (89, 163) starts on the open ground next to it, wanders and
      comes to fight, instead of standing in the trunk for good
- [ ] Go to (11, 55) on map 101: the Death Knight (601) stands around there, not at (65, 36) among the other monsters.
      Re-run the parser first

### The pace of a monster's blows

- [ ] Stand still beside a Happy Miner (105) and let it hit you: sometimes it strikes again as soon as it can, more
      often it waits one second longer, now and then two or more
- [ ] A Flame Butterfly (371) strikes at an even pace, without those waits
- [ ] Stand right beside a Seedle (31): it only strikes. Step three or four cells away: it uses its long-range skill
- [ ] Stand right beside Belial's Witch Queen (2706) on map 2648: her long-range skill (673) comes about as often as its
      cooldown allows, between her plain blows
- [ ] In the last room of the Dark Castra raid, let her big area blow (439) hit you: right after its number a second
      one follows, 70% of the HP the blow left you, and the HP bar drops by both
- [ ] Let a Mini Castra (600, map 44) hit you with the same blow: your HP bar drops twice, first by the blow and then by 70% of what that left. The number of the share pops up at once, that of the blow when the spell lands.
      Under a card that blocks the blow whole, neither takes HP
- [ ] Attack a Hard Pii Pod (47) in NosVille Meadows with the basic attack until it breaks: it never strikes back,
      and only the Piis that come out of it do

### A hostile monster noticing a player

- [ ] Walk up to a hostile monster that is not fighting: the moment it turns on you an
      exclamation mark shows over its head, once, and not again while it keeps fighting you
- [ ] A second client standing nearby that the monster did not notice sees no mark
- [ ] Enter the Deep Cave from Western Krem and stand still at (6,8) for 15 seconds. The Earthworms at
      (10,4) and (11,13) show the exclamation mark but neither strikes through the rock.
      Walk to (9,9) and wait. Only the Earthworm at (10,4) starts striking.
- [ ] In the Deep Cave stand at (27,27). The Earthworm at (22,27) notices you but cannot strike.
      Step out to (24,25) and let it strike, then return to (27,27). It starts no further attacks from behind the pillar.
- [ ] Walk up to a hostile monster with a pet or partner out, so that the pet comes nearer to it than you: the monster
      goes for the pet without either of you having hit it, and you see the exclamation mark
- [ ] Let a hostile monster hit you for a full minute without hitting back: it keeps attacking
      you all along and the mark does not show again

### A monster chasing and walking home

- [ ] Let a hostile monster notice you, then walk away from it: it follows at a run, visibly
      faster than it wanders, its sprite moving smoothly cell by cell rather than jumping onto you
- [ ] Watch from a second client: the chaser moves at the same pace on both screens
- [ ] Outrun it without hitting it: once it turns back it walks home at its ordinary pace and
      stops somewhere around its spawn, not necessarily on one exact cell

### Act 4 Angel and Demon Guardians

- [ ] As an angel, walk up to an Angel Guardian (679): it does not turn on you, and you cannot attack it
- [ ] As a demon, walk up to the same Angel Guardian: it notices you and shoots; a Demon Guardian (680)
      does the same to an angel
- [ ] The Angel Ice Attacks (972, maps 134 and 151) shoot demons only and the Demon Ice Attacks (973, maps 134 and
      152) angels only; you cannot attack the ones of your own side
- [ ] In Bitoren Tundra (134), at 125, 45, Libel and Harpago stand side by side and fight each other without end.
      Neither hits a player of either side, and both keep nearly all of their HP
- [ ] Build a base camp on Act 4, stop that channel and kill monsters as an angel on an ordinary one: its log stays
      free of errors about the stored war, and the camp and the sides' percentages are back when Act 4 starts again

### Experience from a kill

- [ ] Wearing a specialist card, double-click a Specialist Card of Experience (5502): "The experience values
      have been increased to 100%", transformed the experience bar fills, and the next kill raises the
      card's level. A second one straight away is refused with "already at 100%" and stays in the bag
- [ ] Transformed with a specialist card of level 20 or more, kill a monster of your level, then one
      20 levels below you: the card's bar moves about a tenth as far on the second kill
- [ ] At level 93, kill a level 83 monster on an Act 6 map (229): your experience bar gains all of its
      experience. On a map of an earlier act a monster 10 levels below you gives a tenth of it
- [ ] In a party, let one member die and leave them unrevived, then kill a monster with another member:
      the dead member's level, job and hero bars do not move; the living members get the same share as
      with the dead member alive
- [ ] In a party of two of the same level, one with many more champion levels, kill a monster together:
      the one with more champion levels gains more experience (champion 80 beside champion 10 at level
      99: 57 % and 43 % of the kill)
- [ ] In a party, let one member die: their HP bar in the party panel keeps a sliver (1 %) instead of
      emptying, and their MP bar stays where it was
- [ ] In a time-space, stay in the first room while a party member kills a monster in the next: your bars
      move as if you stood beside them, and theirs move by their share only
- [ ] Let your pet or partner kill a monster of your level on its own, without hitting it yourself: your
      experience and job bars move as much as when you kill the same monster alone. Whatever it drops
      belongs to nobody

### What a kill drops

- [ ] After a re-parse, kill Sea Sand Scorpions (1010) on the desert maps many times: they drop
      items 2394, 1878 and 2347 now and then, and never an empty stack of item 4030, which their
      data row lists with an amount of 0
- [ ] After a re-parse, fight in Heaven's Gate, Hell's Gate, the ruins behind them and Celestial Lagoon:
      about one kill in twenty leaves the diary the quests of that side ask for (5880, 5881, 5866 or 5872),
      and gems (2446) fall now and then
- [ ] After a re-parse, walk from Heaven's Gate (map 229) into the ruins: you arrive on map 2600, whose way back leads
      to Heaven's Gate again. The other ways into the ruins, on maps 232, 233 and 236, lead to 2601, 2603 and 2604
- [ ] After a re-parse, kill Crazed and Brainwashed Crusaders (2566, 2567) on Ancelloan's Will: Prayer Notes
      (5864) and Rosary Beads (5865) fall now and then, about one kill in twenty each, and quest 6113
      takes ten of each
- [ ] Beat Glacerus: every raider gets one Glacerus' Mane (2523) besides the box, and 2 400 reputation;
      Grenigas, Zenas and Erenia pay 2 700

- [ ] After a re-parse, kill many monsters on the Polluted Path (2640): besides their own items they drop common
      loot such as item 1012, and two or three at once of items 2410, 2411, 2416 and 2417. In the
      Celestial Spire item 2407 takes the place of item 2410
- [ ] After a re-parse, kill many monsters around Dragonveil (2701 to 2712): common loot such as item 1012 falls, and
      Dragon Gems (2630) now and then. In the Land of Life (2750 and 2751) souls (2283 to 2285), cellons (1023 to 1025),
      Dragon Gems and Runic Dragon Powder (2660) fall too. On the Act 9 maps (264 to 283) and the Act 10 maps (293 to 307, not 299)
      the common loot falls besides each monster's own items
- [ ] After a re-parse, kill many monsters in the desert (maps 171 to 176, 178, 180 to 189, 193, 194, 197 and 198): Sea View Gloves (4038)
      and Boots (4043) fall now and then. On maps 191, 192, 195 and 196 the Black Stone Leather pair (4039, 4044) falls instead,
      with crystals (2357 and 2360, or 2359) and, on 191 and 192, pumpkin stones (2367 to 2369)

### A monster's mana

- [ ] Let a Seedle (31, 31 MP) fight you and target it: once it has cast its skill (30 MP) its
      MP bar reads 1/31, and it keeps to its basic attack from then on instead of casting again
- [ ] A monster's MP is full again after it respawns
- [ ] Hit a monster that casts skills with Draconic Punch (1764) until it holds Magic Shock (1498): each cast takes
      half as much again from its MP bar

### Who sees a card's icon

- [ ] Target another player while a third player buffs them: the icon shows on your target's bar once its state is
      refreshed. A card you cast yourself shows there at once

### A shorter attack range on monsters

- [ ] Cast Zero Gravity (1752) beside monsters that shoot: those that get Floundering (1489) come two cells closer
      before they strike

### An NPC killed by monsters

- [ ] On a field map, stand near a shopkeeper or quest NPC with hostile monsters around it: the
      monsters come for you and never hit the NPC
- [ ] On a field map, let a guard NPC that attacks monsters be killed by the monsters it hits:
      once it is down, it is back at its spawn point with full HP after its respawn time
- [ ] The killing blow takes it off the screen (a `die` line naming the NPC as its own killer);
      clicking where it stood opens nothing until it is back
- [ ] When it comes back, a client that had it selected loses the selection (`guri 11`) before
      it appears again
- [ ] A cooking station or a signpost a player put down that monsters destroy does not come back

### A monster's hit on a player

- [ ] Let a monster kill you: the HP bar is empty and the MP bar keeps what it had until you answer the question
- [ ] A level 80 swordsman with no gear stands next to a level 60 monster (215): each of its
      non-critical hits is about 180 more than the same monster does at level 44 or below,
      roughly 460 to 560 instead of 265 to 390
- [ ] A monster below level 45 adds nothing on top of its usual hit
- [ ] The same amount comes off a player's own hits: with the same weapon and skill, a level 90
      monster takes 450 less than its defence and level alone explain, critical or not. A very weak
      hit still does 1 to 5
- [ ] A level 60 monster hitting another monster adds nothing either; hitting an NPC it adds the same as on a player
- [ ] In time-space 39 the Ugly Spearmen (253, dark, level 55) take about 490 to 860 off Kliff (319), who has no
      element, with each non-critical hit from a distance, not up to 940
- [ ] Stand between two or three Fire Vampies (58) or Strong Fire Vampies (59) and let them hit
      you: no hit paralyses you (no `cond` with no-attack and no `bf` with card 194), and you can
      attack back between their hits
- [ ] Let the Strong Devil Vampies (62) in the Eastern Exit (map 65) hit you: each hit also takes 47 MP, their
      level, and one that misses takes none
- [ ] The Fire Vampies' `su` lines read skill 0, cooldown 12, animation 11 and effect 1028, the fire impact
      on your character
- [ ] A monster that has its own skills (from its monster data) still casts them with their
      own effects and cards
- [ ] Stand next to a Hell Knight (442): its every `su` names a skill, never skill 0. Its plain
      attacks are Hell Knight's Basic Attack (490), spaced by its basic cooldown, and Stun Shield
      (493, 60% chance) takes the place of one of them whenever it is off cooldown
      (`/mnt/project-files/pr-shots/monster-skills/scene.sh`)
- [ ] A monster's skill that raises its attack power hits harder than its plain attack: at level 90,
      skill 1277 of monster 2300 (attack +16 a level) does about 1 400 more than its basic attack
- [ ] A monster whose monster data gives a skill no cast chance never casts it
- [ ] Fire God Grenigas (1058), whose first skill slot is empty, still casts its skills: it teleports
      (1214), throws a fire blast around its target (1215) and strikes with 1219 between plain blows
- [ ] A monster never casts the same skill again sooner than twice the skill's Skill.dat
      cooldown: next to a Hell Knight (442), Stun Shield (493, 5 s) comes back no sooner than 10 s
- [ ] Two clients on one map hit the same passive monster, the first one first. The second lands
      one light hit, less than 100 more than the first has dealt, so the monster stays on the
      first: check it is still hitting the first. The first logs out (or dies): the monster
      turns on the second at once and hits it
- [ ] Only the first client hits it, the second stands next to it: when the first logs out, the
      monster leaves the second alone and walks home
- [ ] Watch a monster, an NPC or a pet fight: before each attack a `ct` line names the attacker
      and its target, with -1 -1 0 for a basic attack and the skill's own cast animation and effect
      otherwise, whether or not the skill has a cast time
- [ ] A monster's basic attacks are never closer together than its basic cooldown counted in fifths
      of a second: one with a basic cooldown of 10 hits you at most once every 2.1 seconds, the first
      0.3 second step of the map after the cooldown ends, and one with a basic cooldown of 4 (monster 371)
      every 0.9 seconds. A plain blow with a cast time takes that much longer: cooldown 8 and cast time 2
      (monster 200) hits every 2.1 seconds

### Status effects on a player — Blackout, Freeze, Sleep, Knockdown, Blind, casting failed

- [ ] Under Blackout (7), Freeze (27), Sleep (36) or Knockdown (500), `$Buff <card>` on yourself:
      the character can neither walk nor attack, `cond` reports both, and both come back when the
      icon goes
- [ ] `$Buff 36` (Sleep) on yourself, then let a monster hit you: the first hit that does damage ends it, a miss
      does not
- [ ] Under Blind (37) a ranged skill is refused; melee and magic still go off
- [ ] Under Internal Injuries (695, casting skill failed) every skill, a self buff included, is
      refused with a cast cancel, while the basic attack still goes off

### A blow breaking a magic cast

- [ ] As a Magician, keep casting Fire Bolt (262) while a Fox (1) or a Miner (106) hits you: about
      one damaging hit in four during the wind-up ends the cast with the red "skill interrupted"
      line and a `cancel 0` naming the skill, and the bolt never leaves
- [ ] A blow that misses or does no damage never ends the cast
- [ ] Let a Mandra (19) or a Fire Vampie (58), which attack with magic, hit you instead: the casts
      always go off
- [ ] A melee or ranged skill with a cast time is never broken by a blow
- [ ] Wearing a weapon whose shell has "Undisturbed When Casting Spells", the Fox's blows never end
      the cast; take the weapon off and they do again

### Dying on a normal map

- [ ] Let a monster kill you on a normal map: the revive question opens about 3 seconds after the fall
- [ ] Leave the question unanswered: about 30 seconds after the death you wake up at your save
      point with 1 HP and 1 MP, and the question closes
- [ ] Answer it with the save point, or past level 20 confirm the revive here without 10 Seeds of
      Power: you also come back at the save point with 1 HP and 1 MP
- [ ] Die while a trade window is open with another character, and let the 30 seconds pass: when
      you arrive at the save point both trade windows close
- [ ] Die again and answer within 30 seconds, either way: nothing moves you afterwards
- [ ] Die in an arena and leave the paid-revive question unanswered: about 30 seconds after the
      death you wake up at your save point, and the question closes
- [ ] Above level 20 with fewer than 10 Seeds of Power, answer "continue here": `msgi` 394 (not
      enough Seed of Power) is sent and you wake up at your save point. The map change clears the
      centre line before it can be read, so check the packet log. Once you arrive the chat says
      you do not have enough Seed of Power
- [ ] Above level 20 with at least 10 Seeds of Power, answer "continue here": a yellow chat line
      says 10 Seeds of Power were used before the seed stack drops by 10, and you stand up at half
      HP and MP where you fell
- [ ] Fall in an Instant Combat: the return-to-village line and the time-space UI clear are sent
      before you wake up in the village
- [ ] With a second character watching, die often enough for the dignity to cross into a lower
      band (the bar's icon changes): the watcher sees your new dignity icon without
      leaving the map. A death that stays inside the band sends the watcher nothing
- [ ] With 10 Seeds of Power (or at level 20 or below), sit down and let a monster kill you, then
      revive on the spot: pressing sit once sits you down again, it does not first stand up a
      character that is already standing
- [ ] Not verifiable yet: what effect 4269, sent at the death as in the packet trace, draws. The
      client already darkens the screen for a dead character, and nothing more shows with it

### Potions dropped on the ground

- [ ] Kill a Mimic (140-142) until it drops its potion (1076) and pick it up: "Oops!! That's a fake
      potion from a Mimic." shows, 400 damage floats over the character, and HP and MP each drop by
      400. It never takes the last HP point
- [ ] Pick up a Healing Capsule (1074): HP and MP each come back by a fifth of their maximum, with
      no fake potion line
- [ ] Let a pet try to pick either one up: it stays on the ground
- [ ] Not verifiable yet: whether a fake potion can kill, since the captured pickups all left the
      character above 400 HP

### Attack range cards — BCard type 72 subtype 3

- [ ] As an Archer holding a bow, under Eagle Eye (card 578, range +4), attack a monster 11 cells away with
      the basic shot (range 8): the shot lands (`su`) instead of being refused (`cancel 2`)
- [ ] Without the card, the same shot from 11 cells is refused
- [ ] Under Floundering (card 1489, range -2), a melee hit on the next cell still lands

### Ammunition for catapults, crossbows and bows

A weapon that shoots holds up to 100 shots and reloads from a box in the Etc bag: Catapult Ammo
(2081) for the Adventurer's catapult, Crossbow Bolts (2082) for the Swordsman's crossbow, Short Bow
Arrows (2083) for the Archer's bow. Each cast of a skill using that weapon spends one shot.

- [ ] As an Archer with a freshly made bow and no arrows, attack a monster with the basic shot: the
      screen shows "Insufficient ammo. Buy more in an equipment shop." and the attack stops
- [ ] `$CreateItem 2083 2` and attack again: the chat shows "Arrows reloaded.", the Etc bag shows one
      box left, and the weapon's info card shows 99 of 100 ammo
- [ ] 99 more casts empty the bow; the next one opens the second box with the same line
- [ ] As a Swordsman, a crossbow skill (Crossbow Shot) reloads from Crossbow Bolts with "Bolts
      reloaded."; a sword skill spends none of the crossbow's shots
- [ ] As an Adventurer, the catapult's Slingshot reloads from Catapult Ammo with "Ammo reloaded."
- [ ] A Sorcerer's spell gun never asks for ammunition

### Skills whose cells lie around the target

- [ ] Cast Full Bloom (1620) on a monster 6 cells away with two more monsters standing next to it:
      all three take damage, while a monster standing next to you does not
- [ ] Cast Crossfire (1592) the same way: the monsters on the X around the target are hit
- [ ] A skill whose cells lie around the caster, such as Piercing Shot (244), still hits the line
      between you and the target

### Monster and PvP versions of a debuff — BCard type 49 subtype 3

- [ ] Wearing the specialist that has Flashbang (837), hit a monster with it: the monster gets
      Flashbang (card 76)
- [ ] Hit another player with it in the arena: they get Flashbang (PvP) (card 4439) instead
- [ ] Illusion (1133), Armour Piercing Round (1857) and Words of Binding (1980) do the same with
      their own pair of cards

### Skill lines that need a card on the caster — BCard type 118 subtypes 3 to 5

- [ ] As a Dragon Knight without Sharp Lance (card 1462), hit monsters with Piercing Dragon (1731) a
      few times and note how often it crits; with Sharp Lance on, it crits far more often and harder
- [ ] With Sharp Lance on, hit a monster with Lunge (1721): it gets Serious Wound (card 1472); without
      Sharp Lance it does not
- [ ] As a Gravity specialist holding Gravitational Equilibrium (card 1469), Squash (1746) gives its
      targets Deadly Blackout (card 66) and Rapid Escape (1748) Gravitational Consequences (card 1483)

### Teleport skills — BCard type 30 subtype 2

- [ ] As a Magician, walk east and cast Teleport (277): you land 8 cells further east, on a `tp` line
- [ ] Walk diagonally and cast it again: you land 6 cells further along that diagonal
- [ ] Cast it facing a wall or the map edge: you land on the farthest walkable cell of that line,
      beyond the wall if one is in reach
- [ ] As an Avenging Angel, walk east and cast Darkness (1194): you land 4 cells further east and get
      its Darkness card (type 83 subtype 3)

### Teleport to the saved location — BCard type 83 subtype 5

A Magician wearing the Archmage card (4487) at SP level 12 or more, with Mass Teleport (1330) on the
quick bar.

- [ ] Transform and cast Mass Teleport: "You are under the effect of Memorial." shows, the skill
      comes back after 1 second, and the character stays where it is
- [ ] Walk a few cells away and cast it again within 60 seconds: the character is back on the cell of
      the first cast, "You have lost the Memorial effect." shows, and the skill now waits 60 seconds
- [ ] With a pet or partner out, the second cast brings it to the same cell
- [ ] In a group, a member standing within 5 cells of the caster at the second cast lands on the cell
      too; a member farther away stays
- [ ] Let Memorial run out, then cast again: it stores the new cell instead of moving the character
- [ ] Not verifiable yet: whether group members are taken along at all. The only trace is of a caster
      whose NosMates came along while a nearby player did not, and it does not show whether that
      player was in the caster's group

### Random teleport — BCard type 46 subtype 1

- [ ] Fight a monster that casts Castra's Teleport (447) or Ice Witch's Teleport (786): as the
      cast goes off it reappears on another walkable cell of the map, on a `tp` line sent before the
      skill's `su`, so the skill's effect plays where it landed, never inside a wall
- [ ] Devil Lady's Teleport (481) and skill 489 carry the negated subtype with values (7, 20) and
      (7, 100): the caster stays where it is
- [ ] Not verifiable yet: what the negated subtype's values (7, 20) and (7, 100) do

### Monster cards on themselves and attack time — BCard type 41 subtypes 31/32

- [ ] Let a Ram (16) or a Nervous Ram (17) hit you a dozen times: now and then the Rage effect
      shows over it, and while it lasts its `su` lines come closer together
      (at the closest 2.7 s, then 2.1 s)
- [ ] A monster card meant for whatever it hits (a Thornwalker's Blackout) still lands on you, not
      on the monster

### Monsters' support skills

- [ ] Stand next to a Ruby Phantom (623) with another monster beside it: when it casts Phantom's Anger
      (skill 567), the card (324) lands on the Phantom and the monsters within 10 cells, never on you
- [ ] It casts the skill even while you stand out of its melee reach
- [ ] A monster's damaging skills still strike you as before

### Splash, team buffs and misses decided by the skill

- [ ] Let a monster whose skill splashes around its target (for example Laser Beams, 473, or Mole
      Attack, 507) attack you with your pet beside you: when the splash lands, the pet takes a hit too
- [ ] As a Red Magician, cast Meteor Shower (863) or Fire Burst (856) on the middle of a row of
      monsters standing one cell apart: the client sends no `mtlist` for it, and every monster within
      the skill's target range of the one you aimed at takes a hit
- [ ] A partner with Loving Heart (1604) or a pet with Magic Cake (790) casts it: the card's icon
      shows on your buff bar as well as on the NosMate
- [ ] Cast Battle Cry (206) with a pet out: the pet gets the card too, a friendly player beside you does not
- [ ] As a Holy Mage (906), select a friendly player who is missing HP and cast Healing (867): their
      HP rises by 20 x your level and they get its card. In the arena, aimed at an enemy, the cast is
      refused and the enemy takes no damage
- [ ] Cast Group Healing (873) with friends around: each of them and you get HP back
- [ ] As a Mage in time-space 15, cast Recovery Aura (272) next to the soldiers and your companion: they get its
      card and HP every 2 seconds, like you. In NosVille the shopkeepers around you get nothing, the Big Chicken does
- [ ] Cast a skill of area 3 on a group of monsters: one 3 cells away on both axes is not struck, one 3 cells one way
      and 2 the other is. A large monster is struck from one cell or more further out
- [ ] Healing (867) also gives its target 5% of your maximum HP, but not when you cast it on yourself. Group Healing (873)
      gives everyone, you included, 10% of your maximum HP. So do Shining Effect (894), Buddha's Words (1098) and
      Engorgement (1064)
- [ ] Hold Explosive Enhancement (card 507): an area attack reaches monsters two cells farther out than without it
- [ ] As a magician, attack a high-dodge monster with Magic Shot (261) or a gunner specialist's shots
      many times: some of them show Miss. Energy Bolt (260) never misses

### Combo chains

- [ ] With a class whose basic attack chains (skill 220 is the Swordsman's), attack the
      same target repeatedly
- [ ] The chain advances through its steps instead of replaying the first
- [ ] The animation and effect change between steps

### Flame Druid forms — BCard type 59 subtypes 41 and 42, type 61 subtype 31

- [ ] As a Martial Artist wearing Flame Druid (4580), transform and cast Flame Bear (1025): the
      character turns into a bear and Brown Bear Energy shows on the buff bar
- [ ] As the bear, attack a monster: the client strikes with Claw Swipe (1027), the bear's own basic attack,
      and Brown Bear Skin (1350) or any other skill of the druid is refused
- [ ] Cast Druid (1349): the character looks like a druid again, Brown Bear Energy leaves the buff bar and the
      chat says the effect was lost
- [ ] Cast Flame Leopard (1026): the character turns into a red leopard with flames at its feet. From the bear,
      Brown Bear Energy stays on the buff bar beside Red Leopard Energy
- [ ] As the leopard, cast Flame Bear: the bear is back and Red Leopard Energy is gone. Cast Druid from either
      form: both cards are gone
- [ ] Not verified against the live servers: which skills a leopard may cast, and whether anything else ends it

### Skills that move somebody — BCard type 40

- [ ] **Push (subtype 11)** — the target is pushed back the declared number of cells
- [ ] **Pull (subtype 21)** — the target is drawn *towards* you, not taunted in place.
      Drawing Shot, Rotating Hammer and Spider King's Draw carry this
- [ ] Pull a monster that stands off to one side and further away along the other axis (say
      two cells across and ten down): it comes straight to you and stops beside you, rather
      than running on past you to the next wall
- [ ] **Charge (subtype 31)** — the caster moves to the target. Soul of a Warrior (400) rushes at
      you with every charge, also when its hit misses you
- [ ] In all three, a wall stops the movement in front of it — nobody ends up inside
      geometry or on the far side
- [ ] A value of 0 on a pull means "up against you", not "no movement"
- [ ] A monster that cannot be moved (Nezarun, Hell Knight, a Training Stake) stays on its cell
      when pushed or pulled, with no slide on screen
- [ ] In all three the moved character or monster glides to its new cell instead of vanishing and
      reappearing there, and a second player watching sees the same glide. A packet logger shows
      `guri 3 <type> <id> <x> <y> 3 ...` for the move and no `tp`: `3 2 2 -1` after the cell for
      a push, `3 4 2 -1` for a pull, `3 2 2 <speed>` for a charge (11 to 13, the skill's own), then `1` when a player moved and `0`
      for a monster

### Damage as a percentage of HP — BCard type 37 subtype 31

- [ ] A skill declaring this takes the percentage off the target's **maximum** HP, not its
      current HP
- [ ] The share is the whole blow: the number over the target is X times its maximum HP divided by 100
      (rounded down), the same for every hit, critical or not, and whatever the armour
- [ ] It can kill, and the death is the ordinary one: corpse, rewards, respawn all behave
      as any other kill

Boss skills declaring 90% should take most of a bar in one hit. Greedy Fafnir's (2619) basic attack takes 11%.

### Glacernon raid boss strikes — BCard type 52 subtype 11 and type 56 subtype 11

- [ ] Lord Berios' skill 626 takes 70% of maximum HP from everyone within 4 cells of him, and
      his phantoms' skill 625 takes 30% within 7 cells; a player farther away takes only the blow
- [ ] Glacerus' skill 1253 takes 50% of maximum HP within 5 cells
- [ ] Lord Morcos' skill 554 takes 70% of maximum HP from everyone it reaches who stands more
      than 7 cells from him, and only the blow from those closer
- [ ] Lord Morcos uses skills 553 and 554 while his target shoots at him from afar (up to 25 cells),
      not only when it stands beside him: run away from him on 553, run to him on 554

### Monsters that cannot die or cannot kill — BCard type 39 subtypes 11 and 12

- [ ] A Glacernon guardian (679/680) or a Sparring Monster stops at 1 HP however hard it is hit
- [ ] A blow from one of them that would kill leaves the player at 1 HP instead

### Guaranteed hit and guaranteed dodge — BCard type 16

- [ ] A skill with subtype 11 at 100% lands even against a target that normally dodges often; a monster's
      skill with it never misses you either, while its basic attack still can
- [ ] A card granting subtype 21 causes misses against it
- [ ] With both in play nothing locks up or throws — the attacker's guarantee is resolved
      first by design

### Absorbed blows — BCard type 70 subtypes 11 and 12

- [ ] Under a card with 70/11 ("a %s%% chance that you receive no damage; %s%% of the damage you
      should have received is added to your HP"), let a monster hit you: about that share of hits
      deal no damage and raise your HP by that percent of the blow instead, never past your maximum
- [ ] Under 70/12 the absorbed blows take that percent of the blow off your HP instead of the whole
- [ ] An absorbed blow is not reflected or leeched beyond the HP you actually lost

### Cards that keep their bearer's HP — BCard type 62 subtype 11 and type 57 subtype 41

- [ ] As the level 85 Mage specialist, cast Anti-Gravitational Reflection (card 1486) and let a monster hit you:
      each blow shows "Miss" and your HP does not move
- [ ] Once the card runs out, the same monster's blows take HP again
- [ ] Under such a card poison and bleeding take no HP; under 57/41 skills cost no MP either
- [ ] A shield that reflects (card 1486) still hurts the attacker while it blocks the blow

### Full reflection, bad effects sent back, shorter blackouts — BCard types 62/31, 64/11, 64/51, 67/51 and 131/21

- [ ] As a Martial Artist, cast Iron Skin (skill 1549) or Karate Block (1528) and let a monster hit you: each blow shows
      "Miss", your HP does not move and the monster loses what it would have dealt, up to 20 times your level
- [ ] The monster is left with 1 HP at worst, and its blows take HP again once the card runs out
- [ ] Under Reflect (card 749, given by Wing Counter) about half of the bad effects a foe would put on you land on them
      instead; a monster that takes no bad effects gets nothing
- [ ] Under Sea Current (card 4377) a 5-second Blackout lasts 3 seconds and a 2-second one does not land
- [ ] Under Purifying Flames (card 892) bad effects up to level 3 land less often, 5% for each good effect you hold and
      30% at most

### Cards that weaken their bearer — BCard types 1/51, 18/11, 31/21, 36/41, 67/41, 75/31-51 and 82/22

- [ ] Under Lethargy (card 1436) every melee and ranged attack you make shows "Miss"; magic still lands
- [ ] Under Lethal Mandra Poison (card 575) a skill with a cast time takes half a second longer, and under Dismount
      (card 78) a fifth longer; an instant skill stays instant
- [ ] Under Weakness (card 229) monsters hit you as if your armour were +0
- [ ] Let an Anti-Buff Mandra (monster 951) hit you: your good effects end, except blessings that have no timer
- [ ] On a target with Internal Injury (cards 535 to 537) Dragon Harpoon and Dragon Spear, cast in their combo, do 5, 10
      or 20% more damage; other skills do the same as before
- [ ] A target under Colossal Gale (cards 2126 to 2132) sometimes loses 2% of the damage it deals

### Spreading cards, marks, lasting hiding and speed over time — BCard types 16, 46, 53, 56 and 57

- [ ] As the Fog Hunter, cast Rising Fog until a monster gets Black Fog: every 2 seconds the monsters
      within 3 cells of it, outside the skill's own reach, get Deadly Fog and lose HP
- [ ] Cast Impenetrable Fog: you turn see-through, other players stop seeing you, a monster's blow does
      not bring you back, and your own attack does
- [ ] Hit a player with Sea of Fog (card 4372): they slow down by 2 more every 2 seconds, up to 6, and
      walk normally once it ends
- [ ] Under Curse Power (cards 1800 to 1809) each debuff on you raises your fairy's element by the card's value
- [ ] Every Spirit Splitter that lands on a target under Mark of Death (card 597) is a critical hit, and so is every
      Sniper that lands under Under Sniper's Gaze (card 577); other skills roll as usual
- [ ] A marked target whose card stops critical hits still takes none

### Stored damage and burns — BCard type 131 subtype 31 and type 62 subtype 42

- [ ] As Merlin, cast Words of Binding on a monster and keep hitting it: when Future
      Manipulation ends 10 seconds later, it loses a tenth of the damage it took meanwhile, up to 5% of its maximum HP
- [ ] A player under Third-Degree Burns (card 893, from Emberpunch) loses 300 HP every 2 seconds for each
      buff they hold, up to 2400, and never their last hit point

### Skill bonuses, low-HP cards, debuff growth and hidden fighters — BCard types 70, 78, 88 and 97

- [ ] Under a card with 70/41 (e.g. "Bad Boy's Strike", card 2013) the named skill deals its
      percent more damage, and other skills do not; 70/51 raises that skill's critical chance only
- [ ] Under 78/51 (card 872) monster hits shrink by its second value once your HP falls below its
      first value as a percent, and are unchanged above it; 78/52 (card 873) raises your attacks the
      same way
- [ ] Under 97/51 (card 751) each debuff on you raises your attack and defence by its percent
- [ ] Under 88/32 (card 657) an attack that starts from hiding deals its percent less to you; 88/31
      (card 4370) deals more; 88/21 adds its value to hits on a hidden target
- [ ] Under 99/11, 99/21 or 99/31 hits on low-level plants, animals or monsters gain the percent,
      and high-level ones of the same kind do not; 99/41 counts only on Kovolts, 99/51 only on Catsies
- [ ] Under 78/31 (card 882) a landed basic attack is sometimes followed by a second blow for half
      its damage (about 15 % of hits); skills and missed attacks never trigger it
- [ ] Under card 913 (61/21, +15 % per debuff, max 100 %) the HP lost every 2 s to another debuff
      grows by 15 % for each debuff you bear; 61/22 lowers it the same way
- [ ] A skill with 61/52 (Deathly Curse, skill 1650) deals 1 500 more per debuff above level 1 on its
      target, up to 9 000; a target with no such debuff takes the normal hit. 61/51 counts good cards
- [ ] Taunt (skill 1061, 64/41-42) puts Shaky Status (card 503) on a target that can move and attack,
      and Enormously Shaky Status (card 501) on one knocked down (card 500) instead
- [ ] Reload (skill 1736, 92/51) is refused without Heating (card 1464) and casts under Heating or a higher
      card of its group (High Heating 1465, Ultra High Heating 1466); Preheating (1463) is not enough
- [ ] Healing (skill 867, 89/22 at 10 %) sometimes clears the cooldown of skill 876 when cast, the same
      way 89/21 does on other skills
- [ ] Bloodthirst (skill 1516, 88/41) cast by Pirate King Blackwhiskers (2684) shows hidden players within
      10 cells: their hiding card ends

### Shields against effects and cards that break on hits — BCard types 61, 82, 86 and 89

- [ ] A monster carrying 45/12 (177 or 3461 for example) turns away most bad effects up to its level, at the
      chance it carries: the effect's icon never appears on it and the fight goes on as before
- [ ] Under a card with 86/41 (e.g. Magic Eggshell, card 1439) the first debuffs up to its level are
      turned away, as many as its first value; then the card ends and the next debuff lands
- [ ] Under 89/31 or 82/31 (e.g. Curse of the Bride, card 675) a buff below the card's level does not
      land; a buff at or above it still does
- [ ] A card with 61/41 (Heaven Song, card 106) disappears after its count of hits that took HP;
      61/42 (Frosty Bastion, card 968) after the HP lost to hits reaches its value
- [ ] Power of Regeneration (cards 1966-1971, 78/41) restores its percent of max HP, at least its
      second value, every 6 seconds; Dragon Lord's MP Regen (card 989, 78/42) does the same for MP
- [ ] Under card 393 (76/21) a kill gives the worn fairy twice its usual experience
- [ ] Under Torn Wound (card 4099, 67/32) HP regained per regeneration tick drops by its percent;
      67/31 raises it
- [ ] Under Magma Plating (card 525, 66/51) a critical hit above 7000 is held to 7000 for its first
      three such hits, then lands in full
- [ ] Kill a player who carries Lethal Mandra Poison (card 575, 73/42): your HP rises by 30% of what
      you were missing; killing a monster carrying it does nothing
- [ ] Under Hawk Eye (card 74, 62/21) each cell between you and the target adds 3% to the hit;
      Solar Spear and Firenado carry their own 2% and 5%
- [ ] With Gravitational Equilibrium (card 1469) active, Hyper-Gravity (card 1484, 81/51) raises the
      worn fairy's element by 10; without it, it does not

### Dodge and hit-rate cards — BCard types 107, 108 and 110

- [ ] A card with 107/51 or 107/52 raises or lowers dodge and hit rate by its percent, as 101/51
      and 102/51 do
- [ ] Under 108/21 or 108/22 the dodge chance grows as the HP bar empties: dodges come more often at
      a quarter of your HP than at full HP
- [ ] Under 110/11 every dodge heals a flat amount; under 110/51 every dodge heals that percent of
      the HP you are missing. At full HP a dodge heals nothing

### Eliminate shadows — card 90, BCard type 42 subtype 51

Holy Hammer (skill 876) and Holy Cross (skill 895) put it on their target with a 70% chance.

- [ ] It only lands on a monster of the shadow element; one of any other element never shows it
- [ ] A monster of the shadow element hits you for less while it bears the card, and for its usual damage once
      it ends

### Damage bonuses by place — BCard type 131 subtype 11, type 90 subtypes 21 and 41

- [ ] A card with 131/11 raises your damage on monsters inside a raid or a family raid by its value,
      and does nothing on a normal map
- [ ] 90/21 adds its second value to your damage only inside the Land of Death, and 90/41 only in
      Glacernon

### Defence nullified — BCard type 2 subtype 11

- [ ] Hit a monster carrying "all defence nullified" (Destroy Shield, card 69;
      `/mnt/project-files/bcard-effects/reset-defence.sh nullified` gives a 300-defence Large
      Dander the effect, key 1 casts): the hit lands as if it had no defence (about 350 with
      Tester's level 40 mage, against single digits without the effect)
- [ ] Its dodge is unchanged, and the defence comes back once the debuff ends

### Onyx Dragon — BCard type 84 subtype 31

- [ ] Hit a monster while carrying the effect (Onyx Wings on a transformed specialist, or
      `/mnt/project-files/bcard-effects/reset-onyx.sh`, which gives Tester's weapon a 100% chance;
      key 1 casts): an Onyx Dragon appears two cells right and down of you, strikes the target
      for half of your hit a moment later and vanishes; the monster's HP drops by both numbers
- [ ] The dragon never attacks you and cannot be targeted, and a monster or a pet never calls it
- [ ] Once it has vanished, nothing is left where it stood: clicking that cell selects no monster,
      and leaving and re-entering the map does not show it again
- [ ] Against another player the same happens, with the PvP-reduced damage halved

### Knock-back — BCard type 75 subtypes 11/12 and 21/22, resistance 81/21

- [ ] Hit a monster with a skill that pushes the enemy away
      (`/mnt/project-files/bcard-effects/reset-knockback.sh` gives Tester's skill 262 a 100% push of
      3 cells; key 1 casts): the monster slides 3 cells away from you on each cast
- [ ] A "move back" skill slides you away from the target instead
- [ ] The PvP-only push leaves monsters where they are and moves a player
- [ ] A target resisting forced movement stays put, while your own jump back still happens
- [ ] As an archer with Retreating Fire (461), hit a monster standing in a pack: you jump back 8 cells
      once, not once for every monster the shot splashes onto
- [ ] Every push and jump back glides the entity over the cells rather than snapping it there,
      on your screen and on a second player's

### Taunt — BCard type 30 subtype 11

Taunting Shot (skill 230) is the only skill carrying it: a Swordsman skill at job level 9,
bought from the skill teacher, shot with the crossbow (`$ChangeClass`, `$SetJobLevel 9`, and
a crossbow in the secondary weapon slot). It deals no damage. Use two clients on one map.

- [ ] The second character hits a monster until it fights back and keeps hitting it; the
      Swordsman, within 10 cells, casts Taunting Shot on it: the monster leaves the other
      character, walks to the Swordsman and attacks only the Swordsman from then on
- [ ] The other character keeps hitting it with ordinary blows: the monster stays on the
      Swordsman
- [ ] Taunting Shot on a monster that was standing idle: it comes for the Swordsman, although
      the shot showed no damage
- [ ] Stop attacking and walk away: about 16 seconds later the monster gives up and walks
      home, as after any other fight

### Provocation — card 468, BCard type 63 subtype 11

A melee partner in Amon's specialist card (`$CreateItem 4814`) casts Provocation, its third skill, on
the enemies within 7 cells.

- [ ] A monster is fighting you and has taken more damage from you than from the partner; the partner
      casts Provocation: the monster leaves you and attacks the partner
- [ ] With several monsters around, each one that is struck turns on the partner

### Strobe Shield — card 4249, BCard type 63 subtype 11

The Mystic Arts specialist casts Stealth Field (skill 1618). When its card runs out, Strobe Shield follows for
15 seconds and draws the enemies nearby every 2 seconds.

- [ ] A monster is fighting a friend who stands beside you. Strobe Shield starts on you: within 2 seconds the
      monster leaves your friend and attacks you
- [ ] Your friend hits it again while the shield holds: it comes back to you at the next pulse
- [ ] A hostile monster you stand close enough to be noticed by comes too; one further away stays where it is
- [ ] A peaceful monster nobody has struck stays peaceful

### Run Away — BCard type 40 subtype 41

Buffs carry it, not skills: Puppet Mastery (F) to (S) (cards 2336 to 2342), Run Away! (73 and
222), Mark of Death (597) and Fear of the Dark (1046). The Seer specialist (`$CreateItem 4491`,
worn as a Magician) puts Puppet Mastery (F), a 2-second card, on what it hits: Death Cage
(skill 1130) 70% of the time, Cursed Hands (skill 1132) 30% of the time.

- [ ] Let a monster fight you, then hit it with Death Cage until the Puppet Mastery icon shows
      on it: the monster stops swinging and runs from you at the pace it chases you for the 2
      seconds, on your screen and on a second player's
- [ ] Do the same with Cursed Hands
- [ ] While it runs, it never walks into a wall, a tree or off the edge of the map; a monster
      backed into a corner stands there without attacking
- [ ] Once the icon is gone the monster comes back and attacks you again, without having to be
      provoked a second time
- [ ] A monster that cannot walk stops attacking for those 2 seconds but does not move

### Surrounding damage — BCard type 29 subtype 31

- [ ] Hit one of two monsters standing side by side while carrying the effect
      (`/mnt/project-files/bcard-effects/reset-splash.sh` gives Tester's weapon a 100% chance over
      2 cells and adds a second Large Dander; key 1 casts): both take a number, the target's
      own and the neighbour's
- [ ] A monster further away than the effect's range takes nothing
- [ ] A skill that already hits several targets does not hit them a second time

### PvP bonuses from gear — BCard types 85, 127 subtype 51, 128 subtypes 11/12 and 129 subtype 11

- [ ] In Glacernon, an angel wearing Amarok's Horn (127/51) and a Fernon fairy (85/51) hits a demon
      harder by the sum of the cards' percentages
- [ ] Outside Glacernon the 127/51 share is gone, and 85/51 only counts against demons
- [ ] A hat with 128/12 lowers the damage another player deals you in Glacernon only
- [ ] A hat with 129/11 makes you dodge more of another player's blows, and nothing changes against
      monsters
- [ ] Killed by another player while wearing a Karate Hairstyle (85/22, 20%), the "reputation
      reduced" line shows 20% less than without it, and the killer gains that smaller amount

### Damage, speed and recovery shares — BCard types 19/2, 34/5, 35/5, 71/22, 81/3 and 108/51

- [ ] Under Glue (19/22, -50%) the character walks at half speed, and the speed returns when it ends. A speed card
      held with it, such as Wind Walker, still adds its whole bonus
- [ ] Under Head Shot (71/22, -80%) a Huge Recovery Potion heals a fifth of its usual 1500 HP
- [ ] With Attack Magic +9 (108/51) the attack range grows by a quarter of the character's magic defence, so a
      plain hit grows by about that much (more on a critical)
- [ ] Power of Unyielding (34/51) lowers the damage taken more the lower the HP bar is
- [ ] Power of Resistance (35/51) lowers the damage taken once per debuff on the character, up to its cap
- [ ] Light of Judgement (81/31) lengthens only the cooldowns of magic skills
- [ ] Under Divine Will (17/42, -80%) a Crusader's Triple Bolt (891) comes back after 4 seconds, but Shining Effect
      (894), whose cooldown cannot be reduced, still counts down its full 20 seconds
- [ ] A monster's skill puts its card on you at the card's own chance only when the line is for everyone it hits (Wind
      Pressure of 1480); one meant for its target or its area, such as Flashbang of Laser Beams (473), is rare

### Magic armour, critical reflection and loa damage — BCard types 107/11, 108/11 and 109

- [ ] Under Magic Armour +9 (107/11, 40 000) a monster's hits leave the HP bar full until the armour has
      taken 40 000 damage; then the buff icon goes and the next hit lands on HP
- [ ] Under Eye for an Eye (108/11) a critical hit taken sends the card's share of its damage back to the
      attacker; an ordinary hit sends nothing
- [ ] With a lion, eagle, snake or bear loa card (109/11-41) about the card's chance of hits deal half again
      as much damage

### Damage taken — BCard type 15 subtypes 1 to 4

- [ ] As a Red Magician, cast Mana Transfusion (card 370, 15/12, 20%): your own hits stay the same, and a
      monster's hits on you lose the share your MP pays plus 20% of the attack less the defence only: the elemental
      share and the flat amount of the monster's level stay whole, so against monsters of level 70 and more it is a little
- [ ] A target under Storm Blast (card 854, 15/11, 10%) takes 10% more of the attack less its defence, and hits as hard as
      before; a critical hit gains the same amount as a normal one
- [ ] Trial Robe (15/22, 8%) cuts the attack less the defence of melee hits on its wearer by 8%; ranged and magic hits are unchanged
- [ ] A weapon shell with "Increased Damage" still raises the wielder's attack by its percentage

### Recovery per hit, HP cost of MP, effects ending on damage and low-level attackers — BCard types 12/1, 15/5, 22/52 and 55/11

- [ ] Under card 1457 (15/51, 5% x 10) each hit a monster lands gives back 5% of the maximum HP, for the first
      10 hits only
- [ ] Under a card with 22/52 (150%) a skill costing 10 MP also takes 15 HP
- [ ] As a Demon Hunter (4492) cast Berserk Spirit (1160), take blows: the icon stays until they add up to
      50,000 damage, then turns into the second stage (602) at once; 40,000 more damage bring the third (603)
- [ ] Without that much damage the first stage lasts 5 minutes and the second 2:30, and the next one still follows
- [ ] A monster with 12/12 (+4, 30%) takes 30% less damage from a character below its level plus 4

### Magic factor, MP from damage, defence by kind, MP recovery and low-level attackers by kind — BCard types 12/2-4, 20/2, 31/3-4, 32/3 and 34/4

- [ ] Under card 457 (34/41, x2) a mage's magic hits on a monster with no defence grow (340 to 516 at level 90);
      melee and ranged attack stay the same in the character window
- [ ] Under card 416 (20/21, 15%) each hit adds 15% of the damage dealt to the attacker's MP, never more
      than 10% of the attacker's maximum MP for one hit
- [ ] Under card 1472 (31/32, 15%) the character window shows melee defence 15% lower, ranged and magic unchanged
- [ ] A card with 32/31 raises the MP gained per regeneration tick by its percentage
- [ ] A card with 12/42 weakens only magic attacks from characters below the bearer's level plus its margin

### HP and MP shares and flat amounts from a card — BCard type 23

- [ ] A monster whose blows apply card 81 (23/22, 50%) halves the MP left each time the card lands
- [ ] Card 274 (23/11, 10%) gives back 10% of the HP lost when it lands
- [ ] Card 641 (23/12, 3%, interval 2) takes 3% of the HP left at each interval, never the last point, and nothing
      when it lands

### HP and MP from a card as it lands — BCard types 22/1-2 and 37/1-2

- [ ] With HP and MP well below their maximum, `$Buff 426` (Energy of Krem): HP and MP each come back
      by 7 777 at once, capped at their maximum, and do not move again while the card runs
- [ ] `$Buff 919` (Voodoo doll) on a level 50 character: HP drops by 4 000 and MP by 2 000 at once,
      leaving at least 1 HP
- [ ] `$Buff 611` (Energy of Light): 7% of maximum HP comes back at once

### Afterimages — BCard type 27 subtype 5

- [ ] A Magician wearing Volcano casts Magma Plating (skill 1081, card 525): two afterimages trail the character
      while it runs, for everyone in view
- [ ] When the card ends the afterimages stop
- [ ] A player who arrives on the map while the card runs sees the afterimages too

### Titles raising maximum HP or specialist points — BCard types 39/4 and 49/41

- [ ] With title 13006 (39/41, 3%) active, the maximum HP grows by 3% (5650 to 5819 at level 90 mage)
- [ ] With title 13065 (49/41, 5) active and the specialist worn, each of the card's four point groups counts 5 more

### Specialist wings

- [ ] Transformed with a +1 or better card, use Dragon Bone Wings (13821): the wings' effect icon (card 4433) shows
      beside the portrait, your hits grow by 15 % (the attack in the Character Info window stays) and you walk 2 faster
- [ ] Runic Wings (13770-13780) give Runic Blessing (card 4335) again every 30 seconds
- [ ] Party Firework Wings (13664) add 1 to each of the card's four point groups
- [ ] Leaving the transformation takes the icon and the bonuses away

### Attack and hit rate bonuses of one kind — BCard types 3, 4, 34 and 103

- [ ] As an archer with title 9313 (103/31, ranged attacks) active, the bow's attack in the Character Info window
      grows and the dagger's does not; title 9316 (103/21, melee attacks) does the opposite
- [ ] As a mage, title 9310 (103/41, magic attacks) raises the wand's attack in that window
- [ ] A weapon rune of concentration raises a mage's first hit rate, and changes nothing for an archer

### Monsters that ignore the bearer — BCard types 46/51 and 47/51

- [ ] Under card 848 (46/51) on a normal map, a hostile monster next to the character does not attack it until the
      character hits it; inside an instance it notices the character as usual
- [ ] Under card 560 (47/51) a hostile monster notices the character only within 5 cells, even with a wider notice range

### Ranged hits at close range — BCard type 16 subtype 31

- [ ] Let a ranged monster (attack class 1) hit the character from the next cell, diagonals included: each hit
      is about 30% lower than the same monster's hit from 2 cells or more; at 2 cells nothing is taken off
- [ ] As an archer with no elemental fairy, hit a monster from 1 cell with a plain ranged skill: the damage is
      about 70% of the hit from 2 cells; with a skill that carries 16/31 (for example skill 1067) it is not
- [ ] As an archer with specialist 4582 worn, hit a monster with skill 1394 (a dash fired with the bow): it lands beside
      the target, so each hit loses about 30%; a dash that carries 16/31 (skill 1070) does not

### Waterfall cards — BCard types 56/31 and 57/21

- [ ] Under card 923 (Waterfall Anger, 3%), cast an attack skill: the HP drops by 3% of what was left and a damage number
      shows over the character; a support skill costs no HP
- [ ] Under card 899 (Under the Waterfall, 57/21) with a level 4 or lower debuff on, take a hit: one such debuff goes
      away at the card's chance; a debuff above level 4 stays

### Morale on defence — BCard types 17/31 and 17/51

- [ ] Under card 139 (Prayer of Offence, +5 morale), let a hostile monster hit the character: each hit is 5 lower
      than without the card (333 to 328)
- [ ] A monster carrying 17/31 (for example monster 235) keeps its morale under morale buffs or debuffs
- [ ] A monster carrying 17/51 (for example monster 295) hits a morale-buffed character as hard as an unbuffed one

### Cards that react to a hit, a dodge or a shadow blow — BCard types 91/11, 92/11, 97/11-12 and 97/41

- [ ] Under card 694 (Withstand, 92/11) let a hostile monster hit the character: card 703 (Opportunity to Attack)
      lands on the character and its icon shows next to Withstand
- [ ] Under card 688 (Sidestep, 91/11) dodge a hit: card 689 (Enlightenment) lands on the character
- [ ] A target under card 747 (Night Terror, 97/41) sometimes gets card 753 (Heart Attack) when hit by a shadow
      skill, never by a skill of another element
- [ ] Uppercut (skill 650, 97/12) lands Shadow of Death more often the less HP the target has left, and never on a
      target at full HP

### Thick skin, blood drain and purity — BCard types 12/51, 37/41 and 37/51

- [ ] Under card 1549 (Thick-Skinned +9, 20%), let a hostile monster hit the character: the first hits leave the HP
      bar alone until 20% of the maximum HP has been absorbed, then the card icon goes and the hits land in full
- [ ] Land Blood Drain (card 998, 37/51) on a monster: it loses twice the caster's level once, and the caster gains
      that much HP
- [ ] Under Power of Purity (card 1978) with two debuffs on, the HP rises by 2% of the maximum every 4 seconds; with
      five debuffs on it still rises by 4% only

### Cooldown resets, Rainbow Battle blessing and fairy surges — BCard types 89/21, 90/31 and 96/21

- [ ] As a Martial Artist knowing Roundhouse Kick (1531) and Reactive Roundhouse Kick (1569, 89/21, 50%), kick a
      monster repeatedly: about every second kick is ready again at once instead of waiting 25 seconds
- [ ] Under card 739 (Rainbow Blessing, 90/31, 10% and 2) inside the Rainbow Battle, hits on players grow by 10% and
      the character walks 2 faster; outside the Rainbow Battle nothing changes
- [ ] Wearing Tropical Costume Wings (4530, 96/21, 10% and 40) with a fairy, about one hit in ten with an elemental
      skill carries 40 more fairy element; without a fairy nothing changes

### Cards that spread to allies or strip a good card — BCard types 86/21-52 and 87/41

- [ ] Stand next to another player (within 2 cells) on a normal map and give that player card 756 (Poison, 86/51):
      Weak Poison (757) lands on you at once; a player 3 cells away or more does not get it
- [ ] The same in Act 4 with a player of the other faction next to you (wait for the earlier Weak Poison to end
      first): Weak Poison does not reach you
- [ ] Whoever holds card 4026 (Holy Totem, 86/21, interval 1) hands Power of the Holy Totem (4020) every 2 seconds to
      each ally within 5 cells: other players a player cannot attack for a player, other monsters for a monster
- [ ] Hold one good card and get hit by skill 1510 (card 2426 Shadowfall, 87/41, 50%), putting the good card back
      after each removal: about every second landing takes it away

### Worn pieces with a chance to cause a card — BCard types 25/11, 86/21 and 22/12

- [ ] Attack a monster with a main weapon that carries 25/11 for the enemy (item 4452, 8%): now and then the card lands
      on the monster. Hits with the secondary weapon never cause it, and a secondary weapon's card (item 4465) only
      comes from its own hits
- [ ] Wear the Robe of Darkness (item 132, 3%) and let monsters hit you: now and then card 43 lands on the attacker
- [ ] Wear an armour whose card is for its wearer (item 4984, 2%): it lands on you when you are hit, not when you attack
- [ ] Wear the Groovy Beach Costume (item 4267, 5%) with a second player within 5 cells and get hit: now and then the
      second player gets card 443
- [ ] Hit another player with the Kris (item 290) as secondary weapon: each hit takes 100 MP from them

### Cards that cause or remove another card on their bearer — BCard type 25 subtypes 1 and 3

- [ ] `$Buff 919` (Voodoo doll, 25/1 100%): Deadly Blackout (66) lands on you with it
- [ ] Hold Celine's aura (S) (card 3202, 25/1, interval 15): Petal Blessing (4419) lands every 30 seconds, not before
- [ ] Hold Bed of Lotus Flowers (705), then `$Buff 690` (Full Moon, 25/3 in 2ST, delay 2): Bed of Lotus Flowers is
      gone a moment later

### Token and synchronisation bars of the newest specialists — BCard types 124, 125 and 127/31

- [ ] Transform into Stone Breaker (8712): an empty token bar shows beside the character. Each skill fills it (Fog
      Hunter 8713, Fire Storm 8714 and Thunderer 8715 have their own), every 100 points light one token, and it stops
      at three. Returning to normal hides the bar
- [ ] The skill in slot 7 needs a token: without one the cast is cancelled and costs neither MP nor cooldown
- [ ] With two tokens, cast the enhancement (slot 2) and then slot 8: Perfect Overdrive (4146) lands instead of
      Overdrive (4144), two tokens go and the enhancement ends. Without the enhancement Overdrive lands and no token goes
- [ ] Hold Rotational Defence (slot 9, 4147) and get hit three times: the first two hits add 30 points each
- [ ] Transform into Achilles (8889; also 8890 to 8892): at 100, 200 and 300 points Lesser, Normal and High
      Dimensional Synchronisation land. While High lasts the bar gains nothing, and when it ends the bar is empty again
- [ ] Under High Dimensional Synchronisation about one attack skill in five calls up the specialist's hero (Achilles,
      Admiral Yi, Merlin or Thor) a few cells away: half a second later it strikes everyone the skill hit for 30% of the
      damage, never kills, and dies by itself after two seconds. A basic attack never calls one. Re-run the parser first
- [ ] Hold a dragon's blessing (cards 942 to 946): about one blow in twenty, basic attacks included, is followed at once
      by a second one of 70% of its damage with its own effect, and that one never kills either
- [ ] Not verifiable yet: whether each dragon's blessing has an effect of its own; all of them draw the same one
- [ ] The last skill of the bar (slot 10) hits 10% harder for each level of the synchronisation card (5% for Admiral Yi)
- [ ] With Merlin or Thor under High Dimensional Synchronisation, basic attacks grow by 2% each, up to 10%

### Sharpness, heat, gravitation and fuel bars — BCard types 74/41, 74/51, 113/31-52, 118/11-21, 119, 120, 121 and 122

- [ ] Transform into the lance specialist (8521): attacks fill the sharpness bar up to 300. Polished Lance lands at 61,
      Pointed Lance at 180 and Sharp Lance at 300, which takes 250 points away as it ends
- [ ] Give a target Pierced Armour (slot 5, 1470) and use Long Lunge (slot 1): it hits 15% harder than without
- [ ] Transform into the heat specialist (8522): shots fill the heat bar up to 100. Preheating, Heating and High Heating
      land at 20, 40 and 70, Ultra High Heating at 100, and a few seconds later the bar drops by 90
- [ ] Use a skill that costs heat (slot 4) at 75 heat: the bar shows 35 and Preheating replaces High Heating
- [ ] Slot 3 deals more damage at 90 heat than at 10. Slot 10 at 80 heat empties the bar and hits 40% harder
- [ ] With two monsters two cells apart, use slot 2 on one: the other is pulled onto it from High Heating on, not below
- [ ] Transform into the gravity specialist (8523): slot 4 fills the blue side to 30 and gives Excessive Anti-Gravitation
      Field, slot 7 then fills the red side to 40, takes 10 off the blue one and gives Excessive Gravitation Field
- [ ] Bring both sides to at least 30 and within 10 of each other: Gravitational Equilibrium lands, and slot 7 costs no MP
- [ ] Under Excessive Gravitation Field each basic attack takes 2 points off the red side
- [ ] Bring a side to 90: its Overloaded card locks the skills that fill it, and just before it ends takes 60 points off
      that side and 30 off the other
- [ ] Slot 10 empties both sides and hits harder by a fifth of their sum in percent
- [ ] Transform into the fuel specialist (8524): slot 1 costs a tenth of the maximum MP and adds 80 fuel
- [ ] Slot 6 with 15 fuel spends it for Magic Barrier's better card (1495); with less it gives 1494 and spends nothing
- [ ] Slot 9 with 20 fuel gives Improved Excess Fuel, which burns 4 fuel at a time and turns into Excess Fuel at 0
- [ ] Slot 4 empties the bar and gives back 2% of the HP for every 10 points

### The Holy Mage's holy energy — BCard types 77/31, 77/32 and 90/51

- [ ] As a Holy Mage (906), hit a monster with skill 866 (1 energy), 868 (5) and cast 873 (10): at 20, 51 and 81 energy
      you hold card 4022, 4023 and 4024, one at a time
- [ ] Heal (867) a player with less than 80% of their HP: 10 energy. At 80% or more, or on a NosMate: nothing
- [ ] Cast nothing for 16 seconds: 5 energy leave every second and the cards step down until none is left
- [ ] Change map with energy left: it is kept. Die or take the card off: it is gone

### The Sunchaser's Sun Wolf — BCard types 51/31, 51/41, 52/31-51 and 53/21

- [ ] Transform into the Sunchaser (4582): a Sun Wolf named after you appears beside you at your level. It walks after
      you, sits when you sit, and appears beside you once you are more than 16 cells away
- [ ] Attack a monster: the wolf attacks it too, about every 1.2 seconds. It leaves monsters nobody fights alone. Walk
      away from the fight: the wolf only strikes from beside the monster, on your screen and on another player's
- [ ] Cast Wolf Charge, Back Kick, Solar Eruption, Wolf Pack or Whirling Wolf: your own cast does no damage, a mark
      shows under the wolf, and the wolf strikes the target with its own skill, leaping to it first if it is far
- [ ] Cast Call of the Wild: you and the wolf both get its cards, and it strikes from up to two cells farther. Let the wolf die: its body goes and a new one is back within a second.
      Without the card it stays away until you cast Nature's Healing or die and revive
- [ ] Cast Nature's Healing: both of you get the healing card
- [ ] Let the wolf land the killing blow on an enemy player in the arena or in Act 4: the kill, the reputation and the
      faction points are yours
- [ ] Mount: the wolf leaves, and it is back when you dismount. Take the card off: it leaves for good

### Marks and curses on the target — BCard types 53/41, 58/51, 60/31 and 91/51

- [ ] As a Mystic Arts specialist (4485), cast Lunar Eclipse on a monster: it holds the moon mark. Your next blow does 25% more
      and takes the mark off; another player's blow is not stronger and leaves the mark
- [ ] Put Serious Injury (897) on a monster and hit it with skills: about one cast in ten is ready again at once
- [ ] Put Merling Curse (920) on a monster: it takes 20% more damage. On a player it changes nothing yet
- [ ] Put Laurena's Mighty Curse (1440) on yourself: no blow of yours does more than 20 000 damage

### Cards that follow a card already held — BCard types 81/11, 81/12, 81/41, 81/42, 91/21, 92/41 and 72/21

- [ ] As a Mystic Arts specialist (4485), `$Buff 689` (Enlightenment), then Moonlight Absorption within 5 seconds: Bathed in
      Moonlight comes with it. With Gathering Petals it is Bed of Lotus Flowers. Without Enlightenment neither comes
- [ ] Bind a monster with Bound by Moonlight, then cast Lunar Eclipse on it: Bound by the Full Moon's Light replaces the
      first binding. On a monster that is not bound only the Mark of the Moon lands
- [ ] Under Opportunity to Attack (703): Lunar Eclipse lands the Mark of the Full Moon, Bound by Moonlight lands Bound by
      the Full Moon's Light, and Crescent Moon Dance gives you Crescent Moonshade
- [ ] Withstand, let a monster hit you, then within 2.5 seconds: Lotus Seed grows four flowers instead of two, Lotus Leap is
      ready again at once, and Lunar Slice takes 75 MP per level of yours from the target. Not built yet: what Lotus Snare and
      Full Bloom gain
- [ ] As a Grim Reaper (4493), cast Time Twister: Spiritual Release. With Spirit Absorption (596) held it is Strong
      Spiritual Release and the spirit is gone
- [ ] As a gravity specialist (8523), cast Anti-Gravitational Reflection in Gravitational Equilibrium (1469): the
      Reactive Anti-Gravitation Field comes instead of the plain one
- [ ] As the archer specialist of skills 1114 to 1127, cast Rotating Arrow until its second level lands: Ambush - Preparation 1.
      The next second level turns it into Preparation 2, which later ones only renew

### Armour that adapts to critical hits — BCard types 11/51 and 31/51

- [ ] Under cards 101 (always takes criticals) and 1529 (Malleable Pelt, 7% per critical, at most 5), let a hostile
      monster hit the character: the first critical lands in full, each next one 7% lower, and from the sixth on
      they stay 35% lower (615 to 399)
- [ ] Wear item 9376 (31/51, 2%): the magic defence grows by 2% while melee and ranged defence stay as they were

### One-attack cards and healing by missing HP — BCard types 29/51 and 57/31

- [ ] Under card 1420 (29/51, ends after 1 attack), attack a monster: the first hit carries the card's bonus, then
      the card icon goes and later hits land without it (366 then 340 against a Baby Dander)
- [ ] Under card 925 (57/31, missing HP / 4), attack a monster with 40% of the HP gone: each hit gives back 10% of
      its damage as HP; at full HP it gives back nothing

### Attack in a named raid — BCard type 127 subtype 11

- [ ] Hold a card with 127/11 naming raid 0 and hit a monster inside the Cuby raid: the numbers
      grow by the card's percentage
- [ ] Hit the same monster type outside any raid, or inside another raid: the numbers do not change

### Race, place and hardcore raid bonuses — BCard types 100, 101/1x, 127/2x and 127/4x

- [ ] Hold a card with 100/41 and hit a low-level undead such as a Weak Skeleton Warrior: the numbers
      grow by the card's percentage, and a Baby Dander takes the usual numbers
- [ ] 100/31 counts on demons of the people group (Demon Servant), not on angels
- [ ] Little Death Lancer's Blessing (card 825, 101/11) raises the numbers inside the Land of Death only
- [ ] Santa Claws' Blessing (card 4241, 127/41) raises the numbers on Glacernon monsters by its second value
- [ ] Terror Time (card 4224, 127/21) raises the numbers in a raid opened with a hardcore seal, not in a normal one

### Maximum HP, concentration and no experience — BCard types 103/5x, 110/3x and 129/31

- [ ] Blossoming Wall (S) (card 3195, 110/31) raises the HP bar's maximum by half while it lasts
- [ ] Dimension Sickness (card 4324, 129/31): killing a monster gives no experience, job experience or
      specialist points, and the experience bars do not move

### Limited dodges and hits, criticals that build up, cards on attack — BCard types 108/31, 125/42 and 128/5x

- [ ] Under Words of Prophecy (card 4390, 128/51 100% once) the first monster blow shows no number and the
      HP bar stays full; the next blows land as usual
- [ ] Under the same card (128/52) the first attack on a dodgy monster always hits
- [ ] Growing Experience (cards 1720-1729, 108/31): each critical hit makes the next criticals bigger, up to
      the card's cap
- [ ] Mecha Flame Wings (card 4183, 125/42): attacking sometimes gives Flame Overclock (card 4185), and the
      hits grow while it lasts

### Damage and cards around the bearer — BCard type 104 subtypes 21, 51 and 52

- [ ] Hold card 1959 (Frost Power level 6) next to a monster within 4 cells: every 1.5 seconds the
      monster takes 8 damage per level of yours (720 at level 90), and it also carries card 1054
- [ ] A monster further than 4 cells away takes nothing
- [ ] The damage never takes a monster's last hit point
- [ ] Hold card 4428 with a second player (not in PvP) within 3 cells: every 1.5 seconds that
      player gets card 4429 in their buff bar; the bearer does not get it, and a player 4 cells or
      more away does not either (subtype 52)

### Monsters that call help when hit — BCard type 104 subtypes 31 and 32

- [ ] Give a monster a 104/31 row (FirstData chance, SecondData monster vnum) and hit it without
      killing it: the named monster appears next to it at that chance; 104/32 brings two
- [ ] A blow that kills the monster summons nothing
- [ ] Wear one of the Orc bone armours (4477, 4480, 4483) and let monsters hit you: about one hit in fifty calls a
      monster beside you that attacks the monsters around, never you, and leaves after 20 seconds

### NosMate team blessings on a kill or a knock-out — BCard type 111

- [ ] Own the four NosMates of team blessing card 1004 inside the Celestial Spire, take a hurt pet
      and partner out and kill a monster: both get back a quarter of their maximum HP, and the
      pet panel bars grow
- [ ] With card 1010 (111/21) let a monster knock out a NosMate: the character gets that share of
      maximum HP back; with card 1011 (111/22) the NosMates still standing do
- [ ] With card 1018 (111/51) each kill by the character has that chance to heal the NosMates by
      the second value; with card 1009 (111/31) a kill by the bearer can add card 1035 to it

### Pets and partners against other players

Two players in the arena, each with a pet and a partner out.

- [ ] Select the other player: your pet and partner strike them with you, and the damage shows on both clients
- [ ] Transform the partner and cast its skills on the other player: they land, and a debuff shows on the other
      player's buff bar. An area skill also strikes their pet and partner, never your own side
- [ ] Attack the other player's pet or partner: it loses HP in its owner's team panel, and at 0 HP it goes home with
      no experience, gold or drop for you
- [ ] Let your pet or partner land the killing blow: the kill is added to your battle record, not theirs. In Act 4 the
      reputation and the faction points are yours too
- [ ] Stand on the merchants' platform, or on a map without PvP: neither side's mates can strike the other
- [ ] In Act 4, select a player of your own faction: your mates leave them alone

### Dignity and NosMates

- [ ] With a dignity of -401 or lower, cast Capture on a weak chicken: "You can not capture because your dignity level is
      low." and nothing is caught; at -400 the capture is tried as usual
- [ ] With a dignity of -801 or lower, tell a pet in your Miniland to join you: "You cannot bring any NosMates because your
      dignity is too low." and it stays; summoning one from outside is refused with the same line
- [ ] With a dignity of -790 and a pet and a partner out, die to a monster: the same line shows and both are gone from the
      team panel; they stand in your Miniland

### Shop prices at low dignity

- [ ] With a dignity of -250, open an NPC shop: it shows 110 %. Buy 100 of something: the gold taken is exactly the
      total the window announced
- [ ] Pay with reputation at a reputation shop until your rank icon changes: a second player nearby sees the new icon

### Bound and activated items

Have a jewel bound to you and a timed amulet whose time has started.

- [ ] List each in the NosBazaar: "This item cannot be listed." and it stays in the bag, with no fee taken
- [ ] Offer one in a trade and press Registered: the trade closes and the chat says "Some items cannot be traded."

### Typed commands in every language

Two players on one map, the first with the Czech client.

- [ ] The help window of the typed commands lists them in the client's language, some as two words. Type
      `$Skupina pozvání <name>`: the client answers that the other player was invited, not that the person is unknown

### A GM visiting a time-space or a raid

A GM account and a player inside a time-space with one life, such as time-space 21 (map 4, cell 121, 26).

- [ ] The GM types `$Teleport <player>` and lands beside them; `$Kill` then asks the GM the open world's
      revival question, and the player's time-space goes on with no "Mission Fail" window and no dignity lost
- [ ] The GM answers at the save point and leaves the time-space; the player still plays
- [ ] The GM comes back and stays until the player wins: only the player gets the score window and the reward,
      and both are sent back outside
- [ ] The same in a raid: the lives left on the raid window do not change when the GM falls

### A party split between a time-space and the field

- [ ] With one member inside a time-space, hunt a monster both have a quest for, from either side: both quest windows
      count it, and only the player who fought gains experience
- [ ] Leave the party, invite again and drop the connection from inside: the other's party window follows each time

### A fourth partner's gear, and the family's NosMate boost

- [ ] Own four partners (Partner Slot Expansion, 1 more place each) with the fourth in the team. Open the character window,
      pick the fourth partner and double-click a weapon, an armour and a partner card in the bag: all three show in its window
- [ ] Transform it and learn a skill of its card, then log out and in: the gear, the card and the skill are still there
- [ ] Release it with gear on: refused until every piece is taken off
- [ ] After a parser run, in a family that completed quest 9172: every pet and partner has 10% more maximum HP than outside
      the family. A boss blow that takes 10% of the maximum HP takes it from the maximum without the boost

### Speed and stuns of pets and partners

- [ ] A pet walks 2 faster than its monster.dat speed, whatever its owner's speed: the last value of its `cond` shows it
- [ ] After a parser run, order a pet and a partner in a skin (Skin for Bob, 1103) to walk the same distance: the partner, who is as fast
      as the pet without it, arrives first
- [ ] Transform a partner in a card with a speed bonus (4807): it keeps up better, and is back to its own pace once
      it turns back
- [ ] Let a monster stun your pet, then order it to walk: it stays where it is until the icon beside its portrait is gone
- [ ] With a pet and a partner out, cast Blood Oath, let a monster kill you and revive on the spot with Seeds of Power:
      both stand beside you, and the icon beside each portrait is still there until its time is up

### Items refused on a pet

- [ ] Put a 6-star pet in a plain Pet Bead: "The bead cannot contain a 6-star pet."; put a lower one in a Pet Trainer Bead
      (8570): "Can only contain 6-star pets."
- [ ] With a Pet Basket active, let a monster knock your pet out (automatic revival on, Seeds of Power held), then press the
      basket button: "Your pet is dead. You cannot use it." and the warehouse stays closed until the pet is back
- [ ] Use Special Pet Food (2187) on a pet left in the Miniland: "You can only use it if your pet is accompanying you."
- [ ] Select another player's pet and use pet food: "You cannot use it on other players' NosMates." and the food is kept

### Summoning a NosMate

- [ ] Use a NosMate Summoning Book (2419) on a pet in your Miniland, leave, and summon it from its icon: it comes. Use the
      book's remover (2677) on it: the icon is gone and it can only join you in the Miniland again
- [ ] Ride a mount in your Miniland, click a pet that stays there and press Company: it leaves the map, the pet it
      replaces is back on its spot, and it stands beside you once you dismount

### Guardian angels on a knocked-out pet or partner

- [ ] Hold a pet Guardian Angel (2089) with a pet in the team and let a monster knock the pet out: it
      is back beside you about a second and a half later with half its health and one angel is gone from
      the bag; nothing is said about it
- [ ] Do the same with only a partner Guardian Angel (2329) held: the pet is sent home as before, while
      a knocked-out partner comes back
- [ ] With the 100% angel (2664) the pet comes back with full health
- [ ] In a family that won Guardian Angel Preservation Boost (Level 2), hold five pet angels and let the
      pet fall again and again: about one fall in five leaves the angel count unchanged

### Partner skill cards on the partner and its owner — BCard type 126 subtype 11

- [ ] Put partner SP card 8718 on a partner, transform it and cast its first skill (Blood-Sucking) on a
      monster: card 3063 lands on the partner and on its owner, both icons show
- [ ] A skill without the row leaves the owner's buff bar unchanged

### Partner skill on one ally — BCard type 129 subtype 41

- [ ] Put partner SP card 8877 on a partner, transform it, select the partner and cast its third skill (Holy
      Dimensional Pulse): the cast plays, the partner shows cards 3154 and 3147, the owner shows 3147 and
      the skill's cooldown starts
- [ ] With a second player and their partner beside you, select that partner and cast it again after the
      cooldown: card 3154 lands on their partner

### Partner skill cooldowns

- [ ] Transform a partner, cast one of its skills and wait for the skill's cooldown: its icon lights up
      again and the skill can be cast a second time
- [ ] Cast a skill with a cooldown longer than a minute, turn the partner back and transform it again as
      soon as possible: the icon still shows the rest of the cooldown

### Partner skill ranks pick the card a skill causes

A partner skill names the F card of a family of seven (F, E, D, C, B, A, S, cards 2000 to 3999), and the
rank the partner learned the skill at picks the card its cast causes. Its level-scaled values are
multiplied by the rank instead of a level: x0.3 at F, x0.5, x0.8, x1, x1.2, x1.5, x2.5 at S.

- [ ] Put Foxy's partner card 4807 on a partner with its second skill (Nine Tails!, 1293) learned at
      rank F, transform it and cast that skill: Fluffy Tail (F, card 2105) lands on the partner for 5 s
- [ ] Learn the skill again until it is rank S and cast it: Fluffy Tail (S, card 2111) lands instead,
      with its own icon and animation, for 10 s, and the skill tooltip names the same card
- [ ] A monster or pet casting a skill that names one of these cards still causes the card it names
- [ ] Put a partner card whose first skill raises attack by a level-scaled value (Ruthless Axe Attack
      1235, +75 melee attack) on a level 60 partner and hit a monster at rank C, then at rank S: the
      damage grows by about 75, then about 187 attack, not by 75 x 60

### Pet and partner names and unlearned partner skills

- [ ] Take out a pet and a partner you never renamed: above their heads, in the pet window, the partner
      window and the party panel each shows the creature's name in the client's language; rename the pet
      with a Name Tag and its new name shows everywhere instead
- [ ] Put Foxy's partner card 4807 on a partner with its first two skills learned and the third not, and
      transform it: the partner skill bar holds two skills, the third slot stays empty, and casting from
      that slot does nothing
- [ ] Open Character Info on that partner: the third skill shows as not learned yet, double-clicking it
      once the card's agility is full still learns it, and after transforming again the bar holds three
- [ ] A second client watching the transformed partner sees the same look and name as on the official server

### Partner gear and card stats

- [ ] Put gloves and boots with resistances on a partner and open Character Info on it: its defences
      and resistances include theirs
- [ ] Put Fiona's partner card 4818 on it and transform it: the window shows the Shadow element and the
      card's 12/9/9/12 resistances on top of the gear's; turn it back and they go again
- [ ] Note the blows a fire monster deals the untransformed partner, then transform it: the blows now
      follow the Shadow element's matchup against fire and the partner's added fire resistance together

### Turning gear into partner gear

At a Teoman Topp with "Partner Equipment" on his shop's buttons, with River Sand (1027) and gold in the bag.

- [ ] Put a sword in the window: it asks for as much sand as the sword's level and 2,000 gold plus 300 for each level.
      Confirm: the sword's cell holds a Weapon for Partner (Melee), whose details show the sword's level, attack,
      rarity and upgrade
- [ ] Do the same with a crossbow, a robe and a champion armour: they become the ranged weapon, the magic armour and
      the champion armour for partners
- [ ] Try a weapon with shell options, then one with runes: each is refused with its own line and costs nothing
- [ ] Use an identified weapon shell on the Weapon for Partner: "You cannot add options to your partner's items." and the
      shell stays in the bag. Put a champion Weapon for Partner in the Carve Runes window: "Cannot be used."
- [ ] Give the weapon to a partner of its attack type: the partner's attack goes up by the weapon's. A partner below
      the weapon's level is refused
- [ ] Turn a weapon with effects of its own (a champion one): the piece's details list them, and they work for the
      partner wearing it; one that raises the maximum HP (Armour of Stamina, 98) raises the partner's
- [ ] With that armour on and the partner at full HP, mount and dismount, then log out and in: it is still
      full each time
- [ ] Log out and in with the piece in the bag and on the partner: its details stay the same
- [ ] Turn a weapon that cannot be traded (the Martial Artist Starter Pack's, 4756): the partner's weapon cannot be
      put in a trade, a private shop, the NosBazaar or the family warehouse, sold to an NPC or dropped either

### Pet food and the NosMate Summoning Book

- [ ] Capture or receive several pets and two partners in a row, dress both partners, then log out and in: each pet and
      partner keeps its place in the window, and each partner its own gear
- [ ] Capture or receive a new pet: the pet window shows no summoning book symbol, and using a NosMate
      Summoning Book (2419) on it adds the symbol with the client's "used" line
- [ ] Use the NosMate Summoning Book Remover (2677) on that pet: the symbol goes and the client names
      the pet; using a second one says the pet has no book effect and keeps the item
- [ ] Feed Premium Pet Food (2663) to a pet: its loyalty bar is full and its level does not change;
      with loyalty already full the food stays in the bag

### Glacerus raid amulet

- [ ] Without the Mystical Glacier Stone (4504) worn, use a Glacerus raid seal (5512): the client
      says you cannot take part without the stone, no team opens and the seal stays in the bag
- [ ] Wear the stone and use the seal: the team opens as usual
- [ ] Invite a player who does not wear the stone and have them accept: they are told the same line
      and do not join
- [ ] With a two-player team that both wear the stone, have the member take it off, then start the
      raid at the gate: it does not start and the member is told the line
- [ ] Put the stone on: a line in the chat says how many times you can still take part in the "Glacerus the
      Ice Cold" raid today, 5 before any win; joining a team and entering the raid show it again, in red
- [ ] With at least five members who all wear the stone, win the raid: the line says 4. After a member's fifth win of the day the gate refuses the team and that member reads
      the yellow daily-limit line

### Dropping out of a raid while down

- [ ] In a raid, fall (`$Kill`) and close the client before the 20 s revival. Log back in: the
      character stands on the raid gate's map, on its feet, and the team shows one life fewer
- [ ] Close the client while standing in the raid instead: the character comes back at the same spot
- [ ] Fall, close the revival notice, press the exit button of the raid team panel and confirm
      "Stop the raid?": the character is back at the gate at once, without waiting for the revival

### A teammate down at the raid gate

- [ ] Form a raid team, `$Kill` one member on the gate's map and start the raid while their revival
      question is open: they enter the raid on their feet with 1 HP and can move and fight

### A raid box with no room for it

- [ ] Pull the last lever of a raid's first room: its door opens within about a second, not in the same instant.
      Kill the boss: the win banner and the boxes come about two seconds after it falls, and everyone is sent
      out about 30 seconds after the fall
- [ ] After the win banner, wait: the boss's items fly out about six seconds later, and the gold about two seconds after
      them, both from where it fell. Win the same raid again: its own item is there again, the others differ
- [ ] Fill the bag the raid's box goes to and win the raid (or a Glacernon raid): the box arrives as a parcel, and
      can be taken from the postbox once there is room. With 20 parcels in the postbox as well, it is the 21st
- [ ] With the bag full, win a wave prize of the Instant Combat, a Rainbow Battle or an Arena of Talents match: the prize
      is named in the chat and arrives as a parcel, also when the postbox already holds 20

- [ ] With 999 999 990 gold, win an Instant Combat or an Icebreaker, clear a time-space or finish a quest that pays gold:
      the line saying the most gold is reached shows, the purse stops at 1 000 000 000, and the reward line names 10 gold
- [ ] Win an Instant Combat with room for 10 additional specialist points. The line names 10 points.
      Win again at the limit and there is no line about additional specialist points

### Levelling past a raid's range inside it

- [ ] Start a raid at its highest level and `$Lev` above it before the boss falls: the raid box still comes.
      A member already above the range at the start gets no box and is told so on joining

### Extra raid box from worn items — BCard type 126 subtype 41

- [ ] Wear a piece or title carrying 126/41 (for example mini pet 8764) and finish a raid: at its
      chance a second raid box comes, as it does for the Collector's Guide

### Explosions — BCard type 29 subtype 21 on a monster or its skill, and monsters that disappear after hitting

- [ ] Hit a Wiggy Wiggler (226) or a Wiggler (227) and let it attack: a Small Wiggler (229) appears
      and runs at you. Have a second character two cells from it and a third four cells away: when
      its blow lands, which shows next to no damage, the first two each lose 500 HP with a flash
      (effect 194) and no damage number, the third loses nothing. When its blow misses, nobody loses
      anything. Either way the Small Wiggler collapses and is gone
- [ ] The same with an Angry Wiggler (228), whose Small Wiggler (231) deals 1200
- [ ] As a Magician with Fire Bolt (262) and its upgrade Flame Explosion (374) learned, cast Fire Bolt on a
      strong monster: about 6 times in 10 it flashes (effect 194) and loses your level times 4 HP more than
      the damage number says. A monster beside it loses nothing. Without the upgrade it never happens
- [ ] Drink a Mighty Shield (1071): "You are under the effect of Invincibility Shield." shows. For the next 30
      seconds neither the Small Wiggler's explosion nor the cry of a Mandra (19) you kill takes any HP
- [ ] A monster standing next to the Small Wiggler takes nothing from the explosion
- [ ] Damage the Small Wiggler without killing it before it explodes: no experience, gold or drop
      comes from it
- [ ] Not verifiable yet: whether an explosion can kill; here it leaves its victims at 1 HP
- [ ] Find a monster that casts skill 958 or 1215 (Gigantic Lava Eruption), with a second
      character inside the radius the skill's type 29 subtype 21 card gives and a third outside
      it: when the skill lands, everyone inside loses the card's damage with a flash, the one
      outside loses nothing, and no monster around the caster is hurt by the blast
- [ ] Not verifiable yet: whether 1215's radius and damage are meant as they are in the data or
      scaled by the caster's level; no trace of the skill shows its numbers
- [ ] Kill a Lanetan (154) standing next to it, with a second character five cells away: about 0.7
      seconds after it falls you flash and lose 550 HP (ten times the Lanetan's level), without a
      damage number; the one farther away loses nothing. Killed from more than four cells away it
      hurts nobody. The Thousand-Year-Old Potato (592) does the same for fifteen times its level

### Monsters on the player's side — BCard type 77 subtypes 1 and 2

Have an Inferno partner (2105) or a Ninja Bushtail partner (841) in the team, and fight a group of
monsters with it.

- [ ] About one partner attack in ten, one to three Mini-Infernos (2104) or Mini Ninja Bushtails
      (845) appear on or next to the partner, before its blow lands
- [ ] Each one attacks a monster, never you or another player, and collapses by its own hand right
      after the blow; the partner's HP bar rises by 3% of its maximum for each one that hit, with
      the effect drawn from the summon to the partner
- [ ] You cannot select-and-attack a Mini-Inferno, and your area skills pass over it
- [ ] Target one: its window shows the partner's level
- [ ] One that finds nothing to hit collapses about five seconds after it appeared, and the partner
      gets nothing back
- [ ] Call the partner back: its Mini-Infernos collapse at once
- [ ] In a time-space, a room whose last monster dies while Mini-Infernos are around still clears,
      and their deaths add nothing to the kill counter or the score
- [ ] In a time-space, plant a trap in a cleared room and walk out while it stands: the room stays
      filled in on the mission map
- [ ] Clear room 14 of time-space 520, which brings monsters to another room: it fills in at once
- [ ] Not verifiable yet: in the packet trace the Mini-Infernos never walk and a blow out of reach
      is reported as out of range; here one walks up to a monster beyond its reach. The trace also
      gives the player experience for a monster a Mini-Inferno finished, while here its blow counts
      as the partner's, like the partner's own

### Traps set by a skill — BCard type 69 subtype 1

With a character that has the skill, stand among a few monsters and use Rapid Retreat (1634).
Repeat with Giant Swirl (1108), Mobile Trap (1116), Fog Arrow (1120) and Gravity Grenade (1738).

- [ ] Rapid Retreat drops its monster 2719 and Mobile Trap 1436 on the cell you stand on when the cast ends
- [ ] Giant Swirl drops 1439, Fog Arrow 1438 and Gravity Grenade 1489 on the cell you aimed at, however far
      from you it is
- [ ] It never attacks you or another player, and you cannot select-and-attack it
- [ ] Target it: its window shows your level
- [ ] It goes away with you when you leave the map
- [ ] Not verifiable yet: in the packet trace another player's Rapid Retreat trap casts skill 1639
      once on a monster about 1.4 s after it appears and then dies by its own hand. A trace of your
      own cast is still needed to tell how long a trap waits and what it uses for its stats

### Fire mines — BCard type 48 subtype 2

As an Archer wearing Fire Cannoneer (911) at specialist level 16 or more, stand a few cells from a
group of monsters (`/mnt/project-files/pr-shots/fire-mine/scene.sh` sets this up on Chicken Farm Path
with Fire Mine on key 2), transform and cast Fire Mine (920).

- [ ] Three Fire Mines (946) appear on or next to you when the cast ends
- [ ] Each one runs at a monster, explodes on it and collapses; it never goes for you or another player
- [ ] Target one: its window shows your level
- [ ] A mine that finds nothing to hit collapses about 21 seconds after it appeared
- [ ] Not verifiable yet: what the explosion (skill 516) takes its damage from; here it uses the
      mine's own data at your level, as the Mini-Infernos do

### Bomber — BCard type 48 subtype 1

As an Archer wearing Fire Cannoneer (911), stand among a few monsters, transform and cast Bomber (915).

- [ ] A bomb (945) appears on or next to you when the cast ends, and it neither moves nor attacks
- [ ] Cast Bomber again within 40 seconds: the fuse plays, the bomb blows up at once, every monster
      within seven cells takes damage, and the bomb is gone
- [ ] Cast Bomber a third time: a new bomb is planted
- [ ] A bomb you leave alone collapses by itself about 41 seconds after it appeared, hurting nobody

### Dark Clones — BCard type 80 subtype 1

As a Mage wearing 4491, transform, stand a few cells from a group of monsters and cast Super Abracadabra
(1138) on one of them. The database needs the parser run again first.

- [ ] The skill itself does no damage; three or four Dark Clones (2112 to 2115), all different, appear
      within two cells of you
- [ ] About a second later each casts one area spell at your target and collapses
- [ ] A clone whose target is already dead goes for another monster near it; one that finds none
      collapses by itself after about five seconds
- [ ] Monsters the clones kill count as yours
- [ ] Not verifiable yet: why one of the four sometimes stays away; here three or four are equally likely

### Soul Spiders — BCard type 26 subtype 21

As a Voodoo Priest (4583), stand a few cells from a monster, transform and cast Soul Spider (1642) on it.

- [ ] The three spiders run to the monsters near them and explode: each hurts what it reaches and is gone

### A player's summon in PvP — BCard type 26 subtype 21

In the arena or Act 4, as a Holy Mage (906) with a party member and an enemy player beside you, try
Holy Totem (872).

- [ ] Try with little Holy Energy, then just short of full. Neither attempt summons a totem or starts the cooldown.
- [ ] Fill the bar to 100 and cast again. Stand beside the totem without casting. It takes 10 Holy Energy every
      two seconds, six times, and disappears about 12 to 13 seconds after the cast with 40 energy still left.
- [ ] You and your party member get Power of the Holy Totem (card 4020); the enemy player does not
- [ ] Cast it beside monsters: the totem never strikes them and their HP stays full; it only hands out its card
- [ ] Power of the Holy Totem is announced once. Its icon stays without blinking and disappears about two seconds
      after the totem goes. "You have lost…" comes once.
- [ ] Not verifiable yet: whether the enemy player can hit the totem (#5489)

In the arena, on an enemy player standing beside you:

- [ ] Bomber (915) cast twice, Fire Mine (920), Meteor Storm (1331), Super Abracadabra (1138) and a trap (1120)
      the enemy walks into: each hurts the enemy, at half the damage a monster takes, and none hurts you or a
      party member
- [ ] The same casts on a map without PvP leave the other player alone

### A pet's or partner's support skill in PvP

In the arena or Act 4, with a pet that has a group buff out (Skelekat Groom 2696, Ghost 1575), a party
member and an enemy player with a pet of their own beside you:

- [ ] Shift+R: the buff lands on your pet, on you and on your party member, and not on the enemy or their pet

### Summons when MP runs out — BCard type 38 subtypes 11 and 12

Carried on the CARD row of the Weak Skulls (238-240, 258-260), Jajamaru's Pot (433), the Giant
Bird's Eggs (797, 798) and Valakus' Eggs (2013, 2016).

- [ ] Empty one of these monsters' MP with an MP leech (`DrainAndStealLeechEnemyMp`, on a skill or a
      debuff such as Mana Drain, card 228): the moment its MP reaches 0 the monsters its card names
      appear on its cell, as many as the card says
- [ ] A leech that leaves it some MP calls nobody, and further leeches once it is at 0 call nobody else
- [ ] Leave a Weak Skull (258) alone: about 21 s after it appears it dies by its own hand and one Furious
      Skull (255) appears on its cell; a Weak Skull 259 gives a Cursed Skull (256) the same way
- [ ] An ordinary monster next to it keeps its MP

### Meteorites — BCard type 83 subtype 4

As a Magician wearing Archmage (SP 4487), stand a few cells from a group of monsters, transform and
cast Meteor Storm (1331) on a cell among them.

- [ ] Ten meteorites plus one per five character levels (25 at level 76) appear around the aimed
      cell, up to five cells away and never in its row or column
- [ ] Each one falls on its own between about one and eight seconds later, hits the monsters
      around it and disappears; it never hits you or another player
- [ ] Monsters killed by a meteorite count as yours

### HP and MP leech and transfer — BCard type 21 subtypes 3 to 5, 51/2, 22/3 and 20/5

- [ ] Hit a monster with a skill that leeches HP (`/mnt/project-files/bcard-effects/reset-leech.sh`
      gives Tester's skill 262 a 100% leech of 500 HP and drops Tester to 200 HP; key 1 casts):
      Tester's HP bar jumps by 500 on each cast and the monster loses 500 more than the hit
- [ ] A leech marked per level takes its amount times your level: Blood Chains (skill 724, 50% chance) takes
      450 HP at level 90
- [ ] A leech never kills: a target left with less HP than the leech stays at 1 HP
- [ ] Let a Ginseng Plantlet (290, map 49) hit you: 150 floats over you next to the damage of the blow, and the
      plantlet glows
- [ ] An MP leech takes no more MP than the target has, and a "convert the enemy's HP into
      your MP" skill fills your MP bar instead of your HP bar
- [ ] A monster carrying the leech (monster 3425 has 15% / 2500 HP) takes HP from you
- [ ] As a swordsman of job level 35 or more, wear the Ninja card (`$CreateItem 902`), select another
      player with a full MP bar and use Chain Attack (skill 825, 60% chance of burning 30% of the
      remaining MP) until it rolls: their MP bar drops by 30% of what they had, and Cross Cutting (823)
      burns 10% on a 15% chance. A miss burns nothing
- [ ] As a mage of job level 55 or more, wear the Dark Gunner card (`$CreateItem 914`, at SP level 12 for
      Evil Potion, skill 952) and cast Evil Potion on a monster with HP missing on your side: after the
      card's delay, every 2 seconds a red number of 7 x your level rises from the monster and a green one
      of the same size from you, your HP bar fills by it and the monster never goes below 1 HP
- [ ] Let a Fernon's Spirit Mage (monster 2564, map 245) hit you until its skill 1471 puts Mana Drain
      (card 228, 5% chance) on you: every 2 seconds your MP bar drops by 3 and the mage gains them;
      while it lasts your own hits leech nothing
- [ ] As a martial artist wearing the Mystic Arts card (`$CreateItem 4485`), land Shockwave (skill 1606)
      on another player until Internal Injuries (card 695, 20% chance) shows on them: each skill they
      cast, the basic attack included, costs them 5 HP per level of yours on top of its MP, with a red
      number over them for everyone on the map, and never their last HP
- [ ] Not verifiable yet: Lich Magic (cards 653 and 654, 12% and 25% of the remaining MP every 2
      seconds) only comes from Yertirand's skill 1508, and Deadly Poison (card 60, 250 HP per cast)
      only from monsters whose on-hit cards are not applied yet, so neither can be put on a
      character in game

### Elemental resistance — BCard types 13 and 14

- [ ] A buff that raises your resistance to an element reduces the elemental damage you
      take from it
- [ ] A buff that lowers the enemy's resistance raises the elemental damage you deal
- [ ] A card that changes resistances by a percentage scales what the target has: under Plague Carrier
      (2573, 20 % less) a monster with 100 fire resistance counts as 80, one with 30 as 24, and one with none
      takes the same damage as before
- [ ] An "all elements" effect applies to each of fire, water, light and dark rather than
      being ignored

### Elemental damage taken — BCard types 90 and 98

- [ ] Under Elemental Shield +9 (card 1789) the elemental hits you take lose 60% of their elemental part; the
      part your armour works on stays, and so do your own hits on others
- [ ] Under Curse of the Pharaoh (S) (card 2587) the elemental part of the hits you take grows by 15%
- [ ] An armour rune with "elemental damage taken is reduced" does the same as the shield by its percent
- [ ] Fire hits on a Mini Fire Devil (671, on no map: place one) lose 90% of their elemental part on 4 in 10 blows,
      and its own fire hits never do

### Multiplied attack and defence — BCard types 34 and 35

These state a factor, not a percentage, so the change is meant to be obvious rather than
subtle: a card worth 5 is fivefold.

- [ ] A buff carrying "defence is multiplied" makes the same monster's blows land for a
      small fraction of what they did a moment earlier
- [ ] The melee, ranged and magic subtypes each move only their own defence: check with
      three attackers, or one attacker switching weapons
- [ ] A buff carrying "attack power is multiplied" makes your own numbers jump by whole
      multiples, not by a few per cent
- [ ] The decreasing half halves rather than taking a couple of points off

### Debuffs that grow with the level

A value that scales with a level is "so much per level". The data needs a re-import (run the
parser) after a change to how these are read.

- [ ] Under Resurrection Side Effects (card 44, 2 per level) at level 30, your own hits do about 60 less
      and the hits you take about 60 more, also when the defence is already below 60
- [ ] The character window (`p`) counts worn gear, the specialist card, titles, medals and training courses, never
      a running effect: with `$Buff 44` or `$Buff 153` its attack and defences stay as they were, also after
      changing a piece of gear, changing map or letting the effect run out

### The equipped fairy's element — BCard type 96 subtypes 0 and 1

- [ ] With a fire fairy worn, note a fire skill's hits on a monster, then gain an effect that
      raises "the equipped fairy's element" (an Elemental Blessing buff, or gloves such as
      Steam Gloves): the same skill hits harder
- [ ] Take the fairy off with the effect still running: the hits drop back to no elemental
      bonus at all, the effect does not stand in for a fairy
- [ ] An effect that lowers the fairy's element makes the same skill hit softer
- [ ] Without a specialist, wear a fairy and gear that adds element points (Magmaros' Gloves): the basic attack and
      the class skills without an element hit harder than with the fairy off, and a higher fairy rate changes nothing
- [ ] Transformed, a skill without an element gains nothing from the fairy

### Fairy Booster look and the info card

- [ ] Wear a fairy and use a Fairy Booster (1296): the fairy floating behind the character
      switches to its boosted look at once, for you and for anyone on the map
- [ ] With the booster running, leave the map and come back with a second client watching: it draws the
      boosted fairy on your return, not the plain one
- [ ] When the booster ends or is removed, the fairy goes back to its normal look
- [ ] Open Character Info (P) and cast Power of the Volcano (card 512): the percentage beside the fairy's element
      goes up by 10, by 30 with a Fairy Booster, and only the booster changes how the fairy looks
- [ ] With the booster running, double-click the fairy in Character Info (P): it stays worn and the
      line "You cannot unequip fairies whilst a Fairy Booster is being used." shows. Once the booster
      is gone, the same double-click takes it off
- [ ] When a timed bonus with a bar icon (Fairy Booster, Soulstone Blessing) runs out, the red chat
      line "The effect has ended as the time has run out." shows, then its icon leaves
- [ ] With a Fairy Booster running, log out and back in, or take a portal: the red line "Remaining time of
      Fairy Booster is N minutes." shows on arrival, and again every 10 minutes
- [ ] Wear a fairy one kill short of its next element point and kill a monster near your level: the
      line in the middle of the screen reads "<fairy name> has levelled up." with the fairy's own name.
      On the kill that takes it to its maximum it reads "<fairy name> has reached the maximum level."
- [ ] Right-click a player whose fairy has grown past its base element: the info card shows the
      base element plus what the fairy has grown, the same figure as the fairy's tooltip
- [ ] Put on a specialist card and right-click your portrait: the info card's portrait is the
      specialist's, like the HUD's. Take the card off and open it again: the plain class portrait
      is back

### Casting range

A targeted skill reaches its range plus one cell, measured on the truncated diagonal
distance the walk check uses.

- [ ] Give a character a specialist card stored without a level (`SpLevel` 0, for example card
      901) and right-click it in the card inventory: its window opens at level 1 instead of
      the server dropping the connection
- [ ] Cast a targeted skill at a monster from inside its range: it lands
- [ ] Back away until the monster is more than range + 1 cells off and cast again: the
      cast is refused, the auto-attack stops, no mana is spent and the skill does not go on
      cooldown
- [ ] Step back in and cast immediately: it lands, so the refused cast started nothing
- [ ] Attack a large monster, yourself and with a pet: each cell of its size (the last but one number of its
      `SETTING` line in `monster.dat`) lets the blow land from one cell further away. A small monster with a slow
      blow is not hit from further away than any other
- [ ] Drop below a targeted skill's mana cost and cast it at a monster: "You don't have enough MP
      to cast the spell." appears in the client's language with its sound, nothing is spent
      and the character can move and cast at once
- [ ] A skill centred on yourself (a buff, an area around you) still casts with nothing
      in reach
- [ ] Select a monster far away and cast an area skill centred on yourself: the cast is
      refused; walk up until the monster is inside the area and cast again: it lands, and
      only the monsters around you take damage, not the ones around the selected monster
- [ ] A melee skill whose data has no range (most basic attacks) lands next to a monster and
      is refused from two cells further away
- [ ] Cast while walking: the hit lands and you are not pulled back to an old cell

### Cast time

A skill's cast time (Skill.dat) is waited out on the server, after a `ct` that shows the wind-up. It counts
tenths of a second for a player and fifths for everyone else, and the blow lands one of them early.

- [ ] Cast Slingshot (203, cast time 10) at a monster: a cast bar and charging effect appear over the
      character, and the damage lands 0.9 seconds later, not at once
- [ ] A second character next to you sees the same wind-up
- [ ] Kill the target with another character during the wind-up: the cast still plays and hits nobody, not even
      monsters beside the target, the MP is spent and the skill goes on cooldown
- [ ] A monster with a cast-time skill stops chasing while it winds up, then resumes
- [ ] A monster's cast time counts fifths of a second, less one: Lord Draco's breath (1223, cast time
      10) lands 1.8 seconds after its `ct`, a fireball's blast (1231, cast time 15) 2.8 seconds after
- [ ] A pet's or partner's skill winds up the same way as a monster's: one with cast time 6 lands a second after its
      `ct`, and its slot starts cooling down then. You can walk and attack meanwhile
- [ ] A plain blow of a monster, pet or partner whose basic attack has a cast time (monster.dat ZSKILL, sixth column)
      lands after it: 0.2 seconds after the `ct` for a 2, 0.6 for a 4, at once for a 0 or 1
- [ ] A monster's cooldowns start as its blow lands, not as the cast begins: Lord Draco's next move
      comes two seconds after a breath lands
- [ ] A monster's basic attack skill reaches as far as its basic range when that is the longer: the
      fireballs (2048, basic range 20, skill range 1) cast from where they stand at a player 20 cells away
- [ ] A skill a monster casts on itself with an area (1231) shows on the monster and hurts whoever is
      within that area of it; the player it was looking at, when further away, is untouched

- [ ] A mage under Mage's Blessing (card 1007, "magic attacks are increased by 35%") hits a
      defenceless monster harder with the basic attack than without it; Swordsman's and Archer's
      Blessing (1006, 1008) do the same for melee and ranged attacks only
- [ ] The same blessing raises a skill with its own attack, and a hit with a +10 weapon, by 35 % of the whole
      attack: the weapon's upgrade and the skill's own attack count too

- [ ] Hit an Eggy (383, "the damage causes HP to decrease by 25%") with any attack: each hit
      takes 25 of its 156 HP and the seventh one kills it, however strong the attacker is

### Refused casts

A refused cast is cancelled with its cast id, or with the skill's number when the chat says why (not enough MP,
a missing item, no ammunition, an interrupted cast, a card forbidding its attack kind). A skill on cooldown,
a dead target, a stunned caster or an attack aimed at yourself only ends the cast; an attack on an NPC also stops
the auto-attack. Refusals no packet trace shows yet (out of reach, an unknown skill, a ground cast) still stop
the auto-attack.

- [ ] Cast a skill, then cast it again before its slot is ready: nothing is hit, the client
      does not freeze in a casting pose, you can walk and cast another skill at once, and the
      monster stays targeted as it does after a refused cast on the live servers
- [ ] Attack a monster next to a portal and step through while attacking: in the next map you can
      walk and attack at once, and the packet log shows `cancel 2` if the cast arrived too late
- [ ] Hold the basic attack on a monster another character kills: the auto-attack ends the
      way it does on the live servers and the client stays responsive
- [ ] While stunned (a Blackout), press a skill: the cast is refused, and once the stun ends
      the next cast goes through without re-selecting the monster
- [ ] While stunned (a Blackout), click somewhere to walk: you stay where you are, and once the stun ends you walk at
      your usual speed without having to do anything first
- [ ] Under Blind (card 37, ranged attacks not allowed) an archer's skills are refused with
      "You cannot use this skill here." in the chat, while an adventurer's punch still lands;
      under Flash Freeze (card 2280, magic attacks not allowed) a mage's attack skills are
      refused the same way
- [ ] Hold the basic attack of Flame Druid (4580) on a monster: it strikes about once a second and hardly ever
      skips a blow, and no "You cannot use it yet." shows in the middle of the screen
- [ ] A pet's skill pressed again too early says "You cannot use it yet." in the chat
- [ ] Attack an NPC (a shopkeeper, a time-space ally or your own pet): the cast is refused and
      the red auto-attack arrow turns into the yellow selection arrow
- [ ] Drop below a skill's mana cost and cast it, then back out of reach and cast: each cast
      is refused and the client stays responsive; note whether the auto-attack stops, as
      no trace shows these yet

### Buffs on a target

- [ ] Have a second character drink an Attack Potion, then click them: the potion's icon shows
      under their HP and MP bars. A permanent buff (a fairy booster) does not.
- [ ] Group with that character first: within a few seconds the same icon shows next to their
      bar in the group window. Their portrait there shows their specialist only while they are
      transformed.

### Lasting buff effects

Cards flagged in Card.dat (fourth STYLE value) keep their effect drawn on the bearer while they run, such as
Karate Block (card 666, the martial artist skill 1528).

- [ ] Cast Karate Block next to a second character: its effect appears on you on both screens and stays
      until the buff ends, then goes on both screens.
- [ ] Cast it again while it runs: the effect starts over instead of doubling.
- [ ] With it running, take a portal: the effect is drawn on you again on the new map. Have the second
      character arrive after you: they see it on you as well.
- [ ] Die with it running: the effect goes with the icon.

### Buff lines

The line is a white message under the buff icons at the top left, gone after about five
seconds. It is not written in the chat, so look right after the icon appears.

- [ ] Drink an Attack Potion: "You are under the effect of Attack power increased." shows
      under the buff icons. Drink a second one while the first still runs: no second line.
- [ ] Wait for that buff to run out: "You have lost the Attack power increased effect." shows
      there before the icon goes.
- [ ] Die with a buff running: the icons go without a line.
- [ ] Watch a second character drink a potion next to you: no line appears on your screen.

### Effects with their own chance

Some cards give each effect its own chance (third value of each 1ST/2ST group in Card.dat). Guard Dog's
Snarl (card 322, from the Crystal Cave Guard Dog's skill 561) blocks attacks with 50% and lowers light
resistance by 30 with 50%, rolled once each time the card lands.

- [ ] Let a Crystal Cave Guard Dog land Snarl on you several times: the icon always shows, but only about
      half the time are your attacks refused while it runs.
- [ ] Not verifiable yet: the light resistance drop, since the character window keeps its login values
      until stats are resent on a buff change (#4017).

### Delayed side effects

A card's 2ST effects start only once its Delay (TIME c2, tenths of a second) has passed. Deadly Poison
(card 25) lowers hit rate at once; 10 seconds later it takes level x 5 HP with a 50% chance.

- [ ] Get Deadly Poison from a monster that inflicts it: nothing happens to your HP for 10 seconds, then
      about half the time your HP drops once by five times the caster's level; it never takes the last point.
- [ ] `$Buff 25`: the chat says you are under the effect of Deadly Poison, and 10 seconds later a second
      line in the same colour says its side effects have started.
- [ ] `$Buff 965` (Fog of Fear, 30 seconds, side effect after 29.9) at full HP: when the icon goes, the HP is down
      to 1 every time, and the chat says the side effects have started before it says the effect is lost.
- [ ] Cast Power of the Volcano (Volcano specialist, card 512), wait for its cooldown and cast it again: the
      fairy's percentage stays 10 higher throughout, and the second cast adds no line to the chat.

### Debuff resistance

- [ ] Let a monster whose skill causes Blackout hit you: Blackout lands on every hit that
      connects
- [ ] Wear the Monkey Hat ("high chance of protection from Blackouts") and repeat: Blackout
      lands only now and then (about one hit in ten)
- [ ] Wear the Antique Mask ("60% resistance to the effect: Flame Poison and lower") and let
      Flame Poison be put on you repeatedly: it lands on about two attempts in five instead of
      every one, and a weaker card of the same family is resisted the same way
- [ ] Each time a player resists a bad card, they read so in white in the chat
- [ ] `$Buff 153` (Wolf Spirit), then `$Buff 75` (Wind Walker, the weaker card of the same family): Wolf Spirit
      stays and nothing is said. The other way round Wolf Spirit takes the place of Wind Walker

### Costume attack and defence bonuses

- [ ] Wear Flower Hairpin ("All attacks +5%"): every hit, critical or not, does 5 % more; the attack range in the
      character window stays the same
- [ ] Wear Denim Clothing ("All defence stats +5%"): every defence rises by 5 %

### Debuffs that weaken your hits

- [ ] Under Lethargy (S) ("100% chance to reduce damage by 30%"), your auto-attacks on a monster
      deal about 30% less than without it; when it wears off they return to normal

### HP gained or lost from your own hits

- [ ] Under Spooked (S) ("HP is decreased by 40% of the damage dealt"), each auto-attack on a
      monster costs you 40% of its damage, never more than half your maximum HP in one hit
- [ ] Under Giantism with HP missing, each landed hit heals you by its share of the damage, never
      more than 10% of your maximum HP for one hit, up to your maximum HP

### Mana Shield-type buffs

- [ ] Under Mana Shield ("heal 25% of inflicted damage by reducing MP"), let a monster hit you:
      a quarter of each blow comes off your MP and only the rest off your HP
- [ ] With less MP than that quarter, only the MP left is used and the rest of the blow hits HP
- [ ] Let a Weak Spike Boing (172) hit you: each hit also takes 70 MP, and a Crystal Cave Priest (619) 250

### Absorbed blows — BCard type 70 subtypes 11/12

- [ ] With a 70/11 card on you ("a chance that you receive no damage; a share of it is added to your
      HP"), let a monster hit you until the card triggers: that blow shows no damage and your HP bar
      rises by the share
- [ ] With a 70/12 card on you, a blow it takes shows only the share as damage and only that share
      comes off your HP

### Chance of receiving critical hits

- [ ] Wear an armour with "probability to receive critical hits is decreased by 20%" (8643) and let a
      monster with a 20% critical chance hit you: no hit lands as a critical; take it off and about
      one landed hit in five is critical again

### Final critical damage — BCard type 38 subtypes 31/32 and 41/42

- [ ] With card 1679 ("final damage from critical hits +25%") on you, your critical hits on a monster
      are a quarter higher than without it (`/mnt/project-files/bcard-effects/reset-crit.sh` makes
      every hit of key 1 critical on a defenceless Large Dander: about 150 instead of 120)
- [ ] With card 1689 ("when defending, critical damage reduced by 25%") on you, a monster's critical
      hits on you are a quarter lower; its normal hits are unchanged

### A skill's own critical cards — BCard type 5 subtypes 11/21, type 6 on the skill

- [ ] A Swordsman with no critical gear casts Counterstrike (223, "chance of inflicting a critical
      hit is increased by 30%") on a defenceless monster twenty times: roughly one hit in three
      shows as critical. Its basic attack (220), which carries no critical card, never does

### No HP/MP recovery — BCard type 57 subtype 42

- [ ] Under Illusion (PvP) (card 4032) at low HP and MP, neither bar fills while standing or sitting,
      a health potion stays in the bag, and both bars start filling again once the card ends
- [ ] Eat a snack or a meal, then `$Buff 4032`: no green numbers and no change of the bars while the card
      lasts; the ticks missed meanwhile are lost and the rest heal once it ends

### Cleansing effects — BCard type 43 subtypes 21 and 22, type 24 subtypes 51 and 52

- [ ] A skill that "removes all bad effects up to level 4" takes a level 2 debuff off its target and
      leaves a level 6 one (`/mnt/project-files/bcard-effects/reset-cleanse.sh`: key 1 puts debuffs
      23 and 321 on the Large Dander, the follow-up hits of skill 261 carry the cleanse): the green
      icon under the monster's bars goes, the pink one stays until it runs out
- [ ] A card that "removes bad effects" (card 506 from skill 1066) clears your level 4 and lower
      debuffs when it lands: the chat says "Buff lifted: [debuff]" in yellow, not that you have lost it
- [ ] `$Buff 374`, then `$Buff 394`, which takes its place: "Buff lifted: Owl Blessing" shows, and a card that runs
      out still says you have lost its effect
- [ ] A card that "removes buffs below level N" (card 159) takes the lower-level buffs off whoever
      receives it; static buffs such as a fairy booster stay
- [ ] Under five level 1 debuffs, receive Letter Received! (card 4441, "removes 4 debuffs up to level 1",
      e.g. with `$Buff 4441`): four of the five icons go and one stays
- [ ] With a level 4 or lower debuff on you and on a group member standing next to you, cast Cure All
      (skill 871): both icons go
- [ ] On a PvP map, cast Soul Guardian (skill 1476) on another player who carries a good buff below
      level 3, while you carry one too: about one cast in four takes the other player's icon, yours
      never goes
- [ ] Not verifiable yet: removing all good effects up to a level (type 43 subtype 22), since no skill,
      card or item in the client data carries it

### Stopping bleedings and poisons — BCard type 25 subtypes 51 and 52

Both need the debuffs on you first. On a test database, make buff potion 1246 hand them out, then
restart the world server:
`INSERT INTO "BCard" ("Type","SubType","FirstData","SecondData","ThirdData","CastType","ItemVNum","IsLevelScaled","IsLevelDivided","Slot") SELECT 25, 11, 100, c, 0, 0, 1246, false, false, 0 FROM unnest(ARRAY[1, 21, 42, 82, 25, 573, 84, 757]) c;`

- [ ] As a level 10 swordsman with Stop Bleeding (skill 238), drink potion 1246 and cast Stop Bleeding
      on yourself: the Minor Bleeding (1), Bleeding (21) and Heavy Bleeding (42) icons go at once,
      Fatal Bleeding (82, level 4) stays until it runs out, and no poison icon goes
- [ ] As a level 5 archer with Detoxification Ritual (skill 255), drink potion 1246 and cast it on yourself:
      Deadly Poison (25) and Mandra Poison (573) go; Mental Poison (84, level 3), Weak Poison (757, not a
      toxic card) and every bleeding stay
- [ ] Drink potion 1246, then `$CreateItem 2087 2` and double-click the Bandage in the Etc tab: the
      Minor Bleeding (1) and Bleeding (21) icons go at once, Heavy Bleeding (42), Fatal Bleeding (82) and
      every poison stay, and the stack drops to 1
- [ ] Do the same with a Good Bandage (`$CreateItem 2128`): Heavy Bleeding (42) goes as well, Fatal
      Bleeding (82) stays
- [ ] Use a Bandage with no bleeding on you: it is used up all the same
- [ ] Dead, the Bandage stays in the inventory
- [ ] `$CreateItem 2178 2` and double-click the Zombie Antibiotics in the Etc tab: the Zombie Immunity
      (105) icon shows for 5 minutes and the stack drops to 1
- [ ] Dead, the Zombie Antibiotics stay in the inventory
- [ ] Not verifiable yet: the immunity keeping a Zombie Infection (104) off, since nothing in the game
      spreads the infection yet; the two cards share a buff family, so applying one replaces the other
- [ ] Not verifiable yet: Herb Mastery (skill 360) raising Detoxification Ritual to level 3 poisons, since
      an upgrade skill's own effects never reach the skill it upgrades

### The Mandra's cry and the special immunity — BCard type 27 subtype 11, type 25 subtype 41

A Mandra cries when it dies and takes a share of the HP its killer has left (Monster.dat: 20% for the Happy
Mandra 18, 30% for the Mandra 19, 40% for the Angry Mandra 20). Three hats carry the special immunity
against it: Mandra Ear Defenders (203), Antler Hat (215) and Donkey Hat (338, 8014).

- [ ] With full HP and no hat, kill a Mandra (19): the HP bar drops by 30%, with an effect on the character
- [ ] Kill a second and a third one without healing: each takes 30% of the HP that is left, so the bar
      goes to 49% and then 34%, never to 1 HP
- [ ] `$CreateItem 203`, wear the Mandra Ear Defenders and kill another Mandra: the HP bar does not move
- [ ] Do the same with an Antler Hat (215) and a Donkey Hat (338): no HP is taken either
- [ ] Wear any other hat: the cry takes its share again

### No HP or MP consumption and no recovery — BCard type 36 subtypes 21/22 and 31/32

Hold the card through a static buff row (see the BCard test scenes) or have it cast on you.

- [ ] Under a no-HP-consumption card (Invincibility Shield, Perfect Protection), get poisoned or
      bleed: the HP bar does not drop on the ticks, and casting under Deadly Poison costs no HP
- [ ] Under a no-HP-recovery card (Illusion, Heartache), stand or sit with HP missing: the bar does not
      refill, and a health potion is refused and stays in the bag; a potion that also restores MP
      restores only the MP and is used up
- [ ] Under a no-MP-consumption card, cast a skill: the MP bar does not drop
- [ ] Under a no-MP-recovery card, the MP bar does not refill while HP still does
- [ ] Not verifiable yet: 36/41 "cancels all buffs", carried by one monster card with no trigger in
      the data

### Chance-based damage taken

- [ ] Wear an armour with "there is a 100% chance that damage from ranged attacks is reduced by 20%"
      (4012) and let a ranged monster hit you: each landed hit does a fifth less than without it
- [ ] A melee-only reduction (4746) leaves a ranged monster's hits unchanged

### Element, ignored defence and monster-only damage cards — BCard types 84/1-2, 86/3, 93, 98, 114

- [ ] As a level 90 mage under card 1462 ("100% chance to ignore 15% of the target's defence"), hit a
      Baby Dander whose defences are 300: each hit does 45 more than without the card
- [ ] Wear an item with "all elements are increased by 10%" (4598) and hit with a skill of your
      fairy's element: the elemental share of the damage grows by a tenth; a neutral skill is unchanged
- [ ] As a transformed Draconic Fist with a 50% fire fairy, swap a plain fist (4719) for the Flame of Ifrit
      (4734, "fire element is increased by 200"): Jab on Logs gains a few hundred damage, not thousands
- [ ] With the same fairy, Blaze ("fire element is increased by 1200") hits over 1 500 harder than Jab
- [ ] Under card 829 ("all elemental damage is reduced by 90%"), an elemental skill hits far softer,
      while a neutral skill keeps its damage
- [ ] With an item that raises damage against monsters of your level or above (8717), hit a monster
      above your level and one below it: only the first sometimes hits harder
- [ ] Under a "shadow damage taken is reduced" card (114/42), a shadow monster hits softer and a fire
      monster does not

### Race specialisation — BCard type 24 subtype 1

- [ ] As a Swordsman who knows "Specialised Damage for Low-level Monsters" (314, an upgrade of skill 221
      adding 40 attack), hit a low-level monster-type monster with skill 221: each hit does about 40
      more than without the upgrade
- [ ] The same hit on a monster of another race does the same damage as without the upgrade
- [ ] A weapon whose card raises damage against a race (757) adds its attack the same way while worn
- [ ] With "Kovolt Attack" (319, an upgrade of skill 223) learned, skill 223 on a Kovolt lands a
      critical hit far more often than on a Catsy

### Race, low-HP and dragon damage cards — BCard types 50/41, 71/11 and 132/11

- [ ] Under Rudi's Blessing (card 377), hits on a low-level monster-type monster grow by 15%, and a
      monster of another race takes the usual numbers
- [ ] With the Dragon Hunter title (item 9440) active, hits on a high-level dragon grow by 3%
- [ ] Under a Pumpkin blessing (cards 4449-4451), hits on a monster with less than 20% of its HP left
      grow by 5%, and hits on a healthier one do not

### Ambush from hiding — BCard type 43 subtype 4

- [ ] As an Archer wearing the SP card 904, hide with skill 851, then hit a monster with skill 853
      ("ambush attacks cause 2500 additional damage"). Against a monster with no dodge and with no
      critical hit, the hit does exactly 2500 more than the same skill used without hiding, and the
      attack reveals the Archer
- [ ] The next skill used after being revealed does its normal damage

### Cards with no duration

- [ ] As an Archer wearing the SP card 904, cast Shadow (851): the character turns see-through and stays
      hidden for as long as they wait, with the Hideout icon up
- [ ] Attacking reveals the Archer and takes the icon down

### Gear speed bonuses

- [ ] Log in wearing a costume with "movement speed is increased by 2" (4245): the speed in `cond` is two
      above the class speed, and walking is visibly faster
- [ ] Take the costume off and put it back on: the speed drops and rises again without a relog
- [ ] Wear the Desert Robe (4321, "movement speed is increased by 3 while you are hidden"): the speed in
      `cond` stays at the class speed while visible, rises by 3 as soon as you hide, and drops back when
      the hiding ends

### Gear attack bonuses

- [ ] Log in wearing the hat costume 8900 ("All attacks +10%"): the attack shown in the character
      window and in `sc` is a tenth above the value without it, for both the main and the
      secondary weapon
- [ ] Gear that raises the attack or defence level counts like that many extra upgrade
      levels on the weapon or armour

### Gear experience bonuses

- [ ] Wear the hat costume 4579 ("XP +10%") and kill a monster: the XP in `lev` rises by a tenth
      more than without it (a 10 000 XP kill gives 11 000)
- [ ] Gear with a hero XP bonus raises the hero XP of a kill by its percent

### Skill cooldown and mana cost bonuses

- [ ] Wear amulet 4360 ("cooldowns -20%") and cast skill 203: its slot is ready again after about
      8 s instead of 10 s
- [ ] Wear amulet 4291 ("mana cost -30%"): a skill that costs 100 MP takes 70 MP off the bar
- [ ] Wear weapon skin 4350 (10% chance to reset the attack skill used) and cast skill 203 a few
      times: on some casts its slot is ready again at once instead of showing the 10 s timer
- [ ] Cooldown decrease cards adding up past 80% still leave a fifth of the cooldown
- [ ] Chances to reset the attack skill used adding up past 80% still leave one cast in five on cooldown
- [ ] With a cooldown decrease card the skill's icon is ready at the shortened time, and the basic attack keeps its pace
- [ ] Under Combat Readiness (card 670, "Skill can be used 3 times without cooldown") the next
      three casts of any skill are ready again at once, and the card ends with the third; the
      skill that grants it keeps its own cooldown

### Maximum HP and MP buffs

- [ ] Drink buff potion 1248 (max HP and MP +10%): the HP and MP bars' maximums rise by a tenth at
      once, and fall back when the buff ends
- [ ] `$Buff 155` (Bear Spirit, max HP and MP +10%), or have a specialist cast the skill that gives it:
      both maximums rise within half a second, and fall back when the buff ends or is taken off early

### PvP attack and defence bonuses

- [ ] Hit another player while wearing amulet 4359 ("attack in PvP +10%"): the damage shown is a
      tenth above the same hit without it
- [ ] Gear that raises defence in PvP lowers the damage another player deals by its percent, and
      never by more than three quarters
- [ ] Weaken yourself until your blows barely scratch another player (Incapacitated, card 43, on a low
      level attacker): every blow that lands still takes at least 1 HP, never 0
- [ ] The amulet changes nothing when hitting a monster
- [ ] A weapon shell with "Reduced Enemy Mana in PvP by %s per Hit": each hit on another player
      takes that much off their MP bar, and nothing off a monster's
- [ ] A weapon shell with "Increased Damage in PvP", "Reduces opponent's defence power in PvP" or a
      "Reduced Enemy ... Resistance in PvP" line makes hits on another player stronger, and leaves
      hits on a monster unchanged
- [ ] A weapon shell with "Hit Everytime in PVP" never misses another player
- [ ] A weapon shell with "% to Damage at 15% in PVP" makes about one hit in seven on another
      player that much stronger. Hits on a monster are unchanged
- [ ] A weapon shell with an HP, MP or SP point recovery per kill option: landing the killing
      blow on a monster raises that bar by the option's value, never past its maximum, and the SP
      point bar refreshes. Killing another player gives nothing

### Buffs triggered by hits

- [ ] Wear the hat costume 8900 and auto-attack a monster for a minute: now and then the hat's
      own buff (card 4426) appears on your buff bar, and its debuff (card 4424) lands on the
      monster
- [ ] Gear that triggers on defence puts its card on you, or on the attacker, when you are hit
- [ ] A buff that hits back (card 144: "the attacker has a 100% chance of receiving" stun 372,
      BCard type 48 subtypes 41 and 51) stuns the monster that hits you
      (`/mnt/project-files/bcard-effects/reset-onhit.sh` puts it on Tester next to a hostile Large
      Dander): the monster hits about once every four seconds instead of every second
- [ ] A monster's own cards land on what it hits: let the Weak Toxi Danders on map 3 (around
      104, 178) hit you for a long while; about one blow in 300, landed or not, puts Toxic Thorn
      (card 2, 8 s) on your buff bar
- [ ] In `timespace-519`, a Thornwalker's own Blackout (card 7) is as rare, about one blow in 500: you cannot attack or
      move for 5 s, then it goes and you fight on
- [ ] A Lucky Rat, Bull Bushtail or Snowman hitting you never puts its own Sprint on you
- [ ] As an archer holding a bow and a dagger, learn Poisoned Arrowhead (256) and Poisonous Dagger
      (250) from the skill teacher. Cast Poisoned Arrowhead: Toxic Arrowhead (card 38) shows on your
      buff bar. Shoot a monster with Archery (240) for a minute: about one landed shot in five puts
      Defence Neutralising Toxin (card 23, 30 s) under its bars. Dagger Stab (241) never puts it on
- [ ] Cast Poisonous Dagger: Toxic Dagger (card 39) shows on your buff bar. About seven Dagger Stabs
      (241) or Short Stabs (249) in ten that land put Paralysing Toxin (card 22, 60 s) on the
      monster; Archery shots never do
- [ ] A shot or stab that kills the monster puts no toxin on it

### Monster modes

- [ ] Hit a Mokan Warrior (559) down from full HP: once its HP bar passes below 40%, a defence
      buff appears under its bars (card 211, four times in five). Further hits add nothing
- [ ] Hit a Patrol Spy (1027) down from full HP: once it passes below 20%, it takes Run Away!
      (card 222)
- [ ] Hit a Commander (1356) down from full HP: once it passes below 20%, it takes Commander's Rage
      (card 234)
- [ ] Walk up to a Holy Totem (2349) at full HP: card 4026 already shows under its bars, before
      anyone hits it. Kill it and wait for the respawn: it comes back with the card again
- [ ] A Frost Deflector (3224) shows card 974 from the moment it is on screen
- [ ] Hit an Angry Wiggler (228) below half HP: it curls into a spiky ball and runs off faster than
      it walked. Have a second character arrive on the map while it is curled: they see the ball too.
      Kill it: it uncurls as it dies, and comes back as a normal Wiggler
- [ ] Walk up to a Ginseng (284): it already shows its other look and does not move
- [ ] Hit the sleeping Ginseng: the damage shows, its HP stays full. Fell the seven Ginseng Pots (291) around
      it: it lights up at each one, and at the seventh it takes its own look, moves and strikes back
- [ ] Hit a player under Invincibility Shield (card 53): the damage shows, the HP bar does not move
- [ ] Not verifiable yet: why only some Wigglers curl up
      below half HP

### Drop chances

- [ ] Kill 20 Baby Danders in NosVille: their item (2004, a 14% row) drops about three times,
      not on every kill
- [ ] Kill monsters on an Act 1 map such as NosVille's fields for a while: the map's own drops
      (for example item 1012) show up among the loot of any monster, not only of one kind
- [ ] In Glacernon, a map-wide drop goes into the bag of everyone who hit the monster, like its own drops
- [ ] A weapon or armour that goes straight into the bag, in Glacernon or from an elite monster, has a
      random rarity like one picked up from the ground
- [ ] Kill a monster with more than four drops that always fall: four items land, never more
- [ ] Kill a monster of type Special: no item and no gold land, and the experience still comes
- [ ] Kill an elite monster with two characters outside Glacernon: both get its items and gold in
      their bag, and nothing lands on the ground

### Double-drop and no-drop chances

- [ ] With card 4324 ("no loot" 100%) on you, kill a Baby Dander: neither its item nor gold drops
- [ ] Wear the costume wings 8879 (double drop 10%) and hunt alone: about one item drop in ten
      lands twice; in a group sharing loot by turn, a drop given to someone else never doubles

### Recovery item bonuses

- [ ] With no other recovery bonus active, wear amulet 4361 ("recovery items +40%") and, with at
      least 1400 HP and 1400 MP missing,
      drink potion 1010 (1000 HP and MP): the bars rise by 1400 each instead of 1000
- [ ] With the amulet on, a snack heals two fifths more HP and MP per tick
- [ ] With the amulet on, a meal heals two fifths more HP and MP per tick, never above the usual
      per-tick ceiling for meals

### Citadel portals

- [ ] As an angel, step on the Eastern Frost Land portal to the demon citadel (map 133 at 130,85):
      "You cannot move to the enemy's citadel." appears and you stay on the map
- [ ] As a demon, the same portal takes you into the demon citadel

### Full restore potions

- [ ] Drink a Divine Health Potion (1242) with HP missing: the HP bar fills, MP stays where it was,
      and one potion is gone
- [ ] Drink a Divine Recovery Potion (1244) with an injured pet out: both your bars and the pet's
      HP and MP bars fill
- [ ] Drink a Divine potion on a PvP map or in Glacernon: "This item cannot be used in PvP mode."
      appears and the potion stays in the bag
- [ ] An ordinary potion (1010) still heals in Glacernon

### Potions and the team

- [ ] With an injured pet and partner in the team, drink an HP potion (`$CreateItem 1004`, 1000 HP)
      with your own HP missing: a green number floats over you, then one over each mate, and the
      mates' HP bars by their portraits rise by the same amount (or to full)
- [ ] With a mate at full HP, it floats no number; a mate out of the team, or one that has fainted
      and waits to come back, is not healed
- [ ] A mana potion (`$CreateItem 1005`) floats no number over anybody and leaves the mates' HP as it is

### Special potions

- [ ] Eat Fafnir's Fried Dinner (5904) with HP and MP low and a level 3 or lower debuff on you:
      both bars gain a fifth of their maximum, the healed number floats over you, the debuff icon
      goes away, and the SP points bar gains 100
- [ ] A debuff above level 3 stays after Fafnir's Fried Dinner
- [ ] Drink a Large Special Potion (1120) with HP and MP low and any debuff on you: both bars
      fill, the healed number floats over you, every debuff icon goes away and the SP points bar
      gains 180 000
- [ ] A Medium Special Potion (1119) fills both bars, leaves the debuffs on and adds 70 000 SP points
- [ ] A Small Special Potion (1118) fills the HP bar, leaves the MP bar where it was and adds
      30 000 SP points
- [ ] With the SP points bar full, each of them shows "Cannot be used as it exceeds the capacity."
      and stays in the bag
- [ ] Each of them, and the Specialist Point Potion (1078), shows "You receive N specialist points."
      with the amount it added
- [ ] A Basic SP Recovery Potion (1245) with the basic SP bar low fills that bar to 10 000, leaves the
      additional SP bar as it was and shows "10000 basic SP have been added."
- [ ] With the basic SP bar full, the Basic SP Recovery Potion shows "Cannot be used as it exceeds the
      capacity." and stays in the bag, even when the additional SP bar has room

### Stun, root and speed buffs

- [ ] While Blackout is on you, the no-attack and no-move icons show over your character,
      clicking the ground does not move you and skills do not cast
- [ ] When Blackout ends you walk and cast again at your normal speed
- [ ] A Blackout landed on a monster keeps it in place and stops its attacks until it ends
- [ ] Haste (card 28/29) makes you walk faster; a slowing card makes you walk slower

### Hidden players

Use two clients on the same map.

- [ ] Ride the Magical Skis (Invisible) (5226) on the angel citadel (130) and use a Speed
      Booster: the other client stops drawing you and your name, and after 5 seconds you
      appear again where you stand
- [ ] The same booster on the same skis on any other map leaves you in sight
- [ ] While hidden, attack a monster: the other client sees you again at once, and you read "Hiding will be
      cancelled after attacking."
- [ ] Hide with skill 851 (SP card 904) and have a monster or another player strike you: a miss leaves you
      hidden, a blow that lands ends Hideout and you read "Hiding will be cancelled after being attacked."
- [ ] Under Gas Cloud (SP card 8713, skill 1854) a blow leaves you hidden
- [ ] A hostile monster does not notice a hidden player walking past, and one that was
      chasing you gives up when you hide
- [ ] A monster that sees hidden things (BCard 40/52) still notices and attacks a hidden player
- [ ] Enter a map while hidden: players already there do not see you arrive, and you still see
      yourself see-through
- [ ] Hide with `$Invisible` with a pet out and a buff that draws an effect on you, have the other
      client enter the map, then use `$Invisible` again: the other client now sees you, your family
      badge, the effect and the pet

### A player's look is the same to everyone

Use three clients: A changes, B stands beside A, and C enters the map afterwards.

- [ ] A puts on a specialist card, mounts, gets off, dyes their hair and takes a fairy off, one after the
      other: B and C see the same A after each step
- [ ] An account with an authority of 2 or more has the staff name for B and C alike, also at 4, and on
      its own screen

### The cell and attack class a hit line names

A `su` line names no cell and an attack class of 0, as the live game sends it, except for the first
blow of a dash (a type 5 skill, such as Rocket Charge 366 or Rocket Jump 386), which names the cell
the caster lands on, and a ground skill's blows, which name the cast cell. Nothing on
screen is expected to change; these checks are for a regression.

- [ ] With a packet logger, let a monster hit you, hit it back with the basic attack, and let a pet
      fight: every `su` reads `0 0` for the two cells after the effect, and `0` before the target's
      HP
- [ ] Cast an area skill around yourself (Spinning Hit, 204) next to two monsters, then a buff on
      yourself: the same `0 0` and `0` on every line, the area hits still play on the monsters, and
      the self line still plays on the character
- [ ] Select a monster ten cells away and use a buff on yourself (Frozen Shield, 938): the buff goes off and
      the monster is left alone
- [ ] Cast a ground skill: its hits still play on the clicked cell, and their `su` lines name it
- [ ] Use Rocket Jump on a monster a few cells away: the leap ends next to the monster, a second player
      sees the character land there, and its next skill or step starts from that cell
- [ ] With specialist 4492 worn, use Vengeful Spirit Pendulum (1158) on a monster a few cells away:
      the character ends beside it and stays there, for a second player as well

### Area skills and bystanders

- [ ] Stand a second character next to a monster and cast an area skill at the monster: the
      monster takes damage, the bystander takes none
- [ ] A monster's area skill still hits every character standing in it
- [ ] On the Peak of Mt. Krem (map 22) fight a Brutal Lion Wolf beside the Broken Shinebone Statue (85,44): the statue
      stays and can still be talked to after the wolf's area attack

### Ground-targeted skills

A skill cast at a cell (`u_as`) hits every monster within its target range of that cell.
The cell must be within the skill's range plus one cell of the caster.

- [ ] Gather three monsters, two near each other and one a few cells away. Cast a ground
      skill on the pair: both take damage, their numbers are drawn as area hits, and the
      third monster is untouched
- [ ] Stand a second character inside the area: it takes no damage, and neither does the
      caster when standing in its own area
- [ ] A monster killed by the area dies, gives its experience and drops loot like a single
      kill
- [ ] Cast on empty ground: mana is spent and the skill goes on cooldown
- [ ] Recast before the cooldown resets: the cast is cancelled and nothing is hit
- [ ] Drop below the skill's mana cost and cast: "You don't have enough MP to cast the
      spell." appears in the client's language and nothing is spent
- [ ] Click a cell well beyond the skill's range: the cast is cancelled and nothing is spent
- [ ] Watch from a second character: the caster plays the cast, then the skill's effect is
      drawn on the clicked cell before the hits, even when the area is empty
- [ ] The skill icon comes back when the cooldown ends
- [ ] As the Archer specialist (SP 4495), cast its teleport skill (1123) at a cell a few steps
      away: the character appears on that cell and the skill goes on cooldown
- [ ] Cast it at a wall or a tree: the skill plays but the character stays where it was

### Skills cast on yourself or an ally

A skill whose target is the caster (Battle Cry, Shout of Morale, Spinning Hit) or a friendly
player plays, costs its mana and goes on cooldown. Its hit type decides the rest.

- [ ] As an Adventurer, use Shout of Morale (207): mana drops by its cost and its buff icon
      appears beside the character's portrait
- [ ] Use Spinning Hit (204) with two monsters next to you and one a few cells away: both
      nearby monsters show damage, the far one does not, and the skill icon shows its cooldown
- [ ] In a party, use a skill that buffs everyone around: a member standing close gets the buff,
      a member far away does not
- [ ] Use a skill meant for an ally on a monster: the cast is cancelled and nothing is spent
- [ ] As an Archer with Haste (253) but not its upgrade, use Haste: Haste (card 28) shows beside
      the portrait for 2 minutes. Learn Increases movement speed (358) as well and use Haste again:
      only the stronger Haste (card 29) shows, the walk is faster than with the first, and the first
      icon does not come back
- [ ] As a Swordsman with Blood Oath (232) and Powerful Blood Oath (331), use Blood Oath: only the
      upgraded Blood Oath card (18) shows for 4 minutes, and hits do more damage than with Blood
      Oath alone (card 17)

### Charge skills

A charge skill (skill type 4: Charged Attack 208, Charge Power 231, Death Charge 252, Spell
Charge 270, Meditation 1537) gives nothing when cast. Its attack bonus waits on the caster, drawn
as card 0 carrying the bonus, and the next attack spends it.

- [ ] As an Adventurer at job level 14 or more (`$SetJobLevel 14`), learn Charged Attack (208) at
      a skill teacher. Hit a monster with the basic attack a few times and note the damage. Use
      Charged Attack: it plays, mana and cooldown are spent, and a charge icon showing 40 appears
      beside the portrait
- [ ] Hit the monster again: the damage is about 40 higher than before and the charge icon goes
      away. The hit after it is back to the usual damage
- [ ] As a Swordsman (`$ChangeClass`, job level 13 or more), learn Charge Power (231): the icon
      shows 250 and the next melee hit is about 250 higher. Use the crossbow's ranged skill after
      a charge instead: the charge is spent but adds nothing, since it is a melee bonus
- [ ] As a Martial Artist, use Meditation (1537): the icon shows 200 and the next hit is about 200
      higher
- [ ] The charge's value is also sent as its duration: note whether the icon shows a timer and
      whether it disappears on its own before an attack spends it
- [ ] Charge, then change map before attacking: the next attack on the new map still spends the
      charge; note whether the icon was still shown after the map change
- [ ] A debuff-only skill (Taunting Shot) after a charge leaves the icon in place
- [ ] Not verifiable yet: whether the value the live game shows for a charge matches the skill's
      flat bonus. A trace of a level 92 character shows a charge of 2724, far above any of these

### Stored damage (Soulripper, Iceberg Warning!)

Soulripper (1649, specialist card 4583) puts aside 30% of what it does to each target, at most 3000
a target, and leaves Concentrated Soul Force (860) on the caster for 20 seconds.

- [ ] As a Mage wearing card 4583, use Soulripper on a sturdy monster: the icon appears. Use another
      attack: it deals about 30% of the Soulripper hit more than usual (300 at the least), and the
      icon goes away. The attack after it is back to the usual damage
- [ ] Use Soulripper, then walk through a portal: the icon is gone on the new map
- [ ] Iceberg Warning! (1994, specialist card 8892) does the same with Ice Cold (4421) on the caster

### Ancelloan's Apparition — BCard type 33 subtype 51

- [ ] `$Buff 460`: maximum HP and MP go to four times what they were, and back when the card ends

### Skills that use up an item

Four skills name an item in the client data and take one from the bag on every cast: Stop
Bleeding (238, Bandage 2087), Detoxification Ritual (255, Medicinal Plant 2085), Poisonous
Dagger (250) and Poisoned Arrowhead (256), both Poisonous Plant 2086.

- [ ] `$ChangeClass` to Swordsman, `$SetLevel 10`, `$SetJobLevel 20`, `$Gold 20000`, and learn
      Stop Bleeding (238) at a skill teacher. With no Bandage in the bag, cast it on yourself: the
      chat shows "You are missing an item for the skill: Bandage", the cast does not play, and
      neither mana nor the cooldown is spent. Before the fix the skill went off without one.
- [ ] `$CreateItem 2087 3` and cast it again: it plays, mana drops by 15, and the Etc pocket shows
      2 Bandages straight away
- [ ] Cast it twice more once the cooldown is over: the last cast empties the slot, and the next
      one is refused with the missing-item line
- [ ] As an Archer (`$ChangeClass`, level 5), learn Detoxification Ritual (255) and cast it on a
      party member with and without `$CreateItem 2085`: the same refusal naming the Medicinal
      Plant, and one plant used per accepted cast
- [ ] If the client greys the skill out or never sends the cast while the bag holds none, note it:
      the refusal then only shows in the unit tests and the end-to-end scenario

### Specialist card and skill shop refusals

- [ ] Transform, open the quickbar's second page (the 2 beside it) and kill monsters until the specialist card
      gains a level that teaches a skill: "You've learned a new skill." shows and the 2 stays lit.
- [ ] Transform into a specialist, untransform, then drag the card off its slot while the side
      effect runs: "Cannot remove Specialist Card during transformation side effects: N seconds"
      shows and the card stays worn. Once "Transformation side effects are gone" shows, it comes off.
- [ ] Take the card off while transformed: the transformation ends and the card comes off.
- [ ] Start a skill with a cast time (the Warrior specialist's skills, or Archer's Rain of Arrows)
      and press the specialist button during the wind-up: "Cannot transform while using skill"
      (or "Cannot cancel transformation while using skill" when transformed), and nothing changes.
- [ ] Cast a skill, open a skill teacher and buy a skill while it cools down: "To learn a new skill,
      all cooldowns must have reset", nothing learned or paid. Buying again once it is ready works.
- [ ] At champion level 9, try to learn a passive that needs champion level 10: "Your champion
      level is too low to learn this skill".
- [ ] At champion level 98, use the Forgotten Dimension Book of Attack Power (2782): the same line, and the
      book stays in the bag. At champion level 99 it teaches its passive and is used up.
- [ ] Drop the reputation below a worn card's minimum (`$SetReputation`) and transform: "Cannot
      transform. Reputation level is insufficient."
- [ ] As a Swordsman at job level 25 with Basic Slash, learn Skilful Slash (311), then Specialised
      Slash for High-level Plants (312) from the same teacher: "You already have a plus skill. Do you
      want to overwrite it?" appears. No keeps 311 and the gold. Yes forgets 311, learns 312, takes its
      price, and the skill window shows only 312 next to Basic Slash. The CP shown goes back up by 311's cost.
- [ ] As an Adventurer at job level 20 (`$SetJobLevel 20`), open the skill shop of Calvin Coach in
      NosVille (100, 47) and learn Strengthen Slingshot (302): its price and 4 CP are taken, it shows beside
      Slingshot in the skill window and is still there after logging in again. At job level 10 it is refused.
- [ ] Learn an upgrade of another kind of the same skill (a different upgrade type): no question, both stay.
- [ ] At a skill teacher, pick a learned skill in the Skill Info window's Skill tab and press Skill
      refund, then Yes: after the 5 second bar the skill leaves the window, the remaining CP rises by
      its cost and the gold does not change.
- [ ] Do the same on a skill that still has a plus skill learned on it: "Cannot be deleted if it is
      linked to a plus skill." and the skill stays. On the class's basic attack: "The skill cannot be
      deleted." While any skill is cooling down: "To delete the skill, all skill cooldowns must have reset".
- [ ] Sell 10 Small Health Potions to an NPC shop: the gold rises by their price and the slot empties.
      With room for one gold less than their price, the sale is refused and both the stack and gold stay
      as they were. With room for exactly their price, the sale takes the gold to the cap.
      At the cap: "Could not be sold because you have too much Gold." and nothing moves.

### Sacrifice — BCard type 68 subtype 5

Sacrifice (1095) is the Battle Monk's skill at specialist level 4. Its target takes the magic
circle (card 531) and card 4427, and its caster takes Spirit of Sacrifice (card 546, 30 s).

Setup: a Swordsman at job level 70 with reputation above 0 (`$ChangeClass`, `$SetJobLevel 70`,
`$SetReputation 1000`), the Battle Monk card `$CreateItem 4497` (4494 is the card lent for the Glacerus time-space only), raised to specialist level 4 or
more while logged out (`UPDATE "ItemInstance" SET "SpLevel" = 4 WHERE "ItemVNum" = 4497;`), SP
points, and a second character standing next to them.

- [ ] Transform and cast Sacrifice on the second character: the Spirit of Sacrifice icon appears
      on your buff bar, and clicking the other character shows card 531 under their bars but not
      Spirit of Sacrifice
- [ ] The other character's client shows Spirit of Sacrifice on your portrait when it clicks you
- [ ] After 30 seconds Spirit of Sacrifice leaves your buff bar
- [ ] With no shield up and plenty of HP, cast it on your own pet and let a monster hit the pet: a
      damage number shows on you for three quarters of the blow and one on the pet for the rest, both
      HP bars drop by those amounts, and a missed blow shows nothing on you. After 30 seconds the pet
      takes whole blows again
- [ ] The cast on your own pet or partner goes off: its card 531 shows on the pet and MP drops by 400
- [ ] Cast it on yourself: a monster's blow lands on you once and in full
- [ ] Not verifiable yet: how far the target may walk before the sharing stops, and a protector whose
      HP is lower than the share (left at 1 HP)

### Combo attacks

A skill with combo rows (most basic attacks) changes its animation as the same skill keeps
being used in a row.

- [ ] Transformed into the Warrior specialist, let the basic attack run on a monster: the second
      and third blows play different swings from the first, then the cycle starts over
- [ ] Use another skill in the middle of the streak: the next basic attack starts again from
      the first swing
- [ ] The last blow of the streak adds 15% to the attack and the one before it 5% (the Adventurer's third blow: 5%): with the Swordsman's Slash (220)
      on a weak monster blow 3 only looks different, blow 4 does a little more and blow 5 clearly more
- [ ] Wait four seconds in the middle of the streak: the next blow is the first swing again
- [ ] Miss a blow: it is drawn as the first swing, and so is the next one

### Skills on a list of targets

Some skills (Finishing Blow, 816) make the client send `mtlist` with the extra monsters it
picked, followed by the `u_s` that casts the skill on the main target. That cast also hits
each listed monster within the skill's range plus one cell of the caster, and costs mana and
cooldown once. For a skill that splashes around its target (Rain of Arrows), a listed monster
also has to stand within the splash around that target.

- [ ] Line up three monsters, target the nearest and cast the skill: all three take damage,
      and mana drops by one cast's cost
- [ ] With one listed monster moved out of range, the others are still hit and that one is not
- [ ] Cast a single-target skill right after: only its target is hit
- [ ] Recast before the cooldown resets: nothing is hit
- [ ] As an archer, cast Rain of Arrows on a monster in a pack: the monsters next to it are
      hit, as before

### Falcon skills

As an archer wearing the Scout card (`$CreateItem 4498`), transformed:

- [ ] Cast Spy Out (skill 1117) on a monster: the falcon window opens with the Spy Falcon and
      Hunting Falcon icons
- [ ] Click Hunting Falcon: the monster is hit by the falcon's attack (skill 1249); clicking it
      again within 60 seconds hits nothing, and after that it hits again
- [ ] Walk a screen away from the monster, staying on the map, and click Hunting Falcon once it
      is ready: the monster is still hit
- [ ] Kill the monster, then click Hunting Falcon: nothing is hit
- [ ] Cast Spy Out on a monster, take the card off, then click Hunting Falcon: nothing is hit
- [ ] At SP level 8, cast Falcon's Astuteness (skill 1121) on a group of monsters, one of them
      already hurt: only the one with the fewest HP is hit, and when the card rolls it carries
      Under Sniper's Gaze (card 577)
- [ ] Not verifiable yet: the falcon drawn circling the pursued entity, and the window closing
      when the falcon lets go, since nothing is sent for either until a trace shows the lines.
      Ambush (skill 1123) hides its caster through its card 559, which has no time in the data,
      so it lasts until the caster attacks
- [ ] Cast Ambush (1123) and attack: you turn from hidden to half hidden (`cl` 2) for seven seconds, however often you
      attack, and Ambush Raid (560) shows
- [ ] With Ambush - Preparation 1 (567) held, the attack out of Ambush brings Position 1 (562) and the next one, during
      the raid, Sniper Position 1 (564). Read from the client's texts, never seen on the official game
- [ ] Not verifiable yet: Head Shot (566) after a snipe attack

### Darkness and Magical Fetters

- [ ] As an Avenging Angel (4488) cast Magical Fetters (1187) and let a monster hit you: the icon goes with the first
      blow that hurts, a miss leaves it
- [ ] As that blow ends the Fetters, five icons show beside the character: Flame, Ice, Halo, Darkness and No Element.
      Cast one: its effect starts and all five go on cooldown for 12 seconds, then any of them can be cast again
- [ ] Cast Magical Fetters again: the five icons go, and come back with the next blow that hurts
- [ ] Take the card off and put it on again: the five icons stay away until the Fetters break again
- [ ] `$Buff 613` (Darkness): you are half hidden (`cl` 2) for six seconds, and an attack of yours or a blow that hurts ends it
- [ ] While one player is hidden or half hidden, bring a second one onto the map: it receives the first one's `in` and
      then their `cl`, 1 or 2

### Hits around a target

- [ ] With several monsters standing together, cast Bash of the Berserker card (910) on one: each shows its own
      damage, and your character strikes once

### Effects on a skill's target

- [ ] Stun a monster (Rage of the Berserker card, 910): stars turn over its head
- [ ] Cast Cyclone of the Battle Monk card (4497) with monsters around: each is drawn in with a flash on it
- [ ] Taunt a monster with the Gladiator card (4500): the taunt shows on the monster and on you

### Follow-up skills

Some skills make another usable for a few seconds (BCard 68/1: Volcanic Roar 1085 leads to
Aftershocks 1932, Seven Stabs 1093 to Dragon Harpoon 1100, Lightning Strike 1106 to Double
Lightning 1113 at 80 %). As a mage wearing the Volcano card (`$CreateItem 4502`), transformed,
with Volcanic Roar on the quicklist:

- [ ] Cast Volcanic Roar on a monster: its quicklist icon turns into Aftershocks
- [ ] Cast Aftershocks within five seconds: it is cast, and the icon turns back into Volcanic Roar
- [ ] Cast Volcanic Roar again and wait five seconds: the icon turns back into Volcanic Roar by
      itself, and pressing that key casts Volcanic Roar again
- [ ] Cast Volcanic Roar, then another skill: the icon turns back and Aftershocks is no longer usable
- [ ] Cast Volcanic Roar, then let the basic attack run: Aftershocks stays usable
- [ ] As a swordsman with the Waterfall Berserker card (`$CreateItem 4581`), Rampage on the quicklist: each
      cast on a monster turns the same key into the next skill, Berserker Rampage and then Raging Torrent

As a swordsman with the Battle Monk card (`$CreateItem 4497`), transformed:

- [ ] Cast Meditation: three icons show beside the character. Click one: its spirit starts and the other two
      go on cooldown with it
- [ ] Cast Meditation and take the card off: the three icons leave the screen with it

As an archer with the Scout card (`$CreateItem 4498`), transformed, Lightning Reload on the quicklist:

- [ ] Cast it on a monster that survives and keep pressing the same key: three follow-ups come, then the key shows
      Lightning Reload again. The Seer's Blade Changer (`$CreateItem 4491`, a mage) ends after five

As a martial artist with the Draconic Fist card (`$CreateItem 4486`), transformed:

- [ ] Cast Transformation: the character becomes a dragon for everybody on the map, and only the fire skills can be
      cast. The second Transformation turns it back and the first skills work again
- [ ] Become a dragon and let its card run out (three minutes): the character turns back by itself

---

### Experience from kills

- [ ] Level from 84 to 85: the champion level stays at 0. Take Crusader Graham's ferry in NosVille to the
      Forgotten Archipelago: "Welcome to the Forgotten Archipelago! Your champion level has been unlocked."
      shows and the champion level is 1. A second trip says nothing, and below level 85 the trip opens
      nothing. Not verifiable yet: no trace shows a first arrival, so the message's place on the screen is a guess
- [ ] A champion of level 60 to 98 still gains champion experience and levels up; the bar stops at level 99
- [ ] In a group, let a member gain a champion level: the others see the level-up effect on them, and the
      number after the plus in the party panel goes up at once
- [ ] As a champion, kill a monster outside Acts 6 to 10: the champion bar does not move. On Heaven's Gate 1
      it does, and a costume with an experience bonus raises it as much as the level experience
- [ ] At level 5 and job level 5, kill a Baby Dander (60 XP, 120 job XP): `lev` shows 180
      XP and 360 job XP, three times the monster's values
- [ ] At level 15 and job level 25, the kill gives twice the experience and twice the job
      experience: the job experience boost follows the character's level, not its job level
- [ ] At level 19 and job level 3, the kill gives the plain experience and twice the job
      experience; at level 21, the plain amount of both
- [ ] In a group of two at the same level on the same map, each member gets half of the kill; a
      level 30 grouped with a level 60 on the map gets a third and the level 60 two thirds, for
      experience and job experience alike
- [ ] When the other member is on another map, the one who killed gets the whole kill
- [ ] At level 40, kill a level 30 monster: the job experience drops to a tenth like the level
      experience. At level 90, kill a level 75 monster: the level experience drops to a tenth, the job
      experience does not
- [ ] As an Adventurer at job level 7, kill monsters until job level 8: "You've learned a new skill" is
      written in yellow in the chat and across the screen, the skill appears under Skill Info and the
      quick bar is redrawn
- [ ] An Adventurer learns 203 at job level 5, 210 at 6, 204 at 8, 206 at 12, 205 at 13, 207 at 14 and 208 at 15
- [ ] Play the opening story until it gives the upgrade of the first attack (301), then **relog**: Skill Info
      still shows it
- [ ] As a Swordsman at job level 8 (`$ChangeClass`, `$SetJobLevel 8`), kill monsters until job level 9:
      no skill is learned and the chat says nothing about one. Taunting Shot (230) is now sold by the skill
      teacher
- [ ] A job level that teaches nothing new says nothing about skills
- [ ] Two characters not grouped hit the same Baby Dander, the first one first, and the second one
      lands the last blow: the second one sees the yellow "Because you did not land the first blow, you
      only receive a fraction of the experience points." and gets a third of the monster's level
      experience (job experience unchanged); the first one gets nothing
- [ ] The same, but the first one also lands the last blow: it gets all the experience however much
      the second one hit, and the second one gets nothing
- [ ] Grouped, the kill gives both their share by level and no line, whichever of them hit first or last
- [ ] Grouped, when two members each deal 11% or more of the monster's HP themselves, everybody's share is
      half as large again (2.1 times with three members); a pet's or partner's blows do not count for this
- [ ] Grouped, one member hits a monster first and leaves for another map; when the other kills it, they see
      the yellow line and get a third, as after a stranger
- [ ] Not grouped, the first one misses the monster and the second one then kills it: the miss counts as the
      first blow, so the second one sees the yellow line
- [ ] The same with a skill that does no damage, such as a debuff: it counts on the monster it was aimed at,
      not on the ones around it
- [ ] Grouped, when a stranger hit the monster first, everybody's share is a third and only the member who
      lands the last blow sees the yellow line
- [ ] In a raid, only the member who lands the last blow gains the experience; it is a third, without
      the line, when another member hit the monster first
- [ ] With a hunt quest running, hit its monster and let a stranger finish it: the quest does not
      count it. Let your pet finish one: the quest counts it
- [ ] In a raid of players who each hold a hunt quest for the boss, winning counts the boss once for all
      of them, whoever landed the last blow and whether they hit it or not
- [ ] In the same raid, another monster someone hunts counts only for the member who lands its last blow

### Gold from kills

Check how often gold falls with a normal build. To check the amounts outside the first maps, a local build whose
`GoldKillLoot` takes a chance of 1 drops it on every kill at your level.

- [ ] On a map without a gold multiplier (Act 1 or Act 2, for instance), a monster at your level that is level 32
      or lower and leaves you alone until you hit it drops gold about every other kill, 4 to 12 per monster level
- [ ] At your level, a monster up to level 31 that attacks on sight and walks never drops gold, and one of level 33 or higher
      drops it about four kills in a hundred
- [ ] On an Act 3.2, Act 5.2, Act 6 or Oasis map the same monster level's band is five times
      that, 20 to 60 gold per level, in steps of 5; on an Act 4.2 map it is twice that, 8 to 24
      per level
- [ ] On the Act 7 field maps (2630 to 2638, 2640 and 2641), in the Celestial Spire (2644 to 2648) and on the maps of
      Acts 8 to 10 the band is ten times that: a level 95 monster drops 3 800 to 11 400 gold
- [ ] A monster up to 9 levels below you drops gold as often as one at your level, one 15 to 18 levels below five
      times more rarely, and one 19 or more levels below never
- [ ] Kill many Baby Danders (24) with a character of level 30 or more: seeds (1012) no longer fall, and their own
      item (2004) falls about four times more rarely than for a level 5 character
- [ ] Wearing amulet 4361 ("Increases Gold earned by 40%") and costume hat 4259 (+20%), a
      level 30 monster in Act 1 still drops at most 359 gold on the ground; picking it up adds
      the bonus and the chat reads "You have received: <dropped> + <bonus> Gold"
- [ ] Without a gold bonus the line reads "You have received: <amount> Gold"
- [ ] Kill the monsters of a time-space: their items fall but never gold, and the reward window at the
      end still pays its gold

### Food, potions and seals from any monster

- [ ] Kill about 40 monsters in the Oasis, on the Act 5.1 field maps or behind the Heaven's or Hell's Gate:
      about one kill in five leaves a common cooking ingredient (grains, vegetables, meat...), and about one in
      twenty-five a Large Health or Mana Potion
- [ ] In the Oasis, about three kills in a hundred leave a Raid Seal of Twisted Yertirand
- [ ] On the Act 3 field maps, about one kill in five leaves a common cooking ingredient
- [ ] In the Lost Desert (188), about one kill in twelve leaves item 2118, which no monster lists as its own drop
- [ ] On map 4, about one kill in fifty leaves a Wild Sound Flower (1086); picking it up gives its quest

### Items left on the ground

- [ ] Drop an item from the bag in NosVille and leave it: it is still there after 2 minutes 50
      seconds and gone a few seconds after 3 minutes, for you and for a second character
      watching
- [ ] Kill a monster and leave its drop: it vanishes 3 minutes after it fell; another
      character can still not pick it up during the first 30 seconds, then can
- [ ] Hit a monster once, then let a second character (not in your party) deal the rest of the damage and
      kill it: the drop and the gold are yours for 30 seconds, and the second character is told they
      cannot pick them up
- [ ] In a time-space room, leave a monster's drop for more than 3 minutes: it stays until
      picked up
- [ ] On a mount, click an item lying next to you: nothing is picked up until you get off
- [ ] Kill a monster beside you with a skill and click its drop at once: it goes into the bag on that
      first click, with no wait after the skill

### Aggro and chasing

- [ ] Walk toward a hostile monster: it notices you inside its notice range and comes for you
- [ ] It stops **beside** you rather than on your cell, then attacks
- [ ] Attacks come at an even pace, not in bursts
- [ ] Run off: it follows, then gives up; a monster that gave up walks home at the pace it
      chased at and wanders around its spawn point from there
- [ ] Hit a monster, slow it down to speed 1 and walk away: it crawls after you, a cell every three seconds,
      and does not stop dead
- [ ] Fall in Western Krem with the respawn point set at its Time Circle, past the two Koaren guards on the
      road: the monster that felled you fights the guards or goes home, and does not follow you to the Time Circle
- [ ] A monster that is not hostile ignores you until you hit it, then fights back
- [ ] In a time-space, a door that was open from the start is a golden ring with a violet light; one that opens
      when the room is cleared turns blue. Time-space 624, opened with a Gate 1 (1184), shows both
- [ ] In time-space 23 (level 33), close the talk in the second room after the long siege: the captain and his three guards walk
      over, sparkle and follow you through every room after it, fighting beside you. Only the captain's fall loses
      the time-space
- [ ] In time-space 26, three of the soldiers in the third room join you as you pass and follow you to the last fight;
      one falling there loses nothing
- [ ] In the third room of time-space 11 (level 21), stand by the way out at the right: the 14 guards leave
      their two rows within seconds, walk about and run at the miners that come near; in NosVille guards
      of the same kind stand still
- [ ] In a time-space, monsters of a peaceful kind come for you all the same: in The Kovolt
      Riot (time-space 9) the Happy Miners of the first room notice you and attack before you
      hit them, while the Happy Miners of Western Mine 1 leave you alone
- [ ] In time-space 81 (level 81; drink a Strong Ice Flower Oil first), shoot a Blaze Hound that is fighting an allied guard: it mostly
      stays on the guard however hard you hit, and turns on you after about one in five of its own blows
- [ ] With a friend, let them shoot a monster that stands still from out of its reach while you strike it from
      beside: within some ten seconds it turns on you
- [ ] Hit one miner among several (Chicken Farm Path or Mine 1): the other miners within their
      notice range join the fight. Wolves do the same for their pack, but a fox next to them
      does not
- [ ] Kill a monster: XP arrives, the drops appear where it fell, and it respawns at its
      spawn point

### Respawn timing

- [ ] `$Kill` a monster and time the respawn against its `.dat` value: the field is in
      **tenths of a second**, so 400 means forty seconds
- [ ] Monsters do not flicker back within a second of dying
- [ ] A monster whose file value is 0 still respawns, after the one-second minimum

This one is easy to eyeball — before the fix everything came back a hundred times too fast.

### Monsters near the map edge

- [ ] Pull a monster that spawns against the right or bottom border, run out of its range and
      let it walk home: it walks back and the server log shows no `AI tick failed`

### NPCs that stand and fight

- [ ] On Maple Woods (47), lead a monster to Rect Lat at 6, 123 and draw it away while the NPC fights it: once
      nothing is left to fight, the NPC walks back to 6, 123, where the quest arrow points

### Monsters that call helpers

- [ ] On map 122, fight monster 191 with an Archer or a Mage from a distance: now and then it casts without
      striking anybody and five monsters 427 appear around it, the ones quest 3277 asks for

### Monsters the NosVille guards kill

- [ ] Stand by a NosVille guard and let it kill monsters wandering into its range on its own:
      nothing falls where they die, neither items nor gold
- [ ] Hit one of those monsters once and let the guard finish it: its drops fall, owned by you

### Monster chatter

- [ ] Fight a hostile Fox on Chicken Farm Path: now and then a speech bubble reads
      "Keee!!! Keeee!!!!", "Grrrrrrrrrrr..." or "Ggggggggggrrrrrrrrrrrrrrrr!", roughly once every
      20 seconds but at irregular moments, and not necessarily the moment it notices you
- [ ] A monster without a chatter group (Baby Dander) fights without a bubble
- [ ] After a re-parse, hit a Korrkoaren (329): within a minute or so its bubble reads "For Korrkoaren!".
      With a French account the bubble reads "Pour Korrkoaren !", the captured line; the English is a
      translation of it
- [ ] A Fox that has not noticed anyone never shouts
- [ ] Pull several Foxes at once, or watch the NosVille guards fight a monster together: each
      one shouts at its own moments, never all of them on the same instant
- [ ] After a re-parse, fight the monsters of the Castra raid field (247, 249, 251, 268): over a few
      minutes their bubbles include "Wow... It's so dirty!", "Raaah! Stupid insect!", "Grrrrr!",
      "Spirits of Darkness!" and "Hohohoho! Your soul belongs to me!" besides the two older lines; in a
      French client the dirt and dress lines read as the client's own French

### Monster stats

The parser derives each monster's HP, MP, defences, dodge, damage, hit rate and critical
values from its race, level and equipment levels, then adds the flat modifiers of its entry.

- [ ] Re-import the monsters, then stand next to a hostile ranged monster (vnum 96 on Chicken
      Farm Path): it hits for a visible amount rather than 0 or a miss every time
- [ ] Target a few monsters and compare the HP shown in the target bar with the published
      values for that monster
- [ ] Kill a monster whose entry has a negative experience column: the kill gives
      `max(0, base + column)`, where the base is 60 per level (70 from level 19). A column
      of -300 on a level 10 monster gives 300; a column of -700 gives 0. The 13 monsters in
      `MonsterExperiences` are the exception and give the value listed there
- [ ] Hit a Brown Bushi (156) many times with the same attack: about 4 hits in 10 deal a fifth
      of the usual damage, from its "40% chance that damage is reduced by 80%" passive. Any
      monster whose BASIC row carries an effect behaves the same way
- [ ] Let a monster hit your Inferno pet (2105) many times: a bit under half of its blows do a fifth of the others,
      from its "45% chance that damage is reduced by 80%"
- [ ] Take a level 70 pet with 200 defence or more among monsters of level 35 to 40: they barely scratch it, as the
      pet's defence and level come off every blow
- [ ] Let a monster of level 70 or more hit a pet or a partner: every blow does 5 x the monster's level more than
      its attack less the defence, and a chance to take less damage cuts the whole blow, that part included
- [ ] Kill a Spider Egg (1921): a Strong Magmaros (1918) appears within a few cells of where it died. A Soft Pii Pod
      (45) summons two Soft Piis (36) the same way. Monsters with a "chance of summoning upon
      death" card, such as the Lava Pit (2014), summon only that often
- [ ] Stand next to a Tired Chief Miner (111) until it uses its skill (407): two Happy Miners
      (105) and a Weak Expy Miner (108) appear within a few
      cells of it. Between skills its hits are plain
      basic attacks, not that skill
- [ ] Hit an Angry Wiggler (228) once and stay within six cells: it never strikes, but each time it
      attacks a Small Wiggler (231) appears beside it and runs at you. Bring it below half its HP: it
      changes its look, runs at you, strikes from the next cell about every 1.5 seconds and calls no
      more. Killing it calls nothing
- [ ] Hit an Angry Beehive (208) without killing it: 40% of the hits release an Angry Swarm of Bees
      (210). Killing it releases only the Angry Queen Bee (212)
- [ ] Bring a Rock Turtle (207) below 30% of its HP while standing next to it: it pulls into its
      shell, neither moves nor attacks, and 85% comes off your attack before its defence, so weak hits
      take next to nothing. Walk more than three
      cells away: it comes out
- [ ] Stand next to a Bone Drake (2662) until it uses its skill (1506): a Skull Swordsman (2665)
      and the two other skeletons (2666, 2667) appear within a few cells of it. An Erenia
      (2514) using its skill (1431) calls each of its adds about 70% of the time. A Chicken
      Queen (774) laying eggs with skill 1042 sends `in` for monsters 797 and 798, but this
      client draws neither egg

---

### Bleeding, poison and regeneration — BCard type 22 with an interval

A card of this family takes or gives a fixed amount of HP or MP every few seconds. When the
amount is "per level", the level is that of whoever inflicted the card, not the bearer's.

- [ ] Let a Hell's Guard Dog (level 38, map 10) hit you until the Heavy Bleeding icon appears:
      a red 152 (4 per level of the dog) rises from your character every 2 seconds for 20
      seconds, and the HP bar drops with it
- [ ] Count the numbers of a whole Heavy Bleeding: ten, the first anywhere in the first two seconds. A 10-second card
      gives five
- [ ] Carry two such cards that landed at different moments, each every 2 seconds: one number rises for both
      together, with the sum of what they take
- [ ] The bleeding never kills: at 1 HP the numbers stop and the character stays alive
- [ ] Let a Hellhound (monster 377) hit you again while its Burn (card 64) is on you: the `bf`
      shows the full 20 seconds again and the icon lasts 20 seconds from that hit, while the red
      numbers keep their 2-second beat with no gap or extra number at the hit
- [ ] A second player on the map sees the same numbers over your character
- [ ] Bleeding inflicted on a monster shows the numbers over the monster, for a bystander who
      has not selected it too, and leaves it at 1 HP
- [ ] Illumination (card 621, `$Buff 621`) at 1 HP gives back a fifth of the maximum HP, whatever your level
- [ ] A card that gives HP on a timer (Recovery Aura, card 34) shows a green number at each
      step and stops at the maximum

### Poisons and regeneration on monsters

- [ ] Inflict a card that drains HP over time on a monster (card 455: 8 % every 4 seconds) and
      select it: its HP bar drops by that share at each step for you and for a second player who
      has it selected, and the drain stops at 1 HP without killing it
- [ ] A regeneration card on a monster (card 1426: 20 % every 6 seconds) refills its bar up to
      its maximum and no further
- [ ] Put card 455 on an attack that lands about once a second and keep hitting the same monster:
      the 8 % drops keep coming every 4 seconds while the hits land, rather than starting only 4
      seconds after the last one
- [ ] At each step the amount rises from the monster as a number, red for a drain, for everyone
      on the map whether or not they have it selected
- [ ] The same draining card on a Training Stake (monster 195, immune to debuffs): no `bf` is
      sent, no drain number rises from it and its HP bar only drops by the hits themselves. A good
      card still lands on it
- [ ] A Training Stake doesn't open a target window when selected (its data hides it), so read
      its HP from the bar over its head

### Commands typed wrong

A game master, a moderator and an ordinary account.

- [ ] `$Event`, `$ChangeClass`, `$SetLevel 0`, `$SetGold abc`: nothing changes and the command's arguments show in yellow in
      the chat window. An argument that takes one of a list of names shows the names
- [ ] `$Nothing` shows `$Help` in yellow to the game master and the moderator
- [ ] As the moderator, `$Help` lists only the moderator's commands, and `$SetGold 5` answers nothing
- [ ] As the ordinary account, `$Help`, `$Ban` and `$Nothing` answer nothing
- [ ] `$Teleport 1 5000 5000`, `$Teleport 9999`, `$Buff 9999` and `$ChangeChannel 99` open the client's "You cannot find ..." window
- [ ] `$Kick` or `$SetLevel 50` on a character who is logged out opens "The player is not logged in."; on one who is in the
      game, also on another channel, it answers "Done" in green
- [ ] `$Gift 2024 5 0 0 <logged out character>` says the gift was delivered, and the parcel is there at their next login

### GM monster commands — `$SpawnMonster` and `$KillMonsters`

Two clients on one map: a GM account and an ordinary account. Both commands act on the map the GM
stands on. `$SpawnMonster` creates monsters in memory only, and `$KillMonsters` kills without
crediting anybody. Pick three templates from `NpcMonster`: one hostile that walks, one that walks
but is not hostile and one hostile that cannot walk (in the data this was first run with, 784, 567
and 686):
`SELECT "NpcMonsterVNum", "Level", "IsHostile", "CanWalk" FROM "NpcMonster" ORDER BY "Level";`

- [ ] On the GM account `$Help` lists `$SpawnMonster VNum Count` and `$KillMonsters [Radius]`; on
      the ordinary account it lists neither, and running them does nothing

`$SpawnMonster`:

- [ ] `$SpawnMonster 784 5` puts five monsters in a row around the GM, not stacked on one cell, and
      the second client sees them appear
- [ ] `$SpawnMonster 784 20` puts four rows of five around the GM
- [ ] `$SpawnMonster 784 21` spawns nothing and shows the command's arguments: twenty is the most one command spawns
- [ ] A VNum that is not in `NpcMonster` (32000) spawns nothing and opens "You cannot find 32000."
- [ ] The hostile walker attacks and walks about near where it appeared; the non-hostile walker
      does not attack until it is hit, and then fights back; the hostile one that cannot walk
      stays where it is and attacks when approached
- [ ] Kill one by hand and wait longer than its respawn time: it does not come back
- [ ] Restart the world server: the spawned monsters are gone, and
      `SELECT COUNT(*) FROM "MapMonster"` gives the same number before and after

`$KillMonsters`:

- [ ] Spawn the stationary monster ten times, then `$KillMonsters 1`: only the ones within one cell
      of the GM, in both directions, are killed; the rest stay alive
- [ ] `$KillMonsters` with no radius kills the ones within five cells
- [ ] A monster 16 cells away or more survives `$KillMonsters 255`
- [ ] Both clients see each monster play its death, not just vanish
- [ ] Neither the GM nor the ordinary account gains experience, job experience, gold or
      reputation from these kills, and nothing falls on the ground (use characters that can still
      level)
- [ ] A monster spawned with `$SpawnMonster` does not come back after being killed this way; a
      monster that belongs to the map does, after its respawn time
- [ ] The ordinary account cannot use it
- [ ] A monster with a summon-on-death card still summons when killed this way, as any death does
- [ ] The monsters it summons do not respawn once killed
- [ ] Not verifiable yet: instances. The command raises the ordinary death event, so the
      time-space progress and Act 4 handlers may react to a kill made with it there; nobody has
      run it in a time-space, a raid or Glacernon
- [ ] Not verifiable yet: telling monsters made by `$SpawnMonster` apart from the map's own. The
      command kills any living monster in the square, so on a map with `MapMonster` rows it also
      removes those until they respawn (or the server restarts, for the ones without respawn)
## Character

### Character card and Self-Introduction

- [ ] Right-click another player's portrait: the card opens and shows their family tag, or none
      when they have no family
- [ ] Use a Self-Introduction (1117), type a line and confirm: "Your self-introduction has been
      registered", the item is used up, and the card shows the line
- [ ] Type more than 60 characters: the card shows the first 60
- [ ] Log out and back in: the card still shows the introduction

### Mounts

- [ ] Mount a vehicle: a three-second bar runs, then the sprite changes **and** you move faster
- [ ] Dismount: the speed returns to the class value
- [ ] Wear a wing skin (4435), mount and dismount: the wings are back on your character, for you and
      for a second client. The same after transforming into a specialist and back
- [ ] Speed survives a map change while mounted
- [ ] With a second player watching, ride out of the map and come back: the watcher sees you on
      the mount, not on foot; the same when the watcher enters a map where you already ride
- [ ] Walk, cast a skill, or take a hit during the mounting bar: you don't mount
- [ ] With a second player watching, start the mounting bar: while it fills, the watcher sees your
      character in the busy pose a progress bar puts it in, the same as on your own screen. The
      same holds for a timespace lever, an item collected from an NPC and a specialist bar, and for
      a partner's specialist bar (the partner, not you, is shown busy)
- [ ] Start the mounting bar and transform into your specialist straight after: the specialist
      bar doesn't finish off the mount, and the other way round
- [ ] Use a Movement Scroll (5214): after the bar you ride one of the novice mounts at its own
      speed, and the scroll count drops by one; use one again to dismount, and none is used
- [ ] Not verifiable yet: which mounts the Movement Scrolls (5214, 5066) really draw from. Their
      descriptions only say "one of the various mounts", and no trace has a use of either, so they
      draw from the six novice mounts as a stand-in; seeing only those here confirms nothing
- [ ] Use a Novice Mount Scroll (5833) below level 70: you ride one of its six mounts, slower than
      that mount on its own, and the scroll stays; at level 70 it says your level is too high
- [ ] With a pet and a partner out, mount: both leave the map. Change map while riding: they stay
      away. Dismount: they come back next to you
- [ ] Sit down (`x`) and mount: you stand up first, then the bar runs
- [ ] With any bad effect on you (`$Buff 7`), use a mount: "You cannot transform because of a bad effect." shows, and no
      bar starts. The same when the effect lands while the bar runs. Once it ends you can mount again, and a mounted
      player who takes a bad effect can still dismount
- [ ] On maps 205 to 220 without an Ice Flower Oil, Heat of the Burning Sword (339) is a bad effect too and refuses the
      mount; so do Resurrection Side Effects (44) for their three minutes
- [ ] Not verifiable yet: that these two refuse a mount on the official server; nothing recorded shows either way
- [ ] Open a personal shop and use the mount: nothing happens
- [ ] Die while riding: you fall off the mount, and revive on foot at walking speed
- [ ] Use a Magical Camel Parchment Scroll (5923): you ride the camel and the scroll is used up
- [ ] Ride the camel of the Grenigas Relic (5914) on a desert map such as the Treasure Hunt Camp
      (200): it is clearly faster than on Chicken Farm Path, and back to its own speed after
      leaving the desert. The same holds for each region a mount's description names (Glacernon,
      NosVille, Port Alveus, Mount Krem, the Region of the Burning Sword, Moritius, Undercity)

### Costume scrolls

A character with a few Halloween Costume Scrolls (1913) in the Main bag, and a second player watching.

- [ ] Use one: the character turns into one of the ten monsters the scroll's description names, the
      watcher sees the same monster, and the stack drops by one; the Catrisha it can give is the
      plain Catrisha (morph 1000454), never Princess Catrisha (1000324)
- [ ] Change map: the character arrives still in that form, for the watcher too
- [ ] After re-running the parser on a database imported before costume morphs moved to
      1000000 + the monster vnum, use a scroll: the character still turns into a monster from the
      scroll's list, not into an unrelated sprite or a blank one
- [ ] Use a scroll again: the character is back in its own look and no scroll is used
- [ ] Transformed into a specialist, use one: "You cannot transform into a monster while you are a
      specialist." and the stack is kept; the same on a mount with "You cannot transform into a
      monster while mounted."
- [ ] Die in monster form: the character revives in its own look
- [ ] Log out in monster form and back in: the character is in its own look
- [ ] The Book of Halloween Transformation (1914) gives only the first five of those monsters
- [ ] The Ice Costume Scroll (1947) turns the character into a Kangpen or an Ice Witch; using it
      again turns the character back without using a scroll
- [ ] Not verifiable yet: the Bushtail Costume Scroll (5084). No data file says which monsters it
      gives, so it does nothing yet

### Timed items running out

A character wearing a timed costume (for example a 1-day costume suit) and carrying a second timed
item already bound in the bag, with the delete time of both set a minute ahead in the database.

- [ ] Within a minute of the time passing, the worn costume is gone from the character, from the
      equipment window and for a watcher, and the chat says "Item <name> has expired and
      disappeared."
- [ ] The bound item in the bag leaves its slot with the same message for its own name
- [ ] Log out before the time passes and back in after it: the items are gone at login with the
      same messages
- [ ] Put a worn timed specialist card in a card holder (or a timed fairy in a fairy bead) and take it out:
      the time left carries on, and neither the filled holder nor the card can be traded
- [ ] A timed item never worn (no delete time yet) stays in the bag
- [ ] Wear a timed costume, note its remaining time in the tooltip, take it off and wear it
      again: the remaining time keeps counting down instead of starting over
- [ ] Honeybee Shades (30 Days) (4601 and 4609): the tooltip gives 30 days, wearing them starts the time, and
      the permanent ones (4602, 4610, 8460 and 8468) show no remaining time
- [ ] Put a worn timed costume in the miniland warehouse (or the family warehouse) and let its time
      pass: opening the warehouse no longer lists it and the chat says "Item <name> has expired and
      disappeared."
- [ ] With the warehouse already open when the time passes, taking the costume out empties its slot
      with the same message and nothing reaches the bag

### Class change

- [ ] As an Adventurer of level 15 and job level 20, ask Mimi Mentor for a new class with something worn: it is
      refused. Take everything off and ask again: the new class wears its weapon, second weapon and
      armour of level 15 at once and Character Info counts them. An Archer has arrows and a Swordsman bolts in
      the bag, and the first shot reloads instead of saying there is no ammunition
- [ ] Skill Info holds the class's two base attacks and one more skill, and nothing else; the rest is sold by
      the skill teacher. Remaining CP is 42
- [ ] The job level is 1 and the job experience bar has not moved; HP is full, MP is what it was
- [ ] What was on the quick bar is still there, basic actions included
- [ ] An adventurer without a side or a family joins the Angels or the Demons: the wings play, the side's line crosses the
      screen and Character Info shows the side. A second change keeps the side
- [ ] `$ChangeClass` to another class
- [ ] The skill bar holds the new class's skills, not the old ones
- [ ] No leftover icons the client refuses to cast
- [ ] **Relog** and confirm you are still the new class with its skills, and the old skills
      have not come back — the rows behind the list have to be gone, not just the in-memory list
- [ ] With a second player online, `$ChangeClass <class> <name>` changes them the same way:
      their portrait and look switch, and they get the "class changed" message
- [ ] `$Gold <amount> <name>` on another player shows them "You have received: N Gold", and
      `$SetLevel <level> <name>` plays the level-up effect on them
- [ ] As an adventurer of level 15 or more at job level 19, kill monsters until job level 20:
      the client's line saying the class change level is reached is written in yellow in the chat
      and across the screen, then its line saying the maximum job level is reached, and the "job
      level increased" line does not appear
- [ ] An adventurer under level 15 reaching job level 20 still shows the "job level increased" line
- [ ] With the Character window open and NosMates owned, change class at Mimi Mentor: the
      NosMate row under the equipment still shows every pet and partner, and a pet in the team
      keeps its portrait

### Skill teachers

- [ ] Talk to a skill teacher (NosVille Training) and pick Learn Skill: the Academy window
      lists the 18 training courses, with their prices and levels on hover
- [ ] The second tab lists only your own class's skills
- [ ] Double-click a course you have the level and gold for and confirm: "You've learned a new
      skill", the gold drops by its price and the course appears under Skill Info > Training
- [ ] Learn a skill from a teacher: "You've learned a new skill" is written in yellow in the chat,
      not across the screen, the skill's icon pops up over the character and the quick bar is
      redrawn
- [ ] Buy the stronger course of the same kind: the weaker one disappears from Training
- [ ] Try the weaker one again: "You've already learned a higher level"
- [ ] Try a course above your level: "You cannot learn that yet", no gold taken
- [ ] **Relog**: the bought course is still there
- [ ] Skill Info > Skill shows "Remaining CP": 40 plus two per job level, minus the CP of the
      class skills you bought (training courses and the skills given at creation cost none)
- [ ] Buy a class skill: Remaining CP drops by its cost straight away
- [ ] Try a class skill that costs more CP than you have left: "You don't have enough CP", no
      gold taken
- [ ] Buy Life Extension (+150 HP) with the Character Info window (`p`) open: the maximum HP
      rises by 150 straight away; Mental Training does the same for MP
- [ ] With the Character Info window open, finish the tutorial step that teaches the beginner courses: melee
      attack, hit rate, ranged attack and dodge rise by 3 and each defence by 1 or 2. Buying the next Strength
      course raises melee attack by 9 more, Speed the hit rate, ranged attack and dodge, and Intelligence the
      attack of a Mage. Half of the points, with those of the level, go to the defence of the same kind
- [ ] Efficient Attack and Self-defence raise the attack and defence lines in Character Info
- [ ] **Relog** with those courses known: the maxima and lines keep their bonus
- [ ] Log out at full HP and MP with Life Extension and Mental Training known,
      and log back in: both bars are still full, not short by the bonus
- [ ] As an Adventurer knowing a few courses, change class (`$ChangeClass 1`): Skill Info >
      Training still lists them and their HP/MP bonus stays, without a relog
- [ ] Change class with a full bag: what the class starts with and does not fit arrives as a parcel
- [ ] The HP and MP recovery courses make the bars refill faster while standing, by the same part of their
      points as of the class rate: a level 8 adventurer with the beginner HP course regains 25 HP every two
      seconds standing and 50 sitting. The beginner Natural Healing course raises that part by 20 points
- [ ] With champion level 0, double-click a [Beginner] PvP Damage Boost book: "You cannot
      learn that yet" and the book stays
- [ ] At champion level 10, double-click it: "You've learned a new skill", the book is used up,
      no gold is taken and the boost appears under Skill Info > Training
- [ ] Double-click a second copy: "You've already learned" and the book stays
- [ ] At the tome's champion level, read a Bear Loa Tome (2468) with Character Info (`p`) open: the
      maximum HP rises by 7000. An Eagle Loa Tome (2469) raises ranged attack by 120, ranged
      defence by 60, hit rate by 240 and dodge by 120
- [ ] Read a Vitality Guide (2721): the maximum HP and MP each rise by 3000
- [ ] With Aurelius Roshu's Primordial History (1) known, a kill gives 5% more experience than
      the same kill without it
- [ ] Run the parser again, then send a Golden Gloopy Cake (709) out without touching the database:
      the owner gets card 840 and its icon shows in the buff bar

### Mini pets

- [ ] Double-click a mini pet (8585) in the equipment bag: it leaves the bag and floats beside you
- [ ] Log out and back in wearing it: it floats beside you again
- [ ] Open the character window: the paw slot shows it. Drag it from there to the bag: it goes back to the
      bag and disappears
- [ ] Right-click a 7-day mini pet (`$CreateItem 8589`) in the equipment bag: its info window
      opens and says "remaining time 7Day"

### Equipment gates

- [ ] Try to wear an item above your job level: the message says the **job level** is too
      low, not that you are the wrong class
- [ ] Try to wear an item for another class: that one still says wrong class
- [ ] `$SetJobLevel` above the requirement, then equip — it succeeds
- [ ] `$CreateItem` an item that binds when worn and double-click it: the client's own
      "cannot be traded after wearing" question opens, in the client's language
- [ ] Answer yes: the item is worn; answer no: it stays in the inventory
- [ ] Wear a specialist card and a ring, take them off and list both on the NosBazaar: both are
      accepted. In a personal shop the ring is accepted and the specialist card is not, since
      Item.dat marks every specialist card as not tradable. The costume that bound itself above is
      refused by the NosBazaar, a personal shop and the family warehouse, and closes a trade window
      it is dropped into
- [ ] Wear a Protection Amulet (283), take it off and drop it into a trade window: it is offered.
      Wear Protection Amulet (Event) (8542): the client asks first, and once worn it is bound
- [ ] Wear a weapon, take it off and trade it to a second character: the trade goes through
- [ ] Fill the Equipment bag and try to take a worn weapon off: it stays on and a yellow chat line
      says the inventory is full, with nothing in the centre of the screen
- [ ] A timed amulet (Amulet of Attack Level, 180) that was never worn can be listed on the
      NosBazaar, put in a personal shop, sold to an NPC and traded. Wear it once and take it off: its
      usage time keeps counting, the NosBazaar ignores the listing, a personal shop refuses to open,
      the NPC says the item cannot be sold, and dropping it into a trade window closes the trade
- [ ] With a melee partner (Tom, 318) in the team, drag the magic partner armour (995) and
      Freya's partner specialist card (4803, worn by magic partners) onto it: both are refused
      with the client's partner-cannot-use-this message and stay in the bag. The melee partner
      armour (997) and Aegir's card (4800) go on
- [ ] Move a partner specialist card into the Card inventory (inventory, ADDITIONAL), show a partner in
      the character window (key P, click its portrait) and double-click the card: the partner wears it,
      and a card it already wore takes its place in the Card inventory
- [ ] With a partner wearing its specialist card in the team, press the card button beside its
      portrait and let the bar run out: the party panel shows the card's name (Guardian Lucifer
      for card 4324) in place of the partner's name. Press it again: the partner's own name returns

### Putting gear on

- [ ] Double-click a weapon, an armour and a hat in turn: each goes on with no effect played
      over the character, the equipment window shows it at once, and the walking speed is
      unchanged afterwards
- [ ] With a fairy worn, put on an armour: the fairy stays drawn beside the character
- [ ] Put on a fairy: it appears beside the character, and a second client on the map sees it
- [ ] Damaged, put on a ring with no HP or MP: the HP and MP bars keep their current values
      and maxima, with no flicker; then put on a +HP hat: the HP maximum grows at once and the
      current HP stays where it was

### Specialist transformation

- [ ] Put a specialist card in the bag (not worn), log out and back in: it is still in the
      EQUIP tab at its slot, with its upgrade and perfection
- [ ] With SP points, log out and back in: the SP bar under the portrait still shows them, and
      transforming works
- [ ] Wear a specialist card with 0 SP points and 0 additional SP points, then transform:
      the client's own "You have 0 specialist points. Transformation cancelled." appears,
      in the client's language, and the character does not transform
- [ ] With points, transform: the five-second bar runs and the character transforms when it
      ends, not before
- [ ] Use a skill with a long cooldown, then press the specialist button before it is ready:
      the client's "Can be transformed once the cooldown of all skills is complete." appears and
      no bar runs. Once the skill is ready again the bar runs
- [ ] Transform and untransform with every card skill ready: the chat says the side effects last
      10 seconds, and the button transforms again after them
- [ ] Transform, use a card skill with a long cooldown, then untransform straight away: the side
      effects last ten seconds more than that skill's remaining cooldown, and the button refuses to
      transform until then
- [ ] Have a pet or partner cast a buff on you while transformed, then untransform: its icon
      leaves the buff bar with no "effect ended" line, and a permanent card (specialist wings)
      stays
- [ ] Transform beside a second client: on the second screen the character takes the card's
      look with its weapon drawn and plays the same end-of-transformation animation as on your
      own screen
- [ ] Wear a specialist card whose instance carries attack and defence, hit a monster, then
      transform and hit it again: the transformed hits are larger by about the card's attack
- [ ] Untransform: the hits go back to the untransformed size
- [ ] While a bad effect (a bleeding, for example) runs on you, try to untransform: a line in the middle of the
      screen refuses and the card stays on; once the effect ends it comes off
- [ ] Put a skill on the quick bar while transformed, untransform and transform again: the
      bar shows the normal skills while untransformed and that skill again once transformed
- [ ] After re-running the parser on an existing database, transform with a card at
      specialist level 0: the skill bar shows the card's first six skills and the basic attack
      hits. At level 4 the seventh appears, and at level 20 all eleven
- [ ] Wear a fire fairy and use a fire skill on a monster: the hits are larger than the same
      skill with no fairy worn
- [ ] Open the character window while transformed and untransformed: attack, defence and
      the resistances move with the card, and the card counts for nothing until transformed
- [ ] Give a worn card attack, defence and HP/MP perfection points (20 each), transform and open
      the Character window (P): attack goes up by 200, all three defences by 200, and the HP and MP
      maximums by 2000; untransform and they drop back
- [ ] Transform with a card one kill short of the level that unlocks its next skill (set the
      card's level and experience in the database), use a card skill, then kill a monster: the
      level-up line, "skill learned" in the chat and across the screen, and the new skill on the
      skill bar all appear without untransforming, and the skill used before is still cooling down
- [ ] With a job level different from the card's level, open the Character window (P): while
      transformed "Job level" shows the card's level and its experience, and the job level again
      after untransforming
- [ ] Transform with a card that walks faster (Ninja 902 +1, Chicken 907 +2): `cond` carries the
      class speed plus the card's bonus, and a long walk takes visibly fewer steps; untransform and
      the speed goes back to the class value. A card without a bonus leaves the speed unchanged
- [ ] With a second client next to you, transform and untransform: on the second client your
      character plays the same short animation as when an official server shows it, and nothing
      else changes on screen
- [ ] Transform with skills on the quick bar: the skill bar, the quick bar, the SP points bar, the
      level bar and the character window all show the card once the transformation effect plays
- [ ] Have a pet or partner cast a buff on you, then transform: its icon leaves the buff bar as
      the transformation starts, with no "effect ended" line in the chat, and a second client on
      the map sees the icon go too. A permanent card (specialist wings) stays
- [ ] Transform beside a second client: on your own screen the character keeps its weapon,
      costume and wings on the card's look although your client is no longer sent its own gear
      line, and the second client still sees the card's look with its weapon drawn
- [ ] With a buff running and a second client beside you, take the card off: the cooldown line and
      the cooldown bar appear, the buff icons leave the bar without a line in the chat, the
      character plays the end-of-transformation animation with the class's own gear on both
      screens, and the skill bar, SP points bar, level bar and character window go back to the
      class. When the cooldown ends, the "you can transform again" line appears

### Specialist card upgrade

- [ ] Put a +0 specialist card in the bag with angel feathers, full moon crystals and green
      souls, open an Alchemist's shop and press the card upgrade button, then drag the card in:
      the window shows 80 % success, 0 % soul destroyed, 20 % failure, 200 000 gold, 1 full
      moon, 3 feathers and 2 souls
- [ ] Press Upgrade and confirm: on success "Upgrade to next level successful." appears, the
      card turns +1 and the gold, feathers, full moon and souls go down
- [ ] On a failure, the card keeps its level, the souls stay and the rest is spent
- [ ] Upgrade a +9 card at job level 41 or more until the soul is destroyed: "Specialist
      Card's soul was destroyed." appears and the card can no longer be upgraded
- [ ] Try a +5 card below job level 41, or with too few feathers: the matching message
      appears and nothing is spent
- [ ] Drag a +15 card in with 32 full moons, 80 feathers and 2 Dragon Gems (2630): the
      window shows 1.2 % / 70 % / 28.8 %, 1,250,000 gold and the Dragon Gems, and Upgrade
      rolls the attempt instead of saying the maximum was reached
- [ ] A +20 card cannot be upgraded further
- [ ] Drag in a +0 Master Wolf (4437) or Demon Warrior (4532) card: the window asks for green
      souls, and Upgrade with green souls in the bag rolls the attempt; a Gladiator (4500)
      asks for Dragon Skin, a Flame Druid (4580) and an Achilles (8889) for Orc Soulstones,
      and with those in the bag Upgrade rolls the attempt and a success spends them
- [ ] Drag a +15 Achilles (8889) in with Dragon Gems and Dimensiolith shards: a success spends
      the gems and one shard
- [ ] With only the event copies of the Lower SP Protection Scroll (9463) and the Full Moon Crystal
      (9131) in the bag, a protected upgrade of a +0 card goes ahead and spends one of each; the
      Higher one (9464) does the same from +10
- [ ] A +15 card at job level 60 is refused with "The specialist card can only be upgraded further from
      job level 61."; at job level 61 the attempt is rolled

### Event specialist card upgrade

The odds are those of a plain card upgrade; no source says whether an event card's own
window uses other ones, so the percentages the window shows are the check.

- [ ] `$CreateItem 900` (Pyjama card) and `$CreateItem 5207` (Pyjama Upgrade Scroll), then
      double-click the scroll away from any NPC: the card upgrade window opens and the scroll
      stays in the bag
- [ ] Drag the card in: note the success, soul destroyed and failure percentages the window
      shows, and that it asks for no gold and no other material. Compare them with the plain
      upgrade window's for the same level above; a difference means the event odds are wrong
- [ ] Press Upgrade: on success "Upgrade to next level successful." appears, the card turns +1,
      one scroll is gone and the gold has not moved
- [ ] On a failure the card keeps its level and the scroll is still spent
- [ ] Do the same with the Chicken card (907) and its scroll (5107), the Pirate card (4099, and
      the event copy 4100) with its scroll (5519), and the Jajamaru card (908) with its scroll
      (13871): that window shows a success and a failure chance only
- [ ] Drag the Chicken card into the Pyjama window: "This card cannot be upgraded." appears and
      nothing is spent
- [ ] With the window open but no scroll left, press Upgrade: "Not enough ingredients" appears
- [ ] With the scroll's window open, an NPC upgrade sent by a modified client does nothing (not
      verifiable from a stock client)

### Divine, Champion Blessing and Blessed Resistance scrolls

Double-click each one away from any NPC. Existing databases need one parser run first.

- [ ] Divine SP Upgrade Scroll I (13873) with a +14 card, its materials and gold: the card window
      shows 100 % success and 0 % destroyed, Upgrade gives +15 and spends the materials and one
      scroll. A +15 card says "Can be used to upgrade +14 specialist cards." and spends nothing;
      13874 to 13878 do the same from +15 to +19
- [ ] Lower Divine Perfection Scroll (13879) with a card of perfection 60 to 79, the higher one
      (13880) from 80 to 99: the SP Perfection window opens and the attempt never fails. A card
      outside those levels is refused with the line naming them
- [ ] Champion Blessing Scroll (13789 or 13814) with a champion weapon: the Bet window shows the
      scroll's icon. A failure keeps the rarity and spends the scroll, a success keeps the scroll
- [ ] The random ones (13789, 13802) replace the shell options on a success, the static ones (13814,
      13839) keep them
- [ ] The guaranteed one (13802 or 13839) always gives a rarity from 1 to 8, which can be lower
      than before, and is spent. Ordinary gear is refused in both
- [ ] Blessed Resistance Scroll (13885) with two pairs of gloves: the window shows a rate of 100 %
      and Combine gives one pair at the summed level and spends one scroll
- [ ] Combine two pairs of Steam Gloves (8653): they combine. Put Steam Gloves with Rusty Steam Gloves
      (8803): "Cannot be used." shows, and nothing is spent. The same goes for every pair whose
      description says it can only be combined with the same item
- [ ] Divine Soulstone (13884): double-click it, then click a card below +15 in the bag. It asks
      first, then the card is +15 with at least job level 51. A card at +15 is refused
- [ ] Blue Soulstone (1620) on one of the first four cards of a class, Silver (13473) on the fifth to
      eighth, Golden (13474) on any: the question names +9, then the card is +9 with at least job
      level 41. A card of another number, or already at +9, is refused and the stone stays
- [ ] Not verifiable yet: the soulstones and gear for finishing Acts 4, 6 and 7. No recording shows
      when they are handed over
- [ ] Not verifiable yet: new random shell options from 13789 and 13802. They keep the options the
      item has

### Equipment upgrade

- [ ] Put a +2 weapon of rarity 8 in the bag with Cella Powder (1014) and Soul Gems (1015),
      open Teoman's Use Shop, pick the upgrade tab and drag the weapon in: the window shows
      90 % success, 10 % fixed, 0 % fail, 3,000 gold, 80 Cella Powder and 2 gems
- [ ] Press Upgrade and confirm: the item is never destroyed, and exactly 3,000 gold is taken
- [ ] A +7 weapon of rarity 0 and one of rarity 8 show the same 5 % / 3 % / 92 % and the
      same 400,000 gold, 380 Cella Powder and 2 full gems
- [ ] A +10 weapon shows 1,250,000 gold, 1200 Cella Powder, 4 Dimensional Force (2774) and
      1 shard (2748), and can be upgraded up to +13
- [ ] Drag a +13 weapon into the upgrade window, press Upgrade and confirm: "Cannot be upgraded any
      more." shows, the window empties and nothing is taken
- [ ] Each failed or protected attempt from +10 fills the pity gauge bar in the item
      window's corner; a full bar makes the next attempt succeed and empties it
- [ ] Below +10 the bar never appears
- [ ] Double-click an Equipment Protection Scroll (1218) away from any NPC: the item upgrade window
      opens with two tabs beside it, the protected upgrade and the protected gamble, and no scroll is
      used up yet. An upgrade or a gamble there spends one scroll and a failed one keeps the item: "The
      item survived thanks to the protection spell." is on the screen for an upgrade
- [ ] In the scroll's upgrade window press "Max. Upgrade" and confirm: the attempts follow each other
      until one succeeds, the level gets fixed, or the scrolls, gold or materials run out. The
      protected card window (1363, 1364) repeats the same way
- [ ] In the scroll's Bet window drop a weapon with a shell: 500 gold, 5 Cella Powder and one scroll are
      listed, and "Before" lists the shell's options. After a bet that changes the rarity, "After" does too
- [ ] Pick a rarity in the Bet window and press "Auto-Upgrade": it bets until the weapon has that rarity
      or a higher one, or until something runs out, and the window can be used again afterwards
- [ ] Double-click a Gold Upgrade Scroll (`$CreateItem 5369`): the gold scroll upgrade window opens.
      Upgrade there: one gold scroll is used, any plain scrolls (1218) stay, and a failed attempt
      keeps the item instead of destroying it
- [ ] Double-click a Lower (1363) or Higher (1364) SP Protection Scroll: the protected card upgrade
      window opens
- [ ] Double-click a Dragon Card Protection Scroll (9287 or 9465) and upgrade a card from +15 to +19: a
      destroyed soul is saved, and one of these scrolls is spent. A Higher scroll does not protect these levels
- [ ] Open the window with a premium scroll (9497, 9498 or 9499): the attempt spends that scroll and half
      the gold, feathers and Full Moon Crystals. The window still shows the full price
- [ ] The event copies (9458, 9459, 9463, 9464) open the same windows as the scrolls they copy, and
      with only event copies in the bag each upgrade or gamble there spends one of them. 9458 and 9459
      only work on gear bound to the character: any other gear is refused with "Can only be used on items
      that are bound to your character" and nothing is spent
- [ ] At Teoman the plain upgrade window opens, and an upgrade there spends no scroll
- [ ] The gold scroll window (`wopen 43`) asks for half the gold and Cella Powder of the plain
      upgrade (40 000 gold and 110 Cella at +5), and the upgrade takes exactly that
- [ ] Drag a ring or a fairy onto the upgrade window: the slot stays empty
- [ ] With the upgrade window open, accept a trade: the upgrade window closes, and Teoman cannot
      be talked to until the trade ends

### Rarity gamble with an amulet

Scene: `/mnt/project-files/rarify-amulets/scene.sh` (stack stopped; `USES=n` sets the amulet's uses).
It gives Teoman's copy on Chicken Farm Path the gambling shop (shop type 4).

- [ ] Wear a Blessing Amulet (282) and gamble a rarity 0 sword through Teoman's Bet window until
      one fails: the sword stays, and the screen says "The item survived thanks to the protection
      spell."
- [ ] A successful gamble says "Gamble successful! Rarity level: N" in the chat with the real
      number
- [ ] The information window of an armour gambled to rarity 7 adds its rarity points to one stat at a time:
      over the same armour at rarity 0, the melee, ranged and magic defence and the dodge together go up by
      twice the item level plus 10, with the melee defence up the most and the dodge the least
- [ ] A level 10 champion weapon of rarity 7 has 205 points more in its damage and hit rate together
- [ ] After the amulet's last use (three for 282 and 283, two for 498 and 499) the chat says
      "CAUTION: The amulet's protection has expired." and the amulet slot of the character
      window is empty
- [ ] Gamble with a protection scroll while the amulet is worn: the client is told to unequip the
      amulet first, and nothing is charged
- [ ] Gamble a champion item while wearing a normal amulet: "You are wearing an incorrect amulet."
- [ ] Gamble a rarity -1 sword with no amulet (`/mnt/project-files/pr-shots/gamble-negative/scene.sh`):
      the gold is taken and it rolls like a rarity 0 one: "Gamble successful! Rarity level: N", or the sword
      is destroyed on a miss

- [ ] Carry an Amulet for Increasing Rarity (259) in the equipment bag and gamble a rare 3 sword:
      it becomes rare 4 whatever the roll, the screen says "The rarity level was increased by the
      Amulet for Rare Rising.", and the amulet is gone from the bag
- [ ] A rare 7 sword gambles normally with that amulet in the bag, and the amulet stays
- [ ] A champion item ignores amulet 259 and is raised by one with the champion versions (4261,
      4263) instead, up to rare 8; an ordinary item ignores the champion versions

- [ ] Wear a Champion Blessing Amulet (4264) and gamble a champion item (`SWORD=4958 AMULET=4264`
      in the scene): the gamble goes through, a failure keeps the item, and rare 8 can come up
- [ ] Gamble an ordinary sword with the Champion Blessing Amulet worn: "You are wearing an
      incorrect amulet." and no gold is taken
- [ ] Do the same with the random Champion Blessing Amulet (`SWORD=4958 AMULET=4262`): the bands,
      the protection, rare 8 and the three uses match 4264. Every success also replaces the shell
      options, shown in the item window; 4264 keeps them, and a lost bet keeps them with both
- [ ] The champion amulets that add one rarity do the same: 4261 replaces the options, 4263 keeps them
- [ ] `$CreateItem 4958 7`: the champion weapon already has shell options, five to twelve of them with
      one of rank S. At rarity 0 it has none. The options never repeat an effect
- [ ] Wear Weakened Fernon's Cursed Amulet (`SWORD=4958 AMULET=4574 USES=1`) and gamble the champion
      sword: a failure keeps it with "The item survived thanks to the protection spell.", and after
      that single gamble the chat says "CAUTION: The amulet's protection has expired." and the amulet
      slot is empty. An ordinary sword is refused with "You are wearing an incorrect amulet."
- [ ] Wear an event amulet (`AMULET=8541`, then 8542, 8543 and 8544 with `SWORD=4958` for the last
      two) and gamble a sword that is not bound: "Can only be used on items that are bound to your
      character." appears, the Bet window closes, and no gold, Cella or amulet use is taken
- [ ] Bind the sword to the character (stack stopped: `UPDATE "ItemInstance" SET "BoundCharacterId" =
      <character id> WHERE "ItemVNum" = <sword vnum>;`) and gamble again: the amulet works like its
      ordinary version

### Services an NPC offers

The parser imports `shoptype.dat`: each shop type lists the services its NPC offers. The client
draws a shop's tabs from its own copy of that file, so a desync only shows when the NPC's server
shop type differs from the one its dialog opens.

- [ ] Teoman (shop type 3) upgrades equipment; the Alchemist (shop type 7) upgrades and perfects
      specialist cards and combines resistances
- [ ] Give a Teoman copy's `Shop` row a type whose `shoptype.dat` line has no 4 (e.g. 1) and keep
      its dialog: the upgrade tab still shows, but pressing Upgrade and confirming changes nothing
      and takes no gold
- [ ] Salim's "Purchase Family Extensions" (shop type 48, service 41) lists Attack and Defence
      Power Boost Level 1-6 before the four extensions; another NPC's shop never does. The list comes from the imported `FamilyUpgrade`
      rows, so with game data that has none it is empty on every build
- [ ] An accessory shop whose type lists service 10 (e.g. 5) opens the cellon window; the
      Alchemist's tab for the card upgrade (`n_run 12 9`) and SP Perfection (`n_run 12 41`) open there
      and nowhere else
- [ ] As family head of a level 20 family, buy Attack and Defence Power Boost Level 1 and then the
      next levels: each takes its price in gold, a level bought twice says it is already purchased, and
      a level whose previous one is missing asks for it first. The Character Info window's defence
      rises at once by 1, 2, 4, 6, 8 then 10%, for the buyer and every other member online
- [ ] Before buying the boost, order a team pet to hit a monster with no defence and note its damage
      numbers; with the boost bought, the same hits rise by the boost's percentage (against a monster with
      defence they rise by less, since defence is taken off afterwards). A quest bonus of the family
      (experience, gold) changes nothing for the pet.
- [ ] Buy Reduced Teleportation and Ship Costs Level 1, 2 and 3: a paid NPC teleporter (the Wedding
      Gazebo butler, 500 gold) then takes 375, 250 and 125 gold from every member, and the Glacernon
      ship 37 500, 25 000 and 12 500 instead of 50 000; a character outside the family still pays full
- [ ] Salim also lists Improved Food and Snacks Level 1-3 and Improved Potions Level 1-3. With Improved
      Potions Level 3 bought, a Strong Healing Potion (1 000 HP) drunk at low HP fills 1 150; an event
      item that heals like a potion (mooncake) still heals its own value
- [ ] With Improved Food and Snacks Level 1-3 bought, food eaten while sitting and snacks heal 5, 10 and
      15% more on every digestion tick; potions are unchanged by it

### Upgrading a fixed item with the Amulet of Reinforcement

Scene: `SHOPTYPE=3 FIXED=1 AMULET=284 sh /mnt/project-files/rarify-amulets/scene.sh` (a +2 fixed sword,
the Amulet of Reinforcement worn with 3 uses, Teoman's upgrade tab).

- [ ] Without the amulet, upgrading the fixed sword is refused with "This item has a fixed level."
- [ ] With the amulet, the upgrade goes through: a success says "Amulet of Reinforcing was used for
      fixed levels." and the sword is no longer fixed; each attempt on a fixed item spends a use
- [ ] Upgrading an item that is not fixed leaves the amulet's uses alone
- [ ] After the last use the chat says "CAUTION: The amulet's protection has expired." and the
      amulet slot is empty

### Specialist points

- [ ] Wear a level 60 specialist card and right-click the SP button by the portrait: the card
      window opens with its level, name and the skills it has unlocked
- [ ] In the bag's EQUIP tab, right-click a specialist card: the same window opens for it
- [ ] Transformed, spend points on attack, defence, element and HP/MP: the free points go
      down by the cost of each level, and the character window's damage, defences,
      resistances, element rate, HP and MP rise
- [ ] Try to spend more points than the card has, or spend them untransformed: nothing is
      spent; untransformed, the client says the card must be equipped
- [ ] Use a Point Initialisation Potion (`$CreateItem 1366`) through the reset button: every
      point comes back, one potion is gone and the client says the points were restored
- [ ] Reset again with nothing spent: the client says the card was already reset and the
      potion stays; reset without a potion: the matching message appears
- [ ] A level 99 card at +15 has 410 points; at +20 it has 486, and attack can be raised
      past level 100 up to 120
- [ ] Transformed with a Warrior card and 30 points, keep attacking a monster: the SP point
      bar drops by 3 a second; once it is empty the transformation ends and the 30 second
      cooldown starts
- [ ] Stop attacking for more than 15 seconds while transformed: the bar stops dropping
- [ ] With the basic points gone, the additional points are spent next

### Specialist card perfection

- [ ] Put a specialist card in the bag with its perfection stones (a Warrior card takes Small
      Rubies of Completion), open an Alchemist's shop, press the SP Perfection button and drag
      the card in: the window asks 5 000 gold and 1 piece
- [ ] Press Upgrade: on success "Perfecting the SP successful: +1 (...)" names the stat that
      went up, and the gold and one stone are gone
- [ ] On a failure "Perfecting the SP failed" appears and the gold and stone are still spent
- [ ] With a card at perfection 20 the window asks 10 000 gold and 2 pieces
- [ ] Without the card's own stone, "Not enough ingredients" appears and nothing is spent
- [ ] A second-generation card takes the full-size stone each stone's description names (a
      Death Reaper spends an Obsidian of Completion)
- [ ] The Martial Artist's first four cards take the small stones, and every later card the stone its window shows
      (`$CreateItem 4581 1` spends an Orc Hero's Jewel, 2624); the Chicken card is not taken by the window

### Soul Revival Stone

- [ ] With a specialist card whose soul was destroyed in the bag, double-click a Soul Revival
      Stone (1365 or 9039) and click the card: the client asks "Would you like to use Soul
      Revival Stone?"
- [ ] Cancel: nothing changes. Confirm: "The soul finds a new lease of life." appears, one
      stone is gone, the SP bar fills by 10 000 points and the card can be worn again
- [ ] Drop the stone on a card whose soul is intact: "Only for use with cards whose soul has been
      destroyed."; on any other item: "Only for the use of Specialist Cards.". The stone stays
- [ ] A destroyed card that is worn is revived the same way

### Buffs of the same family

- [ ] Drink an EXP potion (1249), then use Ancelloan's Blessing (1286): "Ancelloan's Blessing
      effect activated" appears, the blessing icon shows and the potion's icon disappears, since
      both cards are in Card.dat GROUP 86
- [ ] Two buffs of different families (for example the EXP potion and a fairy booster) both stay
- [ ] `$Buff 69` (Destroy Shield, level 4), then `$Buff 68` (Weaken Defence Power, level 2, same family) at once: the
      first icon stays and the chat says nothing about the second. The other way round, the stronger one takes over

### Specialist card holder

The holders are the box items with effect 69 and effect value 1 or 2, such as 287; the others:
`SELECT "VNum" FROM "Item" WHERE "ItemType" = 5 AND "Effect" = 69 AND "EffectValue" IN (1, 2);`

- [ ] `$CreateItem 287` and a specialist card, raise the card (`$CreateItem <card> 1 7`,
      spend some points, perfect it once). Double-click the holder: the card holder window opens
- [ ] Drop the card on the window: the window closes, "You have placed the Specialist Card in
      the Card Holder." appears, the card's slot empties and the holder stays in its slot
- [ ] Log out and back in: the filled holder is still in the bag
- [ ] Double-click the filled holder: "The Specialist Card has been removed from the Card
      Holder." appears, the holder's slot empties and the card is back. Its window shows the same
      level, upgrade, perfection and spent points as before
- [ ] Trade the filled holder to a second character, who takes the card out: the card arrives
      with its progress intact
- [ ] Transform, then drop another card on an empty holder's window: "You cannot put
      Specialist Cards in the Card Holder while the transformation is in progress." appears
      and both items stay as they were
- [ ] Drop a card whose soul was destroyed: "You cannot put this Specialist Card in a Card
      Holder." appears and nothing moves
- [ ] With every other bag slot full, double-click a filled holder: the not-enough-space
      message appears and the card stays inside

### Partner specialist card holder

The partner holders are the box items of subtype 6 with effect 0, such as 4801.

- [ ] Put a partner card with two learned skills (one at rank A, one at rank D) and some agility on a
      partner, select the partner and use 4801 on it, then confirm: the card leaves the partner
- [ ] Hover the filled holder in the bag: its tooltip names the card, its three skills with their
      ranks (A, D, and the unlearned one) and the card's upgrade and points
- [ ] Double-click the filled holder and confirm: the card is back in the bag; put it on the partner and open its
      page in the character window: the same ranks and agility as before

### Fairy Bead

The Fairy Bead is 4194 (box, effect 69, effect value 3). The client only lets some fairies onto
its window: Sellaim (274) is accepted, Solaris (273) is refused with "Please place your fairy here.".

- [ ] `$CreateItem 4194` and `$CreateItem 274`. Double-click the bead and confirm: the Fairy
      window opens
- [ ] Drop the fairy on the window and press Store: "In Custody." shows for three seconds, then
      the window closes and the fairy's slot empties
- [ ] Log out and back in: the bead is still in the bag
- [ ] Double-click the full bead and confirm: "You have received: 1x Sellaim" appears, the bead
      is gone and the fairy is back at the level it had
- [ ] With every other bag slot full, double-click a full bead: the not-enough-space message
      appears and the fairy stays inside

### Fairy upgrade and enchantment

The Undercity Engineer (Undercity, map 280, where the packet.txt places it) opens both windows through "Use Shop".
Needed: a fairy the window
takes (Sellaim 274), Mystic Power Crystals (2689), Time-Space Shards (2701, 2707 from +6), Fairy Converters
(13201) and gold.

- [ ] Drop the fairy into Fairy Upgrade: the odds and the three costs show (65% at +0). Upgrade and
      confirm: gold, crystals and a shard are gone. A success opens a box naming the fairy, its new level and the
      effect it gained; the item reads "+1" and "This fairy belongs to you."
- [ ] A failed attempt says "The update has failed. The materials have been consumed." and the level stays
- [ ] From +3 an attempt can also overcharge the fairy: the next attempt is refused and names the Golden Tool.
      Double-click that tool (13202), then click the fairy: "The fairy is no longer overcharged."
- [ ] Double-click a Fairy Protection Scroll (13200): the same window opens with the scroll beside the costs, and
      an attempt that would overcharge the fairy only fails
- [ ] The second tab is Fairy Enchantment. Drop an upgraded fairy: its effects are listed under Before. Enchant:
      the same effects come back under After with other ranks and values and an arrow on each. Use keeps the new
      set, Cancel empties the window and the fairy still has the old one
- [ ] Use a Fairy Effect Lock (13252) on the fairy, tick one effect and press Use: the effect is shown between
      plus signs and every later enchantment leaves it alone. A second lock on the same fairy is refused
- [ ] Double-click a Fairy Effect Selection Scroll (13253): the enchantment window opens with a tick on each effect
      that will change; untick one and enchant: that one stays as it was
- [ ] A Fairy Restoration Set (9994) shows the newest effect and takes it away with one level, once until the
      next successful upgrade; the result box names that effect as removed, never as added; a Fairy Reset Hammer (13218) brings the fairy back to +0 with no effects
- [ ] Wear the fairy: an HP effect raises the maximum HP by its value, and taking the fairy off takes it back
- [ ] Store the upgraded fairy in a Fairy Bead: the bead's info lists the level and the effects, and taking it
      out gives them back. The fairy itself cannot be traded, the bead can

### Rune carving

Ain (map 2700) opens the window through "Use Shop", on the anvil tab. Needed: a champion weapon or armour (4900,
8828), the materials the window lists, and gold.

- [ ] Drop the weapon into Carve Runes: the three odds, the gold and the materials show. Carve and confirm: gold and
      materials are gone. A success opens a box naming the rune and its level, and the weapon's info lists its runes,
      with the newest one marked, and "This weapon belongs to you."
- [ ] A failed attempt says the materials have been consumed and the runes stay as they were
- [ ] An attempt can also damage the weapon: its info says so, its runes do nothing while worn, and the client refuses
      to carve it. Double-click a Rune Repair Anvil (5811), then click the weapon: it can be carved again
- [ ] Double-click a premium rune scroll (5813, 9460 or 9461): the same window opens with the scroll beside the costs, a
      failed attempt never damages the weapon, and sometimes the materials are kept while the scroll is spent
- [ ] A rune solvent (9771) takes the newest rune level away, once until the next successful carving
- [ ] Remove Rune with a Rune Removal Hammer (5812) in the bag: "Rune removed." and every rune is gone
- [ ] Wear the weapon: a rune that raises the attack raises it in the character window, and taking the weapon off takes
      it back
- [ ] The third carving usually gives a power, a rune with a chance to trigger. Hit a monster that can be debuffed until
      the power triggers: the hit is stronger than the others and the power's icon shows on the monster
- [ ] Do the same with an armour power such as the Power of Healing: it triggers while monsters hit you and
      "You are under the effect of" the power appears

### Shell upgrade

The Shell Master in NosVille (1, 88/67) opens the window through "Use Shop", on the shell upgrade tab. Needed: a champion
weapon or armour (4447, 8828) with an identified shell on it, the powder and stabiliser the window lists, and gold.

- [ ] Drop the weapon into the window: its options fill the Before list and the costs and three odds show. Gear that is
      not champion gear is refused
- [ ] Upgrade and confirm: gold and powder are gone. A success opens a box with the new level and the raised option,
      and the After list shows it with a +, its gain in brackets, and [ ] around it as the one raised last
- [ ] A failure keeps the options. From +2 on, a major failure takes the last raise back and lowers the level
- [ ] Double-click a Shell Upgrade Protection Scroll (13448): the same window opens anywhere, says "Protection scroll
      active", and a major failure keeps the level. The powerful scroll (13589) also raises the success rate and the
      divine one (13590) makes it 100%. The scroll is spent, not the gear
- [ ] Double-click a Shell Upgrade Solvent (13447), then click the weapon: it asks before lowering the option raised
      last, and does it once until the next successful upgrade
- [ ] Do the same with a Shell Upgrade Purifier (13449): every raise is gone and the options are as they were
- [ ] Wear the weapon: a raised option counts for its new value
- [ ] Double-click a Golden Shell Engraving Pen (`$CreateItem 13799`): the engraving window opens. Drop the champion
      weapon into it and confirm: one pen is gone, "The shell engraving is complete." appears, the same options have
      new values, and the shell's level and raises are kept
- [ ] Gear that is not champion gear, gear bound to someone else, and gear whose shell was put on before this
      feature existed (its shell level is not known) are refused and the pen stays

### Specialist wings

- [ ] Without transforming, use Angel Wings (`$CreateItem 1685`): "You must first transform
      into the specialist whose wings you want to change." appears and the item stays
- [ ] Transform with a +0 specialist and use them: "You can only change the specialist's
      wings when the specialist card has been upgraded to +1 or above." and the item stays
- [ ] Transform with a +1 or higher specialist and use them: the client asks "Would you like
      to change the wings of the current specialist?"; Cancel keeps the item
- [ ] Confirm: the character gets angel wings, "Your specialist wings have been changed."
      appears and the item is gone
- [ ] Use Angel Wings again on that specialist: "Angel Wings are already being used." appears without a question and
      the item stays; Devil Wings (1686) say the same of themselves
- [ ] Untransform and transform again, and relog: the wings stay
- [ ] A second player who walks into the map, or logs in next to you, sees your specialist,
      its upgrade glow, its wings and your fairy
- [ ] Transformed with Titan Wings (`$CreateItem 5372`): the Titan Wings buff icon appears
      and max MP rises by 200; change to Archangel Wings (`5431`) and the icon swaps to
      Archangel Wings; untransform and the icon goes away

### Specialist skins

The skins are Professional Angler (9194, 9195) for the Angler card (4562, 8429), Masterchef (9227, 9228)
for the Chef card (4575, 8438) and Pet Trainer Premium (9473, 9886) for the Pet Trainer card (8569, 8580).
They need a parser run on this build: before it, the skins have no effect value and none of this happens.

- [ ] Wear the Chef card (`$CreateItem 4575`) untransformed and double-click the Masterchef Skin
      (`$CreateItem 9227`): the skin is gone from the bag and no question or message appears
- [ ] Transform: the character turns into the masterchef, not the chef. A second player next to you,
      and one who walks into the map afterwards, sees the masterchef too
- [ ] Put skills on the quick bar before using the skin while transformed: the bar keeps them, and the
      character's look changes at once without untransforming
- [ ] Untransform, relog and transform again: still the masterchef. Ride a mount while transformed and
      get off: the masterchef comes back
- [ ] Use a second Masterchef Skin on the same card: "You're already wearing the same skin." and the skin
      stays in the bag
- [ ] With the Angler card worn, use the Masterchef Skin: "This skin is not compatible with the equipped
      specialist card." and the skin stays. With no card worn: "No Specialist Card equipped."
- [ ] Do the same with the Professional Angler Skin on the Angler card and the Pet Trainer Premium Skin on
      the Pet Trainer card
- [ ] Put the skinned card in a card holder (287) and take it out again: it transforms into the chef, not
      the masterchef

### Costume fusion

The first window slot keeps its effects and the second lends its look. No message is sent on
success.

- [ ] `$CreateItem 189` (Smart Men's Suit, permanent) and another permanent suit, wear and
      take off each so both are bound, `$CreateItem 5874` (Costume Fusion) and have a million
      gold. Double-click the Costume Fusion item: the fusion window opens and the item stays
- [ ] Put the first suit in the effects slot and the second in the design slot and confirm:
      the second suit is gone, the first keeps its own name and effects, one Costume Fusion
      item and 1,000,000 gold are spent. The item window of the fused suit then names the look it
      took, followed by "Appearance changed"
- [ ] Wear the fused suit: the character shows the second suit's look, to you and to a second
      player who walks into the map, and still after a relog
- [ ] Try to fuse the fused suit again: "You cannot use an item whose appearance has been
      changed." appears and nothing is spent
- [ ] Try a 30-day costume: "Both materials must be permanent."; an unbound costume: "Both
      materials must be bound (not tradeable) to change the appearance."
- [ ] Hold both Costume Fusion items (5874 and 9112): the one double-clicked to open the window is spent, the other stays
- [ ] With less than a million gold, or without the Costume Fusion item, the fusion is refused
      and nothing is spent
- [ ] A hat and a suit, or a men's and a unisex costume, cannot be fused: nothing is spent and the
      window can be used again straight away

### Tattoos

The tattooist's shop type is 83 in `shoptype.dat` (services 80, 83 and 84). No packet capture
places Churisgo on a map, so give a nearby NPC's `Shop` row shop type 83 (stack stopped) to
reach the window. The window is `wopen 81` and answers with `up_gr 81`.

- [ ] Talk to the shop-type-83 NPC and open the tattoo tab: the tattoo window opens
- [ ] `$CreateItem 5790` (Bear Loa Tattoo Pattern), place it in the window and confirm: "Applied
      the ... tattoo." names one of the eight bear tattoos, the pattern is used up, and the skill
      window lists the tattoo
- [ ] Relog: the tattoo is still listed
- [ ] With a bear tattoo, a second Bear Loa pattern is refused with "You already have a tattoo
      of this type." and kept
- [ ] With a bear and a lion tattoo, an Eagle Loa pattern (5793) is refused with "You cannot add
      another tattoo." and kept
- [ ] An NPC whose shop type does not list service 83 never opens the window
- [ ] Cast a skill, then confirm a Bear Loa pattern in the window before the skill is ready again:
      the client's "can't be tattooed while using a skill" line shows, and the pattern, gold and
      materials are kept; once every skill is ready the same pattern is inked
- [ ] Not verifiable yet: what applying a tattoo costs besides the pattern, and whether it can fail

Upgrading and removing use the shop's third tab (`n_run 12 82`, `wopen 82`). Open the skill window
on its Tattoo tab first, then drag the tattoo from it into the window.

- [ ] With a +0 tattoo placed, the window reads Success 80%, Major failure 0%, Failure 20%, 30,000
      Gold and 17/7/6 pieces; at +5 it reads 10/35/55%, 540,000 Gold and six materials
- [ ] Tattoo Upgrade with the gold and materials: a success shows "Upgraded the ... tattoo! +1" and
      the skill window names the tattoo "+1"; gold and materials go down by the window's amounts
- [ ] A major failure shows "Major failure! Level has been reduced by 1." and the "+N" drops by one;
      a plain failure shows "Tattooing failed." and keeps the level; both still spend the cost
- [ ] Relog: the level is kept
- [ ] Without the gold or a material: the matching "not enough" line shows and nothing is spent
- [ ] With a skill still cooling down, upgrade shows "You can't upgrade your tattoo while you're
      using a skill." and removal "You will be able to remove the tattoo when all your skills are off
      cooldown."; nothing is spent
- [ ] Tattoo Removal with a Tattoo Remover (5799) in the Main pocket: "Removed the ... tattoo.", the
      skill window shows the slot empty and one remover is used up

Re-run the parser first: the Tattoo Safeguard Scroll (5815, 9466) gets its effect from it.

- [ ] Double-click a Tattoo Safeguard Scroll: the protected upgrade window (`wopen 85`) opens; drag a
      tattoo into it from the skill window's Tattoo tab
- [ ] Upgrade there: the gold and materials go down as in the tattooist's window and one scroll is
      used up on every attempt
- [ ] A major failure there shows "Major failure! However the Tattoo Safeguard Scroll prevented the
      level from dropping." and the "+N" stays
- [ ] With the window open and the last scroll gone (dropped), upgrading shows "You don't have any
      Tattoo Safeguard Scrolls." and nothing is spent
- [ ] Cast a +0 tattoo, upgrade it and cast it again: the card on the buff bar is the one of the new level, and its
      tooltip shows higher values
- [ ] Transform into a specialist: the skill window still lists the tattoos and they can be cast

The loa switch items (9578-9580, 9583-9585) get their effects from the parser too.

- [ ] With a +N bear tattoo, use a Loa Switch Crystal (9578), pick the tattoo, choose the lion loa
      and confirm: "Switched to the ... tattoo." names a lion tattoo, the skill window lists it at
      +N in place of the bear one, and the crystal is used up
- [ ] A Tattoo Switch Scroll (9579) offers the eight tattoos of the same loa; picking one swaps to
      it at the same level
- [ ] A Random Tattoo Switch Scroll (9580) swaps straight away to another tattoo of the same loa,
      never the one worn
- [ ] The crystal is refused with "You already have a tattoo of this type." when the chosen loa is
      already worn in the other slot
- [ ] While transformed, the items are refused with the client's transformation line; with a skill
      still cooling down, "Your skills need to be off cooldown before you can switch your loa or
      tattoo." shows and nothing is used

### Bonus items running out

- [ ] Set a NosMerchant Medal's `DateEnd` in `StaticBonus` to two hours and two minutes from now and log in: two
      minutes later a red line names the medal and "2 hour(s)" left, and an hour after that "1 hour(s)"

### Bonuses that ran out while away

- [ ] Give a character a family experience booster, set its `DateEnd` in `StaticBonus` to the past while logged out, log
      in and use another booster at once: the new one runs for its full time, counted from now
- [ ] Log in the same way with an ended medal: its expiry line shows on arrival, not up to a minute later

### Medals of Honour

- [ ] `$CreateItem 5899` and use it, confirming the client's "Use the item." box: a green
      "Reputation increased: +200" line appears in chat, the reputation window shows 200 more,
      and the medal is gone
- [ ] The Legendary Medal of Honour (`$CreateItem 5892`) adds 30 000
- [ ] A Specialist Card Holder (`$CreateItem 287`) does not grant reputation

### Bag sizes and the raid inventory ticket

Re-run the parser first: the 30 days of the ticket come from it.

- [ ] Open the bag: Equip and Main have 48 open slots, Etc has 84. A knapsack or medal adds the same number to all three
- [ ] Open the raid inventory with the icon beside "Find Item" and scroll down: 49 slots are open, the last two rows are dark
- [ ] `$CreateItem 13756` and use it: the client asks "Use the item.", then green chat says the effect is active and the
      ticket is gone. Scroll the raid inventory: all 63 slots are open, and still are after a relog
- [ ] `$CreateItem 1127 5` (Mother Cuby's seal) and `$CreateItem 9837 2` (a raid box): both land in the raid inventory, not in Main
- [ ] Drag the box to an empty slot of the raid inventory and onto the seal: it moves, then they trade places
- [ ] Drag each to the Main bag and back: it moves both ways. A potion can't be dragged into the raid inventory
- [ ] Double-click the seal and the box where they are: the seal opens the raid team, and the boxes ask how many to open before they give their prizes
- [ ] Use a second ticket (13756 or the permanent 13757) while one is active: it is refused and stays in the bag

### Experience medals

Re-run the parser first: the medals' durations and bonuses come from it.

- [ ] `$CreateItem 1115` and use the Medal of Erenia: "Medal of Erenia effect activated." shows,
      the medal is gone, and the Equip, Main and Miscellaneous tabs each gain 8 slots
- [ ] The Adventurer's Medal (1116) gains 4 slots per tab; it is refused with "You cannot use the
      Medal of Erenia and the Adventurer's Medal together." while the Medal of Erenia runs, and
      both are refused with "You cannot use it together with the Adventurer's Knapsack." while a
      knapsack runs (and the knapsack while a medal runs)
- [ ] Using a medal that is already running asks "You are already using this medal. Do you want
      to extend it?"; Yes adds its days and uses it up
- [ ] With Mimi's Medal (1187), a kill gives 30% more combat and job experience and 20% more gold
      and reputation than without it
- [ ] When a medal ends, its expiry message shows and the extra slots go away
- [ ] The Medal of Friendship (1149) and Mimi's Medal (1187) say in green chat that their effect is
      active, add no slots, and are used up; the Medal of Friendship's kill gives 5% more combat and
      job experience than without it
- [ ] Log out and back in with a medal running: the extra slots are still there and the bonus still
      applies until its end date
- [ ] Not verifiable yet: the Medal of Friendship's "+5% to party members' points". The text names
      no points, and no trace shows a party with the medal running
- [ ] Not verifiable yet: whether the "effect persists" lines for the Medal of Erenia and the
      Adventurer's Medal are sent at login, and with which packet. No trace logs in a character with
      a medal running
- [ ] Not verifiable yet: the expiry text of the Medal of Friendship and Mimi's Medal, which use the
      generic one; no trace shows either running out
- [ ] Not verifiable yet: whether the Medal of Erenia and the Adventurer's Medal stack as their
      descriptions say or are refused as the client's own line says. NosCore refuses them

### Tart Hapendam's Martial Arts

Re-run the parser first: it marks card 684 as the one the server gives on its own.

- [ ] Enter the world with a character at level 85 or below with no heroic level: about as the map loads, the
      Tart Hapendam's Martial Arts icon appears top left with 50 minutes on it
- [ ] Kill a monster with it: the experience and the job experience in `lev` are twice what the
      same kill gives without the buff
- [ ] Die: the icon goes away. Revive in place or at the save point: it comes back
- [ ] Wait the 50 minutes out: the icon goes and comes straight back
- [ ] Level from 85 to 86: the icon goes away and does not come back on the next login
- [ ] A character at level 86 or above, or with a heroic level, never gets it; a level 85
      character with heroic level 1 does not get it either

### Heroic martial arts

Re-run the parser first: it marks card 1424 and the last champion level that still gets it.

- [ ] Enter the world with a champion level between 1 and 79: card 1424 appears top left instead of
      Tart Hapendam's Martial Arts, and champion experience per kill grows by 75%
- [ ] Reach champion level 80: the icon goes away and does not come back on the next login

### Growth Shield

- [ ] Cast Growth Shield (skill 896, re-run the parser first): the character keeps the shield raised until it walks,
      for everybody on the map

### Miniatures

- [ ] Cast Creation (skill 887): four miniatures appear around the caster, look for enemies by
      themselves, walk up to them and strike them
- [ ] Select one: it is level 40 whatever the caster's level, and hits as hard for a level 60 caster as for a
      level 90 one. About one blow in ten misses
- [ ] Leave them alone: each loses 5 HP a second and falls 50 seconds after it appeared

### Buff potions

- [ ] `$CreateItem 1246 3` and double-click the Attack Potion in the Main tab: the stack drops
      to 2 and the Attack Potion buff icon appears top left for 10 minutes
- [ ] The Defence, Energy and Experience potions (1247, 1248, 1249) show their own buff icon
- [ ] Dead, the potion stays in the inventory

### Ancelloan's Blessing

- [ ] `$CreateItem 1286 2` and double-click it in the Main tab: the stack drops to 1, the
      "effect activated" message appears and the blessing icon shows in the static buff bar
      with an hour left
- [ ] Use the second one while blessed: "Cannot be used twice." shows and it stays in the inventory
- [ ] Kill a monster while blessed: the experience gained is double that of an unblessed kill
- [ ] Die and revive: the blessing icon is still there
- [ ] Note the time left, go back to the character selection and come back a few minutes later:
      the icon is there again with the time it had when you left, not less
- [ ] After an hour the icon disappears and kills give normal experience again

### Guardian Angel's Blessing

- [ ] With a pet in the team, `$CreateItem 1285 2` and double-click it in the Main tab: the stack
      drops to 1, the "effect activated" message appears and the Guardian Angel's Blessing icon
      shows in the static buff bar with an hour left
- [ ] Use the second one while blessed: "Cannot be used twice." shows and it stays in the inventory
- [ ] Kill a monster while blessed: the pet's experience bar gains double what an unblessed kill
      gives it, while your own experience is unchanged
- [ ] Use Ancelloan's Blessing (1286) as well: the pet now gains four times the unblessed amount
- [ ] Note the time left, go back to the character selection and come back: the icon is there
      again with the time it had, and the pet still gains double
- [ ] The event copy (1499) and Rudolph's Blessing (5210) give the same icon and the same double
      experience, and each is refused while any of the three is active
- [ ] Not verifiable yet: the NosMate's movement speed +2 the item text also lists; it is not
      implemented

### Fairy Booster

- [ ] Wearing a fairy, `$CreateItem 1296` and double-click it in the Main tab: it is used up,
      the "effect activated" message appears and the booster shows in the static buff bar with an
      hour left
- [ ] Use a second one while boosted: "Cannot be used twice." shows and it stays in the inventory
- [ ] Hit a monster with a skill of the fairy's element: the damage is higher than unboosted
- [ ] Log out and back in while boosted: the icon is back with the time left and the damage is
      still the boosted one
- [ ] After an hour the icon disappears and the damage goes back to normal

### Speed Booster

- [ ] On foot, `$CreateItem 5119` and double-click it in the Main tab: nothing happens and it
      stays in the inventory
- [ ] Ride a Magic Scooter (1906, from the mount inventory) and use the booster: it is used up,
      the boost effect plays, a buff icon appears and the scooter runs faster (speed 22 against 20)
- [ ] Use a second one while boosted: "Cannot be used twice." shows and it stays in the inventory
- [ ] After 3 seconds the icon goes and the scooter is back to its own speed
- [ ] The Magic Speed Booster (4340, 4341 and 4342, in the Equipment tab) does the same and stays in the
      inventory: use it as often as you like once the icon is gone. From its first use it can no longer be
      traded, and 1, 3 or 7 days later it disappears. On foot it says so and its time does not start
- [ ] Dismount while boosted and ride again: the icon is gone and the speed is the scooter's own
- [ ] On a White Unicorn (5319) the booster is used up and the character lands on a random
      walkable cell of the map with the teleport effect
- [ ] On a 'Doni Darkslide' Skateboard (5236) with HP and MP down, the booster restores level × 15
      of each (450 at level 30) with the heal number over the character
- [ ] On Nossi the Dragon (5196) while under a level 4 or lower debuff, the booster removes it;
      a higher level debuff stays
- [ ] On a Horned Sweeper (5152), walk a few cells in the open and use the booster: the rider
      jumps 5 cells further the way it was walking
- [ ] Do the same facing a fence a couple of cells away: the rider stops in front of the fence
- [ ] On a 12th Anniversary Speedy Alpaca (5807) with HP and MP down, the booster restores level × 10
      HP (300 at level 30) with the heal number over the character, and the MP bar stays where it was
- [ ] On a Rodeo Bull (9220) the booster shows two icons, the boost for 8 seconds and Red Flag for 5;
      a second player who selects the rider sees both
- [ ] The same with the mount's own buff on a 14th Anniversary Boxer Kangaroo (9276, Dukes Up!), a
      Royal Rabbit Carriage (9589, Magic Eggshell), a Steam Motorbike (13415, Steam Boost, together
      with the 5 cell jump) and Chi Tu (13752, Divine Gallop)
- [ ] On a Turtlecopter (9149) the boost lasts 9 seconds; when its icon goes the Dizzy icon appears
      and the rider can neither move nor attack for a second, then rides on at the mount's own speed
- [ ] Get off the Turtlecopter while boosted: the boost icon goes and no Dizzy follows
- [ ] On a boosted Turtlecopter next to a monster that hits in melee or from range, about nine hits
      in ten miss; once the boost is over they land as before
- [ ] On a Power Loader (1618) the booster is used up and the loader rides slower for 10 seconds
      (speed 19 against 23), and a level 4 or lower debuff is removed
- [ ] On the Power Loader the Stealth Field icon turns into Strobe Shield when the booster is used;
      15 seconds later Stealth Field is back. Dismount while Strobe Shield is on: both icons are
      gone and Stealth Field does not come back. `/mnt/project-files/strobe-shield/run.sh` sets this up

### Fireworks and event toys

- [ ] `$CreateItem 1983` (Single Fireworks) and double-click it: one is used up and the firework
      goes off over the character for everyone on the map, with its sound
- [ ] An Airwaves gum (1332) shows the chewing emote over the character and is used up

### Potions that only give or take a card

- [ ] Use a Relic of the Great Orc Heroes (2409), a Fairy Attack Potion (13795) and a Raid Attack Potion (13796):
      each is used up and its icon shows, five minutes for the relic and ten for the potions
- [ ] `$Buff 963`, then an Anti-Venom Potion (9555): the icon goes. The same with 971 and an Anti-Cold Potion (9556)
- [ ] `$Buff 965`, then Zombie Dragon Energy (9558): the fog goes and its user is stunned for eight seconds

### Blessings that last an hour

- [ ] Use a Soulstone Blessing (1362): its icon shows for an hour and a second one says "Cannot be used twice."
      Transformed, a kill gives the specialist half as much experience again; job experience stays the same
- [ ] A Fairy Experience Potion (5370) doubles the worn fairy's experience, a Master Angler's Scroll (9782) shows its icon

### Experience cards

- [ ] At champion level 60 a Champion XP Card (13886) moves the champion bar by 10,000,000 and says so; below 60 it says the
      champion level is too low and stays in the bag. 13887, 13888 and 13889 need 70, 80 and 90
- [ ] With a fairy worn a Fairy Experience Card (13593) gives it 1,000 experience and the chat says
      "Fairy EXP: +1000" in yellow; without one it says there is no fairy with you.
      A fairy at its highest level keeps the card, as does a Steam Drone Fairy Experience Card (13594) on any other fairy
- [ ] Right-click a fairy: its window says how many monsters its next level takes, less after each kill, and at the highest
      level that it is reached. One that was never worn says it can be traded until it is put on

### Steam Drones

- [ ] A Steam Drone (8672 to 8675) worn on a map of Act 9 or 10 gains fairy experience from monsters within 15 levels and rises
      from 80% up to 110%; on any other map, the Land of Life included, it gains none
- [ ] A Steam Drone Fairy Experience Card (13594) gives it 150, a Fairy Experience Card (13593) 1,000
- [ ] Put in a Fairy Bead (4194) and taken out, it is back at 80%

### Arena of Talents items

- [ ] On an ordinary map, a Recovery Potion (5935), a Team Arena Snack (2802) and an Attack Potion (5936) say "That cannot
      be used here." and stay in the bag
- [ ] In an Arena of Talents match each works and the Attack Potion's icon shows for a minute

### Cuarry Bank Debit Card, Cellon Eraser and family experience

- [ ] A Debit Card (2539) opens the bank with deposits and withdrawals and is used up; in a time-space it is kept
- [ ] Drop a Cellon Eraser (9581) on a ring with cellon options: they are gone and the eraser is used up; on a ring
      without options "This item has no options." shows and the eraser stays
- [ ] A 1000000 FXP item (13869) adds that much to the family; without a family it stays in the bag
- [ ] Use one, stop the channel by force right after and come back: the item stays gone and the family keeps the experience
- [ ] Drop a Partner Skill Upgrade Ticket (13255) on a learned skill in the partner window and confirm: it goes up one rank

### Ice Flower Oil

- [ ] `$CreateItem 5929` (Ice Flower Oil) and double-click it: one is used up, "effect activated"
      shows and a buff icon with 10 minutes appears
- [ ] Use another one: the time left goes up by 10 minutes, and never past two hours
- [ ] A Heat Resistance Potion (5930) gives the same ten minutes of the same buff
- [ ] Strong Ice Flower Oil (5916) fills the buff to two hours; at two hours a further oil is kept, with
      "This item can no longer be used as the maximum duration has been reached."
- [ ] With the character window (`p`) open, use an oil: the defences shown there stay as they were
- [ ] Hit a monster with the oil on and off: the damage is about 5% higher with it

### Heat of the Burning Sword

- [ ] `$Teleport 205 <x> <y>` (Kertos' Jaws, Act 5.2) without heat resistance: the "Heat of the
      Burning Sword" icon appears in the static buff bar
- [ ] Stand still for a few seconds: HP drops by 8 % of the maximum every 2 seconds and stops
      at 1 HP
- [ ] Each drop floats over the character as a red number, for a second player on the map too
- [ ] Use an Ice Flower Oil there: the heat icon goes, the oil's icon shows and HP stops dropping
- [ ] Let the oil run out on the map: the heat comes back
- [ ] Walk or teleport to a map outside Act 5.2: the heat icon goes

### Magic Lamp

- [ ] Wearing any equipment, use a Magic Lamp (`$CreateItem 5105`): the client's own "remove
      your equipment" message appears and the lamp stays
- [ ] Naked, use it: the client asks whether to use the Magic Lamp to change your gender;
      Cancel keeps the lamp
- [ ] Confirm: the character's gender changes on screen, the gender-changed message appears and
      the lamp is gone
- [ ] After the change the portrait at the top left shows the new gender too, the same as after
      `$ChangeGender`; other players see the new look
- [ ] Mounted, the lamp does nothing

### Wings of Friendship

Needs two characters who are friends, both online on the same channel.

- [ ] In the messenger (N), open the "User list" tab, pick a player on the same map and press Group: you are
      told they have been invited, and they get your party invitation
- [ ] Open the friend list and choose to travel to the friend while holding Wings of Friendship
      (`$CreateItem 2160`): a five-second bar runs, then you appear next to the friend and one
      wing is gone
- [ ] Without the wings: the client's line saying you have no Wings of Friendship appears in chat
- [ ] With the friend logged out: the friend-offline message appears and the wings stay
- [ ] With the friend on another channel, still listed as online: "You cannot go to your friend because you are in
      different places." appears and the wings stay. The Miniland button beside them says "Your friend's
      Miniland is not accessible."
- [ ] Inside an instance (miniland, raid, time-space) yourself, or with the friend inside one: the client says that you
      can only move on a general field, or that your friend is not on one, and the wings stay
- [ ] At champion level 9, with the friend in Moritius (`$Teleport 2628 60 110`): "You must be champion level 10 or above
      to enter this region." appears, you stay, and the wings stay
- [ ] Walk, or cast a skill, during the bar: the bar stops, you stay, and the wings stay
- [ ] With the friend in Glacernon and of the other faction: "That cannot be used here." appears,
      you stay, and the wings stay
- [ ] With the friend in Glacernon and of your own faction: you appear next to them

### Marriage

Needs two characters who are friends, both online on the same channel.

- [ ] Select the friend and use Cupid's Arrow (`$CreateItem 1981`): a question asks whether to
      propose to them, and the arrow stays until you confirm
- [ ] Confirm: the arrow is used, you are told you proposed, and the friend gets a dialog asking
      whether to accept
- [ ] The friend accepts: everyone on the channel sees that the two of you are married, and the
      friend list of both shows the other as spouse
- [ ] The proposer logs out or changes channel before the friend answers: Accept tells the friend that the
      proposal cannot be accepted, and nobody is married
- [ ] The friend declines instead: everyone on the channel sees the proposal was declined, and
      nobody is married
- [ ] Propose to someone who is not a friend, or while already married: the matching client
      message appears and the arrow stays
- [ ] Delete the spouse from the friend list: the client's "cannot delete your spouse" message
      appears and the spouse stays
- [ ] Use the separation letter (`$CreateItem 1982`) and confirm: you are told you separated,
      the letter is used, and the spouse is gone from both friend lists
- [ ] Spouses group up: both get the Wedding icon in the static buff bar, and its tooltip reads
      "Increases experience points earned by 5%"
- [ ] Press the travel icon beside your spouse in the friend list without any Wings of Friendship: the bar runs and you
      appear next to them. With wings in the bag, none is used
- [ ] For as long as they are grouped, both play the couple effect every five seconds, and every
      player on the map sees it; it stops when the group ends
- [ ] A third player in the same group gets no icon
- [ ] One spouse leaves the group, or the group breaks up: both icons go away
- [ ] Use the separation letter while both are in one group: both icons go away
- [ ] Separate while grouped: both icons go away
- [ ] With the icon, a kill gives 5% more level and job experience than the same kill without it
- [ ] Die with the icon: it is still there after reviving

### NPC teleporters

Run the parser's teleporter import first (the full import does it), then stand next to each kind
of teleporter NPC with at least 10 000 gold. A database imported before teleporters recorded their
menu needs the import run again: until then those destinations take nobody anywhere.

- [ ] NosVille, Western Krem and Port Alveus Square teleporters: every option is labelled "(Free)",
      takes no gold, and lands in the town the menu names
- [ ] Act V teleporters (Mortaz Desert Port and the other two Act V camps): every option is
      labelled "(Free)" and takes no gold
- [ ] Port Alveus butler, "Go to Wedding Gazebo. (500 Gold)": 500 gold and the gazebo
- [ ] The Water Grotto guide, the ferry to the Forgotten Archipelago and the ship back from
      the Mortaz Desert Port are free and land on their map
- [ ] Run the parser's teleporter import first. The guide to Tart Hapendam takes you there for
      free, and the guide there takes you back for free, each landing on its map
- [ ] Below the fare: the client's not-enough-gold message in yellow, the gold stays and
      nobody moves
- [ ] After re-running the import on an existing database, every teleporter above still works

### NPC auras

Run the parser's map NPC import first: an NPC's aura now comes from its `monster.dat` entry.

- [ ] Stand next to a Teleportation Tower (NosVille, vnum 955): its aura plays every few
      seconds while you watch, and keeps playing for a player who arrives later
- [ ] A Holy Altar (vnum 867) and an Easter Sack (vnum 985) play their own aura the same way
- [ ] An ordinary NPC such as a NosVille guard plays nothing

### Changing map

Two clients, A and B.

- [ ] A walks through a portal onto B's map: B sees A appear once, and A sees the new map's
      monsters, NPCs, items and B
- [ ] A, while a monster is hitting them, uses a return item: A arrives with the HP the last
      hit left, and the players on the old map see A disappear
- [ ] A steps on a portal and uses a return item in the same instant: A ends up on one map,
      can keep walking, and the server log shows no map-change warning
- [ ] A leaves a map as its last player while B walks onto it: half a minute later the
      monsters there still move for B
- [ ] With a title equipped and a size changed by `$Size`, take a portal: your own title and size
      are still shown above your head on the new map, and a packet logger shows `titinfo`,
      `char_sc` and `gidx` naming you between your `cond` and the `c_map` that enters the map
- [ ] In your miniland and in a friend's: the portal by the left edge is drawn, and walking onto it
      puts you back where you were before entering
- [ ] B visits A's open miniland while A stands elsewhere on the channel: A's client is sent the new visit
      counts (`mlvisit`: in all, today)
- [ ] A opens their miniland, B visits, A closes it: B is sent back to their own map and A's
      miniland keeps working on the next visit
- [ ] A locks the miniland at the moment B enters it: B may see it for an instant, then is back on their own
      map, told that the owner closed the Miniland, and is not left inside
- [ ] Lock your miniland, take away an object that stands in it, log out and in again and walk
      in: the object is not standing there, and it is still in the miniland inventory
- [ ] Visit a miniland whose introduction has spaces in it: the line across the screen on
      entering reads with its spaces, as the introduction in the corner does
- [ ] Place an object in your miniland and, while you are still logged in, restart the world
      server: after logging back in the object stands where you put it. A gift box a visitor earned
      on one of your minigames before the restart is still in its Yield window

### Map type

Needs a database the parser has filled since the map type was added.

- [ ] Stand in your miniland while a GM runs `$Event InstantCombat`: no invitation icon or
      question appears; on an ordinary map the same command shows the invitation
- [ ] Open the Instant Combat invitation on an ordinary map, then walk into your miniland: the
      invitation window closes
- [ ] The same two checks in the individual arena (2006) and in the Land of Death

### Miniland signposts

Two clients, A and B, in NosVille. A has a Small or Large Signpost (1084, 1085).

- [ ] A uses the signpost: a sign stands where A stood, labelled "A's [Miniland]", and one
      signpost is gone from A's bag; B sees the same sign
- [ ] B clicks the sign: B arrives in A's Miniland, with A's introduction across the screen
- [ ] A uses a second signpost while the first is up: "You've already set up a signpost. Time
      remaining: N seconds" in the centre, with N counting down between tries, and the item stays
- [ ] A uses a signpost outside NosVille: "Signposts can only be set up in NosVille." and the item
      stays
- [ ] A locks the Miniland, B clicks the sign: "The Miniland is locked." and B stays in NosVille;
      set to private, a B who is not A's friend gets "The Miniland is private."
- [ ] With ten visitors in A's open Miniland, B clicks the sign: "The Miniland is full and you cannot enter it."
      and B stays in NosVille; once a visitor leaves, B gets in
- [ ] A installs a Farmhouse (3001) or a Tree House (3239): the Miniland now lets twenty-five visitors in. Removed,
      it is back to ten. With a Tree House and no warehouse, the pet basket opens a warehouse without slots
- [ ] B leaves NosVille half an hour after the sign went up and comes back: the sign's bar is about
      half full
- [ ] An hour after it went up the sign falls and disappears, and A can put up another
- [ ] A logs out: the sign disappears for B

### Houses and terrace items

One client in its locked Miniland with a Residence (3000), a Tiny Warehouse (3104), a Pink Carpet (3070) and a
Christmas Tree (3113), nothing installed.

- [ ] Place the carpet on the terrace: "You must build a house first." and it stays in the bag, also once the warehouse
      stands. The tree goes into the garden without a house
- [ ] Install the Residence and place the carpet again: it lies in front of the door
- [ ] The Residence stands against the back of the terrace: in install mode the free cells start right at its door

### Installed miniland objects stay in the bag

One client with a minigame object installed in its Miniland, and an NPC shop
nearby.

- [ ] Drag the installed object onto the NPC shop: nothing is sold and the gold does not change
- [ ] Try to drop it, list it on the NosBazaar, put it in a private shop, deposit it in the family
      warehouse and delete it: each time the object stays in the bag and in the Miniland
- [ ] Take the object down in the Miniland: it can now be sold to the shop
- [ ] Sell a piece of worn equipment by any means the client allows: the shop refuses it while it is
      worn

### Respawn point

- [ ] Talk to a village NPC whose dialog has "Set Respawn Point" and press it: a question asks
      whether to make this village your place of revival, in the account's language
- [ ] Cancel it: nothing is saved and no message appears
- [ ] Confirm it: the client's own "This village is the designated place of revival." appears,
      and after logging out the `Respawn` row for that map's group holds the town's place: (80, 116) in NosVille,
      (9, 92) in Western Krem, (13, 110) in Port Alveus, (88, 61) in the Mortaz Desert Port, (150, 73) in Akamur Camp
      and (56, 166) on map 189. In any other village it holds the NPC's cell
- [ ] Set it at NosVille's Time Circle (50, 65), die and choose to revive in the village: you wake up
      within five cells of (80, 116), not beside the Time Circle
- [ ] Set it at Titus Trip in Western Krem and die there ten times: you wake up on different open cells around
      (9, 92) and can walk off, never inside the house behind him
- [ ] After a re-parse, take a Time Circle's free trip to the same town five times: you land on a different cell
      around the town's place each time
- [ ] Do the same at Captain Enrico in Dragonveil (2700), then die on Eastern Skytrail (2701) and in the Land of Life:
      you come back at the captain, while a death in Act 1 still leads to your Act 1 place
- [ ] Die and close the client without answering, then log in again: you stand at your place of
      revival with 1 HP and 1 MP, and no revival question is asked
- [ ] Above level 20, die with 15 Seeds of Power: the dialog asks for 10, and confirming shows
      "You have used 10x Seed of Power.", you get up where you fell, and the Etc pocket shows 5
      seeds straight away
- [ ] With 9 seeds, confirming says you don't have enough and sends you to the save point

### Dignity items

The maximum comes from the parser, so re-run it on an existing database first.

- [ ] Die a few times so dignity drops below 0 (from level 10, each death costs the character's
      level, at most 50)
- [ ] `$CreateItem 2156` and use it: the reputation window shows dignity 100 higher, a
      "Dignity increased: +100" line appears in chat (in the same colour as a loss), a message pops up in
      the middle of the screen, the character glows and the item is gone
- [ ] Set dignity to -1000 and give up a time-space: "Dignity is at minimum." shows in red in the chat and
      dignity stays
- [ ] `$CreateItem 2168` and use it: dignity lands on 100, and the chat line names only the
      points actually added
- [ ] Use another one at 100: the chat says dignity is at maximum, and the item is used up all the same
- [ ] Use an Attack Potion (1246): the character glows as the potion is drunk
- [ ] Relog — the restored dignity is still there

### Dignity lost on death

- [ ] At level 8, die to a monster outside an arena or Glacernon: no dignity line appears in chat
      and the reputation window shows the same dignity as before
- [ ] At level 12, die the same way: the chat says "Dignity reduced: -12" and the reputation
      window shows dignity 12 lower
- [ ] At level 70, die the same way: the chat says "Dignity reduced: -50"
- [ ] At -990 dignity, die at level 70: dignity stops at -1000 and the chat says
      "Dignity reduced: -10"
- [ ] In a time-space with 2 lives, die once and answer the question: you revive in the room and
      dignity does not move;
      die again: the run fails and the chat says "Dignity reduced" by your level, once
- [ ] Drop dignity until the reputation window shows a dignity rank below the first one, then
      change map: the icon beside your name is that dignity rank's icon instead of the reputation
      icon, for you and for a second player watching;
      restore dignity to 100 and change map again: the reputation icon is back

### Dignity regained from kills

- [ ] At level 25 with dignity 50, kill a monster above your level: the reputation window still
      shows 50; kill a second one: it shows 51, and the chat says "Dignity increased: +1"
- [ ] With dignity just below a rank boundary, a second player standing nearby sees the dignity icon
      beside your name change on the kill that crosses it, without either of you changing map
- [ ] At level 20, or against a monster at or below your level, or at dignity 100: kills never move
      dignity
- [ ] On a test server with the default dignity band's maximum set to 80 before startup, start at 79.
      At level 25, kill four higher-level monsters. The second kill raises dignity to 80 and it stays there
- [ ] On a field map, kill monsters below, at and above your level, alone and in a party: the
      reputation in the reputation window never moves

### Reputation moved by a player kill

Two players on a PvP map (or two opposing factions in Glacernon), both above level 20.

- [ ] Kill a level 50 player who has 60 000 reputation: the victim's chat says
      "Reputation reduced: -2500" and its reputation window shows 2 500 less; the killer's chat
      says "Reputation increased: +2500" and its window shows 2 500 more
- [ ] Kill a player who has under 50 000 reputation: the victim's chat says
      "Reputation reduced: -0", nothing moves, and the killer gets no reputation line
- [ ] Die in an arena: no reputation line for either player

### Getting up after a death

Have a pet with a skill of its own (an Otter, 683) and a partner in the team, and wear a specialist card.

- [ ] Fight transformed: both specialist point gauges start pulsing every few seconds with your first
      hits, and stop about fifteen seconds after your last one
- [ ] Fight transformed, then die: the gauges stop pulsing and the specialist points in the character
      window stop going down from the moment you fall
- [ ] Use the Otter's Sushi Party, die, and choose to continue on the spot: the pet and the partner come
      back to stand beside you, the pet skill bar is there with Sushi Party still greyed out and counting
      down, and it is usable again 70 seconds after the cast
- [ ] Die and choose to go back to the save point: the team arrives with you, as on any map change
- [ ] Transform the partner with its specialist card, die and continue on the spot: the partner comes
      back still transformed, its three skills stay on the bar, and Shift+Q makes it cast on a target
- [ ] With the partner transformed, change map: a second player already on the new map sees the
      partner transformed, and its skills still cast

### Dignity restored by quests and time-spaces

Use a character of level 11 or more, and lower dignity first by dying a few times.

- [ ] Create a character: dignity reads 0 and no quest, time-space clear or failed time-space changes it
      up to level 9. The first two quests completed at level 11 each say "Dignity increased: +50"

- [ ] Gain a level from monster kills alone: dignity does not move
- [ ] Complete a quest (one that finishes on its last kill, and one handed in to an NPC):
      dignity rises by 50 and the chat says "Dignity increased: +50". Above 50, it stops at 100 with no line
- [ ] Clear a time-space the character has never cleared, outside any quest: the chat says
      "Dignity increased: +100" (in the same colour as a loss) and the window shows 100 more
- [ ] Clear it again: "Dignity increased: +50"; from 80, the line says +20 and dignity stops at 100
- [ ] Clear the time-space a quest asks for while dignity is low: dignity lands on 100 and no
      "Dignity increased" line appears
- [ ] Relog — the restored dignity is still there

### Compliments

Needs two characters on the same channel. The commending one must be level 31 or higher
(`$SetLevel 31`).

- [ ] Right after logging in, commend the other player from their context menu: a red
      "You can commend someone again in N minute(s)." line appears, with N close to 60
- [ ] At level 30, commend after an hour online: a red "Only players above level 30 can
      commend other players." line appears and nothing changes
- [ ] At level 31 after an hour online: a green "You have commended <name>." line for the
      sender, a green "You have been commended by <name>." line for the other player, and
      the other player's compliment count in their info window goes up by one, on the
      client of everyone on that map and without anybody relogging
- [ ] Commend again the same day, from either character on the same account: a red "You
      can only commend the player once per day and account." line appears
- [ ] In Glacernon (`$Teleport` to an Act 4 map), commend: a red "You cannot commend other
      players in Glacernon." line appears and nothing changes
- [ ] Relog both — the other player's compliment count is still there
- [ ] Keep the sender online for another hour after the relog, then commend again: the
      once-per-day line still appears, so the limit survived the relog

### Teleportation stones

Map 49 has a Teleportation Stone at (21, 56) and another at (113, 54); maps 42, 51, 85,
120 and 121 have more. They need a parser run over a capture that holds their bars.

- [ ] Click the stone at (21, 56) on map 49: no talk opens; a five-second bar runs over the
      character instead
- [ ] Let it run out: the character, and each pet and partner following it, jump to (22, 72)
      and the cells beside it without a map change
- [ ] Walk away or get hit while the bar runs: nobody moves
- [ ] Where the packet.txt gives a Tree Stump on map 49 its other side: with fewer than 8 Blossom Tree Fruits
      (1162) a line names what is missing and no bar runs. With 8 the bar runs and the fruits go on arrival, not
      before. A Kovolt Statue asks for a Hellhound Necklace (331) and leaves it in the bag
- [ ] Click an ordinary NPC: its talk opens as before
- [ ] On Rock Cliff (map 120) click the stone at (11, 101): the bar runs and drops you at (42, 125)
- [ ] On Rock Canyon (map 121) talk to the Chrysos Statue at (6, 119): its own talk answers and you
      stay where you are, rather than a bar that leaves you inside the cliff at (64, 94)

### Picking up and using items

- [ ] Drop an item and pick it up again: it lands in the bag, the ground item disappears for
      everyone on the map, and the "received" message names it once
- [ ] Two characters standing on the same dropped item press pick-up at the same moment: only
      one of them receives it; the other sees it disappear
- [ ] Spam the pick-up key on a stack of gold: the gold counter rises by that stack only once
- [ ] Hold 997 of an item and pick up a drop of 5 of it: the stack shows 999 and the next free
      slot shows 3 straight away, without leaving the map
- [ ] With the bag full, try to pick up an item: the not-enough-space message appears and the
      item stays on the ground for anyone to pick up
- [ ] Spam double-click on a single box or sealed tarot card: one reward arrives and the box or
      card is gone; with a stack of two, two rapid double-clicks give two rewards and empty the stack
- [ ] `$CreateItem 13313` (a sealed bag of 50 jewels), 13680 (a sealed rune) and 13803 (a sealed mount):
      each opens at once and gives the item it is named after, the bag 50 of them
- [ ] `$CreateItem 5349` (Colour Pot) and double-click it a few times: each gives one of five dyes
- [ ] With the bag full, double-click a box: the not-enough-space message appears and the box
      stays in its slot
- [ ] `$CreateItem 1112 5` (Simple Raid Box of Pollutus) and double-click the stack: the client asks
      how many to open; enter 3 and confirm: three rewards arrive, one "received" line each, and
      the stack shows 2
- [ ] Enter more than the stack holds: the whole stack opens and the slot empties
- [ ] With a stack of raid boxes in the Raid Inventory (bag, ADDITIONAL tab, skull icon), double-click
      it, enter 3 and confirm: three rewards arrive one after the other, a short bar before the second and the
      third, with one red "Received ... item." line each, and the Raid Inventory stack drops by three.
      Walking during a bar leaves the rest closed
- [ ] Double-click the last raid box of a stack: "Open the treasure chest?" is asked; No keeps the box, Yes opens it
- [ ] Double-click a box that gives a random item (`$CreateItem 5951`): it opens at once, the "You have received" line
      is red and no reward window opens. The same for a random box in the Raid Inventory (`$CreateItem 1877`)
- [ ] With the Equipment tab full and the Main and Etc tabs half empty, double-click a box that can give a piece of
      equipment or something else (`$CreateItem 1401`): the not-enough-space message appears however often it is tried,
      and the box never opens on another prize
- [ ] With room for only one reward, open three: one box opens, the not-enough-space message
      appears and the other two stay
- [ ] `$CreateItem 1042` (Regular Box), drop it and press pick-up on it: instead of going into the
      bag it starts a two-second "opening" bar over the character, and the box stays on the ground
- [ ] Let the bar run out: a ground effect plays where the box lay, the box disappears for everyone
      on the map, one item from the box's list (Normal Wood, for example) lands in the bag with an
      icon over the character and the "You received [item]" line in the middle of the screen
- [ ] Walk away or get hit while the bar runs: the box stays on the ground and nothing arrives
- [ ] With the bag full, let the bar run out: the not-enough-space message appears and the box
      stays on the ground
- [ ] Double-click a Tarot Card Game: it is used up and five sealed tarot cards from Fool to
      The Sun arrive, with one "received" line per kind of card
- [ ] Holding a few sealed tarot cards already, double-click a Tarot Card Game: the "received" lines
      still add up to five cards, though they join the stacks already held
- [ ] With four free Main slots and no sealed cards yet, double-click a Tarot Card Game: the not-enough-space
      message appears every time and the game stays; with a fifth free slot it deals
- [ ] Use a title item and a speaker: both still work as before
- [ ] `$CreateItem 1401` (Legendary Treasure Chest) and double-click it: the chest opens at once,
      a red line names one item from the list in its description, and the chest is gone
- [ ] `$CreateItem 5183` (Black Bushi Costume Set) and double-click it, confirming the "Use the
      item." box: the costume and the hat both arrive in Equipment with one "received" line each,
      and the set is gone; with the Equipment pocket full the set stays and the not-enough-space
      message appears
- [ ] Double-click Raid Package A (1562): both raid seals and 99 Huge Recovery Potions arrive
- [ ] Holding some Huge Recovery Potions already, double-click Raid Package A: the "received" line
      for the potions says 99
- [ ] With a Legendary Raid Box of Mother Cuby (4684, rarity 7) in the bag: it shows in the Equipment
      pocket, and double-clicking it gives one item from its list; a weapon or armour from it is
      legendary too
- [ ] Double-click an Angel's Feather Random Box (5749): one stack from 10 to 999 feathers arrives
- [ ] Double-click a Simple Raid Box of Lord Hatus (9878): one item from the Hatus box arrives
- [ ] As a Mage, double-click Specialist Box 8 (13477): the Archmage Specialist Card arrives; as an
      Adventurer, any one of its four cards arrives
- [ ] As a woman, double-click the Fourth Mysterious Treasure Chest (1463): one women's costume and
      its matching hat arrive together, each with its own "received" line
- [ ] Double-click the Simple Reward Chest for the Defensive Battle (9912): one item of the
      Defensive Battle reward chest (4663) arrives
- [ ] Not verifiable from a stock client: a reward written by another player's action, such as a
      trade, a raid or an arena reward, landing at the same instant as the player's own pick-up, box
      or purchase. The bag then takes the whole item or none of it; the unit tests cover the
      interleavings.

### Perfume

- [ ] Double-click a Perfume: the perfume window opens
- [ ] Put an item bound to another player in it: the window shows the gold and the perfumes. Champion gear asks for
      100 000 gold at any level, a +1 or +2 fairy for 1 000 gold and 10 perfumes, and confirming takes exactly that
- [ ] Put in an item bound to nobody: "Can convert the other's exclusive item only." and the slot empties
- [ ] Put a level 70, rarity 5 weapon bound to another character into the window and confirm:
      80 perfumes and 15 000 gold are taken, the "perfumed" message appears, and the weapon can
      now be worn
- [ ] With 79 perfumes, confirm the same weapon: the not-enough-perfume message appears and
      nothing is taken
- [ ] With 14 999 gold, confirm: the not-enough-gold message appears and nothing is taken
- [ ] Put your own bound item into the window: nothing is taken

### Inventory sort

- [ ] Scatter a few different items over the MAIN tab with gaps between them and press the sort
      button at the top of the inventory: a window asks "Are you sure you want to sort your
      inventory?". Answer no: nothing moves
- [ ] Press it again and answer yes: the items move to the first slots with no gaps, grouped by
      kind (seeds and stones, then cellons and gems, then scrolls and crafting parts, then
      special items such as a mount kept in the bag, then potions), and within a kind the
      highest item number first
- [ ] The same on the ETC tab (materials, then food, then snacks, then other consumables, then
      ammunition). The other tabs are not touched
- [ ] The specialist, costume, mount and raid tabs have the same button and pack the same way
- [ ] With items scattered over the miniland warehouse, press the list button at the top of its window and
      answer yes: they pack from the first slot, equipment first, then main, then etc items, and are still
      there after closing and opening it. The same in the partner backpack
- [ ] On the EQUIP tab, gear goes by slot: main weapons, secondary weapons, hats, armour,
      masks, gloves, boots, necklaces, bracelets, fairies, amulets; within a slot the highest
      level requirement first, then the highest item number
- [ ] Two stacks of the same item stay two stacks, in the order they were in
- [ ] The quick bar is still drawn after the sort. An item on it points at the same bag slot as
      before, which now holds whatever the sort put there
- [ ] Relog: the sorted order is still there
- [ ] With a personal shop or an exchange open, sorting does nothing
- [ ] Leave gaps between the cards in the card inventory and between the costumes in the
      costume inventory, then open them from the ADDITIONAL tab: the cards close up in order
      of the job level they need, the costumes in item number order

### The raid window's pocket

- [ ] Open the raid window (the raid list button): the client asks for the raid pocket and the
      server answers with its list. With nothing in it the window opens as before
- [ ] Not verifiable yet: an item shown in the raid pocket. Nothing in NosCore puts an item there,
      so only the empty list can be seen

### Swapping items

- [ ] Drag a stack on the ETC tab onto a different item: they trade places. Walk a few cells,
      relog: both stay in their new slots and you stand where you left
- [ ] Put on a weapon while another is worn: the old one goes back to the bag. Relog: the new
      one is still worn and the old one is still in the bag

### Moving a mount out of the mount inventory

- [ ] Open the mount inventory from the ADDITIONAL tab and drag a mount onto an empty slot of
      the MAIN tab: it leaves the mount inventory and shows in that slot. Relog: it is still there
- [ ] Drag it back onto the mount inventory: it returns there
- [ ] Drag a mount onto the ETC tab, or a potion onto the mount inventory: nothing moves

### Moving into the card and costume inventories

- [ ] Drag a costume from the EQUIP tab onto a taken slot of the costume inventory (ADDITIONAL
      tab): it lands in the first free slot and leaves the EQUIP tab
- [ ] Not verifiable yet: a move onto a taken slot being refused, since the client always picks
      a free slot itself

### Item info windows

- [ ] Right-click each of these in the EQUIP tab and confirm an info window opens with its
      values: a hat and a mask (defences), a costume suit and a costume hat (remaining time
      for a timed one, "permanent" otherwise, tradable until worn), an amulet (remaining
      time), a card holder with and without a card (the stored card's level, points and
      upgrade), a fairy bead with and without a fairy (the fairy's element rate), a weapon or
      wing skin, and a partner card (its three skills)
- [ ] Right-click a 30-day weapon skin (`$CreateItem 4270`), a 30-day costume wing
      (`$CreateItem 4442`), a 7-day mini pet (`$CreateItem 8589`) and a tarot card
      (`$CreateItem 4046`): each shows a remaining time (720, 720, 168 and 3 hours) instead of
      "permanent", and the mini pet exists at all
- [ ] Right-click a weapon and an armour with shell options in the EQUIP tab, one of them taken
      from the parcel box: the info window lists every option with its rank letter and value,
      and the client raises no error
- [ ] Right-click an armour whose options include a normal, a bonus and a PvP rank: each line
      shows the rank letter and colour that a weapon option of the same rank shows
- [ ] From the ADDITIONAL tab, right-click a card in the card inventory (the specialist window
      opens) and a costume in the costume inventory
- [ ] Open a partner's page (P) and right-click its card and its weapon
- [ ] At an NPC shop, right-click an item for sale: its info window opens
- [ ] In a trade, have the other player offer a weapon, a costume and a hat, then right-click
      each of their cells: each opens the info window of that item, in the order offered
- [ ] Open another player's shop and right-click each item on its shelf: its info window opens
- [ ] Right-click an item in the miniland warehouse, the partner's backpack and the family warehouse:
      its info window opens
- [ ] Open one card's specialist window, close it, then right-click a different card: in the
      browser client the second window did not open although its slinfo arrived. Check
      whether the game client does the same

### Limited items

Nothing in the game hands out a limited item yet, so mark one in the database while logged out, on a
character that holds no other copies of these items:
`$CreateItem 4115`, `$CreateItem 1012 5` and a weapon, log out, then run:

```sql
UPDATE "ItemInstance" SET "IsLimited" = true
WHERE "ItemVNum" IN (4115, 1012)
  AND "Id" IN (SELECT "ItemInstanceId" FROM "InventoryItemInstance"
               WHERE "CharacterId" = (SELECT "CharacterId" FROM "Character" WHERE "Name" = '<name>'));
```

- [ ] Log back in: in the costume and main inventories the hat and the stack show " (Limited)" after
      their names, and the weapon does not
- [ ] With a packet logger, the `inv` lines carry those two vnums negative (`-4115`) and the weapon's
      positive
- [ ] Right-click the hat: its info window shows " (Limited)" and the `e_info` line carries `-4115`
- [ ] Wear the hat: the `equip` line carries it negative, and the `eq` broadcast seen by a second
      client carries it positive
- [ ] Move the stack to another slot and split it: both stacks are still limited
- [ ] Put the hat in the miniland warehouse: the `stash` line carries it negative, and taking it
      back out keeps it limited
- [ ] Hold a limited and a normal stack of a recipe's material and produce at the NPC: the window asks which
      ones to use. The limited ones give a product marked " (Limited)", the normal ones a plain one, and the
      stack that was not chosen stays whole

### Potions

- [ ] Take some damage, then use a Small Health Potion (`$CreateItem 1002`): the HP bar
      rises by 300 and one potion is gone
- [ ] With a second client beside you, drink a Small Health Potion with less than 300 HP
      missing: the missing amount, not 300, floats over you in green on both screens
- [ ] An MP-only potion (Small Mana Potion 1005) floats no number
- [ ] A Large Recovery Potion (`$CreateItem 1010`) refills both bars, never past their maximum
- [ ] At full HP a health potion stays in the inventory, even with MP missing
- [ ] Mooncakes, from the Main tab: a White one (`$CreateItem 1301`) adds 1500 HP, a Green one
      (1299) 1500 MP and a Red one (1300) both, never past the maximum; one is used up each time
- [ ] Potions dragged to the quick bar work the same way as from the inventory
- [ ] Use potions from the quick bar as fast as the client lets you: each one heals and is used
      up, none is lost
- [ ] In Act 4, use a potion and another one straight after: the second stays in the inventory
      and heals nothing; five seconds later it works
- [ ] Drink the last potion of a stack: its slot is drawn empty at once
- [ ] Use one of a stack of two NosMerchant medals or backpacks: the slot shows 1 straight away,
      not 2
- [ ] Use a NosMerchant medal while a gold or silver one is active, or a Cuarry Bank VIP medal while VIP:
      "Cannot be used twice." shows and the medal stays
- [ ] While riding, use a hair dye, a Dye Bomb or a Magic Lamp: "You can only use HP and MP potions when
      mounted." shows and the item stays
- [ ] Use Pet Basket (10 Days) 1278 and Inventory Expansion Ticket (Permanent) 9143
      (`/mnt/project-files/hardcoded-tables/reset-upgrades.sh`): each asks "Use the item.", says its
      effect is activated and is used up; the pet basket ends 10 days later, the ticket never
- [ ] Use a second knapsack or ticket of the same kind while one is active: it stays in the
      inventory
- [ ] Use Partner's Backpack (Permanent) 5676 and Pet Basket (Permanent) 5677
      (`/mnt/project-files/parity-items/scene.sh`, Main slots 0 and 1): each asks "Use the item.", says
      its effect is activated and is used up; neither bonus has an end date
- [ ] Use the Renaming Card 5787 (same scene, Main slot 2): after "Use the item." the client asks
      "Using this item will allow you to change your character's name...", Confirm says "You can
      change this character's name. To do so, please log out and log back in again." and the card is
      used up; at the next character select, picking the character opens "Type new name"
- [ ] Use a second Renaming Card before renaming: "You have already used this item to rename this
      character." and the card stays
- [ ] Put a Release Scroll on the quick bar and drop it on a fixed +7 weapon
      (`/mnt/project-files/hardcoded-tables/reset-release.sh`, key 3 then click the weapon): it asks
      "Would you like to use Release Scroll?", Confirm says "This equipment level can be changed.",
      one scroll is used up and the weapon can be upgraded again
- [ ] Drop it on a fixed weapon you wear: the same question, and the worn weapon is released
- [ ] Drop it on equipment that isn't fixed, or on a specialist card: "Can only be used for fixed level
      weapons and equipment." and the scroll stays
- [ ] Lead a raid team at a raid gate (`/mnt/project-files/item-effects/reset-teamstone.sh`: Buddy
      uses the Mother Cuby seal on Jelly Entrance and invites Tester on Chicken Farm Path) and use a
      Team Stone: every member, the leader included, is moved to a random spot on the gate's map
      and one stone is used up; a member inside a time-space or an event, or fallen, stays where they are
- [ ] Use it as a team member, outside a raid team or away from a raid gate: nothing happens and
      the stone stays

### Resting in combat

- [ ] Sit next to a monster that attacks: you stand up as soon as its hit lands, and a second
      client on the map sees you stand too
- [ ] Between its hits you can sit back down
- [ ] Attack a monster and press sit: nothing happens and no message appears
- [ ] Stop attacking: sitting works again about three seconds after your last attack, even if
      the monster died sooner
- [ ] Sit with a Roasted Herring digesting and let a monster hit you: you stand up and the
      green numbers stop
- [ ] Stand with missing HP: the bar refills every two seconds; sitting refills it faster
- [ ] Stand while a monster keeps hitting you: the bar does not refill until four seconds after
      its last hit, and changing map in between does not reset that wait

### Fishing

Use the Angler card (4562) with a fire fairy or none, 100 Bait (2614) and one Fishing Line (2615). In
NosVille, (150, 109) is a fishing spot and (148, 109) is not. The card needs the ground's level: 1 in NosVille.

- [ ] Off a spot, Cast Line says "You can't fish here!". Without bait, without a line, or on a ground above
      the card's level, it says so too, and no bait is spent.
- [ ] With the Main or the Etc tab full, Cast Line says there is not enough space and no bait is spent.
- [ ] On a spot, Cast Line spends one bait and shows the Fishing icon for 20 seconds; walking is refused. When a
      fish bites, the rod bends. Reel In then puts a fish in the bag, and a first catch is announced.
- [ ] Reel In before a bite brings nothing, and a fish left on the line until the icon goes eats the bait.
- [ ] With Bait Fishing up, a cast spends no bait.
- [ ] Covert Fishing on a spot hides the angler from monsters; off a spot it is refused with "You can't fish here!".
- [ ] An archer without arrows can fish.
- [ ] With the last missing fish of a ground, the chat names the ground's levels ("levels 1-50"), and its title comes by post.
- [ ] With the last missing fish of all grounds, a player elsewhere sees "Congratulations! <name> is now a Master Angler!"
      across the screen and in the chat.
- [ ] The fish log shows how many of each fish were caught and the biggest one, also after signing in again.
- [ ] With quest 6818 open, only a Silver Piranha (10401) of 20 cm or more counts. Without
      anything that makes it bigger that is about one in sixteen; Cast Line (Pro) doubles every other fish.
- [ ] With quest 7667 open, each Silver Piranha in the bag moves its count.

### Pets

Capture is skill 209, which every new character has. Weaken a monster at or below your level to
under half health first.

- [ ] With no pet out, catch one: "capture successful" shows, the pet appears where the monster
      stood, it is in the party panel, and the pet window lists it
- [ ] With a pet already out, catch another: it joins the pet window only
- [ ] A failed roll says the capture failed; a monster at or above your level or above half health
      says why it cannot be caught
- [ ] Capture a monster the data marks as not catchable (a Baby Dander, 24, or a Soft Pii Pod, 45):
      "Monsters cannot be captured." shows and nothing is caught
- [ ] A monster at exactly half health (a Chicken, 156 HP, at 78 HP or below) can be caught;
      one hit point more and "You can only capture animals whose HP is 50% or lower" shows
- [ ] Capture spends its mana and goes on cooldown, whether the roll succeeds or fails; casting
      it again before the cooldown is over is refused
- [ ] Capture from further away than the skill's range is refused and catches nothing
- [ ] Capture a monster at full health: the character plays the capture cast, the refusal shows,
      the mana is spent and the Capture slot shows its 15 s cooldown
- [ ] As a Pet Trainer, whip a 1-star monster (a Chicken, 333) below half health and use Tame: "Taming
      successful." shows and the pet joins you. On a 2-star monster (a Moth, 398) Tame says "Monsters cannot
      be tamed with this skill."; Advanced Tame catches it and spends one Lure (2672), and without a Lure
      it is refused
- [ ] Put on the Pet Trainer card (8569) with a shadow fairy worn: the transformation works; with a fire fairy it
      is refused
- [ ] Whip a Chicken as a high level Pet Trainer, several times: it stays at 1 HP and never dies
- [ ] With quest 7100 open, each 1-star pet you Tame moves its count (1/10); a capture with skill 209 or a
      2-star pet does not
- [ ] Capture another player's pet: nothing is spent and the slot stays ready
- [ ] In Glacernon, a raid, an arena or an event map, capture a catchable monster: "Cannot capture in
      this area." shows and nothing is caught; in a time-space the capture works as on open maps
- [ ] With the rookie quest "Capture Chicken" open, catch a chicken: the chicken becomes a pet
      and the quest completes in the same capture
- [ ] Order a pet out with you to attack a monster: it hits, then waits its usual attack delay
      before the next hit even if the order is spammed
- [ ] Order the pet to attack a monster far from where the pet stands: nothing happens
- [ ] Open the pet window: the list stays, it does not empty
- [ ] Log out with a pet and a partner in the team and log back in: both appear beside the
      character and follow it, and the packet log shows a
      `ctl 2 <mate> 3 0` for each just before its `in 2`; a map change afterwards sends no `ctl`
- [ ] Change map: the pet comes along and stays in the party panel
- [ ] Click the floor a few cells away with a pet out: the pet walks after you, and the packet log shows
      your client sending `ptctl` for it but no `mv 2` for it coming back. A second player on the map
      sees it walk once per step, not twice
- [ ] Log out and back in: every pet, its level and loyalty are still there
- [ ] Sit down with a pet or partner out: it sits beside you; sit again to stand up and it stands too
- [ ] Cast a buff that reaches everyone around (Wild Keeper's Wolf Spirit) with a pet out: the pet gets the buff too and its icon shows next to the pet's bars
- [ ] Not verifiable yet: the HP and MP values a pet's party bars carry; the client draws the
      bars from the percentages and shows neither number, even on hover
- [ ] With a second client on the map, log out: your pet disappears from their screen too
- [ ] Open the page of a level 48 Baron Scratch (2682): its maximum HP reads 10638 and its
      maximum MP 708, not the creature's own 657/60
- [ ] Level a pet or partner up: the maximum HP and MP on its page and in the party panel grow
      with the level
- [ ] Open the page of a level 40 Otter (683): attack reads 314 to 441 with hit rate 269,
      defence 155 / 142 / 117 and dodge 254, not the level 1 creature's own values
- [ ] Level a pet or partner up: its attack, hit rate, defences and dodge grow with the level; what a partner's weapon and
      armour add stays the same
- [ ] Use a pet pick-up training item on a pet, then drop an item beside it: the pet collects
      the item into your inventory and the drop disappears for everyone on the map
- [ ] A pet that was never trained leaves drops where they are
- [ ] With the bag full, let a trained pet reach a drop: "Your inventory is full!" shows and the
      item stays on the ground
- [ ] Take a Golden Gloopy Cake (709) out in the team: its blessing icon shows on your buff
      bar, a beam plays from the pet to you, and the blessing comes back each time it runs out
      while the pet stays out
- [ ] Send that pet back home: the blessing is not renewed once it runs out
- [ ] Open the page of a Golden Gloopy Cake (709) that was never trained: its attack and defence
      show no upgrade level (+0), although the creature itself has a defence upgrade of 1
- [ ] Set a pet's `"Attack"` and `"Defence"` to 3 and 2 in the `"Mate"` table and log in: its page
      shows attack +3 and defence +2
- [ ] Open the pet window with a Golden Gloopy Cake (709): it is rated 4 stars; a Chicken (333)
      is rated 1 star and a partner shows no rating. With a packet logger, the pet's `sc_p` line
      carries the rating in the field after `0 0` that follows the name, and its `in` line in the
      second-to-last field
- [ ] On a rated pet's page, Training Level reads `0/40 (0%)`, never a negative percentage
- [ ] A pet owned before ratings were kept shows its kind's rating after logging in again, and a
      second client on the map sees the same rating in the pet's `in` line
- [ ] Set a pet's `"StarRating"` to 5 in the `"Mate"` table, log in, put it in an empty Pet Bead
      and take it out again in your Miniland: the pet window still rates it 5 stars. While the pet
      is inside, the bead's `"ItemInstance"` row has `"HoldingStarRating"` 5
- [ ] Open a Pet Bead that was filled before this change: the pet comes out at its kind's rating

Managing NosMates. Double-click one of your own NosMates to get Company / Stay / Send back
under its target bar. `/mnt/project-files/pets-partners/reset-mates.sh` sets up a pet and a
partner out plus one of each at home, one of them above your level.

- [ ] Enter your Miniland: the NosMates that are not out stand there, and they are still there
      after leaving and coming back
- [ ] In the Miniland, Company on a NosMate at home: it replaces the one of the same kind in the
      party panel, and the one it replaced stays in the Miniland
- [ ] Company on a NosMate above your level: "Cannot set up NosMates whose level is higher than
      the player's." and nothing changes
- [ ] In the Miniland, Stay or Send back on the one following you: it leaves the party panel and
      stays where it stood
- [ ] Outside the Miniland, Send back: "Should the NosMate return to the Miniland?"; Confirm shows
      a three-second bar, then the NosMate disappears with "<name> has been sent back to the
      Miniland." in the centre and in chat, and it is standing in the Miniland next time
- [ ] Target a NosMate: its level shows on the target bar instead of 0
- [ ] With a pet in the team, kill a monster that gives experience, then reopen the pet's page
      in the character window: its experience went up. A kill that fills the bar plays the
      level-up effect on the pet, and the page shows the next level with HP and MP refilled
- [ ] With a living pet in the team a kill is worth a tenth more, with a partner a quarter more; the pet's
      bar then takes 5% of it and the partner's 15%, before your own bonuses, and the rest is yours. Job
      experience is the same with or without them. A knocked out mate adds nothing, and its part is lost
- [ ] Use a pet or partner level-up item: the level goes up by one and the experience bar is empty
- [ ] A pet one level below you keeps a full bar instead of levelling; a kill that levels you up
      levels the pet on that same kill
- [ ] Repeat with a partner in the team: its page in the character window shows the gain, and a
      full bar levels it with the level-up effect (not yet checked in the client)
- [ ] A pet left in the Miniland gains nothing from your kills
- [ ] Relog: the pet's level and experience are kept

#### Partner equipment

Partner weapons and armour are their own items (weapon sub-type 12, armour sub-type 4); any
gloves and boots fit.

- [ ] Character window, partner tab: drag a partner weapon onto the partner. It leaves the
      Equipment bag and shows in the partner's weapon slot
- [ ] Drag a second partner armour onto the same partner: the first one comes back to the bag
- [ ] Drag your own weapon, or gear above the partner's level, onto the partner: "The partner
      cannot use this equipment." and nothing moves
- [ ] Champion gloves or boots go by your champion level, not the partner's level: champion +25 gloves
      fit a level 30 partner of a champion +25 character, and no partner of a champion +24 one
- [ ] Take a piece off the partner: it is back in the Equipment bag; with a full bag it stays on
      and the bag-full message shows
- [ ] Log out and back in: the partner still wears its gear

#### Partner specialist cards

A partner specialist card is a specialist with sub-type 4. Bring a partner out and have such a card
in the Equipment bag; a second player on the map watches the partner.

- [ ] Drag the card onto the partner: it shows in the partner's specialist slot. A player's own
      specialist card is refused with "The partner cannot use this equipment."
- [ ] With the card on, open the Character window's partner tab: the card shows in its slot and the
      partner's HP, MP and stats read the same as without it (nothing is shifted by one field)
- [ ] Press the partner's transform button: a five-second bar runs and the partner dances. Walking
      during the bar cancels it
- [ ] When the bar ends the partner takes the card's look, for you and for the watcher, with the
      transformation effect; its speed is unchanged. With a packet logger, the partner's
      `eff 2 <partner> 196` is followed by `guri 6 2 <partner> 10 0`
- [ ] When the bar ends, the partner's portrait in the party panel on the left takes the card's
      look too. With a packet logger, you receive `sc_n` before `pski`, and a `pinit` whose partner
      entry carries the card's morph where its monster number was, after the partner's `in` and
      before `eff 2 <partner> 196`
- [ ] Press the button again: the partner turns back at once, "Duration of transformation side
      effects: 30 seconds" shows in red and the button greys out
- [ ] Press it within the 30 seconds: "Cannot transform because of transformation side effects"
      with the seconds left, and no bar. After 30 seconds the bar runs again
- [ ] Transformed, take the card off, or send the partner home: it turns back and the cooldown
      starts
- [ ] Without a card on the partner the button says "No Specialist Card equipped."
- [ ] Transformed, change map: the partner arrives transformed
- [ ] Transformed, the partner skill bar shows the card's three skills (Shift+Q, W, E). Select a
      monster near the partner and press Shift+Q: the partner plays the skill, the monster's bar
      drops, the partner's MP drops and the slot shows its cooldown
- [ ] Press Shift+Q again during the cooldown: nothing happens; once it is over the skill works again
- [ ] Put Hongbi's Specialist Partner Card (`$CreateItem 4810`) on the partner instead, transform it
      and press Shift+W (Imp Clone) with at least 150 MP: the partner plays the skill on
      itself, Imp Clone (F) shows under its portrait in the party panel for 2 seconds, its MP drops
      by 150 and the slot shows its cooldown. No monster is hurt
- [ ] Press Shift+W again during its 30 seconds of cooldown: nothing happens and no MP is spent
- [ ] Turn the partner back: the partner skill bar goes away

#### Partner skill learning

`/mnt/project-files/partner-skill-learn/scene.sh` puts a card with three unlearned skills on the
partner at 100% agility (`AGILITY=<n>` to change it). Open the Character window's partner tab.

- [ ] Untransformed, the card's three skill icons show with a "?" over each and "Agility: 100%"
- [ ] Double-click a skill icon: a 3 second bar runs over the partner, then a window says "Your partner
      now has the skill.", its "?" becomes a rank letter (F to S) and the agility drops to 0%. Walking
      away during the bar teaches nothing
- [ ] Double-click another skill at 0% agility: a window says "Your partner needs more agility!" and it stays "?"
- [ ] Double-click the learned skill again (with `AGILITY=100`): "Your partner already has this
      skill." and its rank stays
- [ ] Transformed, double-click a skill: "You must first reverse your partner's transformation."
- [ ] Send the partner home and double-click a skill: "That is only possible if your partner is
      accompanying you."
- [ ] Log out and back in: the learned ranks and the agility are kept
- [ ] With `AGILITY=99`, defeat a monster on Chicken Farm Path while the partner is out: the
      partner tab shows 100% and "Your partner's agility has reached 100%." appears
- [ ] Defeat a monster at 40%: agility goes to 42% if you are at most 36 levels above it; a
      monster 37 or more levels below you gives nothing
- [ ] With automatic revival on and Seeds of Power in the bag, let the partner be knocked out, then
      defeat monsters while it lies down: its agility does not move until it is back up

#### Partner Skill Tickets

`/mnt/project-files/partner-skill-tickets/scene.sh` puts the card on the partner at 40% agility
with skill 1 at rank B and skill 3 at rank S (`RANK1`, `RANK3`, `AGILITY` change them), a Partner
Skill Ticket (Single) in Main slot 0 and a Partner Skill Ticket (All) in Main slot 1. Open the
Character window's partner tab and the bag, double-click a ticket, then click a skill icon on the
card (dragging the ticket onto the skill does nothing in the client).

- [ ] Single ticket on skill 1: "Do you want to change the chosen skill level?"; Yes turns the
      skill back to "?", the agility to 100%, uses the ticket and shows "The skill level has been
      changed."
- [ ] Single ticket on skill 3 (rank S): "You cannot use it if skill level S has been reached." and
      the ticket stays
- [ ] Single ticket on skill 2 (not learned): "The required skill level is insufficient."
- [ ] All ticket on any skill with skill 3 at S: "Your partner's skill level is S. Do you really
      want to reset it?"; with `RANK3=0`: "Do you want to change all the skill levels?"
- [ ] Yes on the All ticket: every skill shows "?", agility 100%, "All skills have been reset."
- [ ] All ticket with no learned skill (`RANK1=0 RANK3=0`): "This only works with a Specialist
      Card that has at least one skill."
- [ ] Transformed partner, or partner sent home: the same refusals as for learning

#### Pet and partner items

The client applies these to the NosMate you have targeted: click your pet or partner on the map,
then double-click the item and confirm. `/mnt/project-files/mate-items/reset-mate-items.sh`
sets up a level 30 character, a level 5 pet and a level 10 partner out, a level 3 pet at home,
and the items in the Etc bag.

- [ ] Gourmet Pet Food (2158) on a pet six or more levels below you: the pet shows the eating
      effect, the chat says "Your pet likes it a lot.", then it goes up one level with the level-up
      effect, the pet window shows the new level and 100 more loyalty, and the food is used up
- [ ] Partner Medicine (2159) on a partner: the eating effect, the partner says "Boosts the body's
      power!" in a bubble, then it goes up one level; its loyalty stays as it was
- [ ] The same food on a pet five or fewer levels below you: "Cannot be raised any more with food."
      and the food stays. Partner Medicine on a partner less than five levels below you:
      "Cannot be raised any more with medicine." and the medicine stays
- [ ] Pet food on a partner, or partner medicine on a pet: nothing happens and the item stays
- [ ] Your hair does not change when you use any of these
- [ ] Strange Pet Food (2325) on the level 5 pet: it drops to level 4, the pet window shows the
      new level and lower stats, "Your NosMate eats the food very tentatively." shows, and the food
      is used up. On a level 1 pet, or on a partner, nothing happens and the food stays
- [ ] Strange Partner Food (2421) on the level 10 partner: it drops to level 9 with "Your partner
      is eating the food very hesitantly."
- [ ] Name Tag for Pets (2157) on the pet: a window asks for a name. After you confirm, the pet's
      name changes above it, on its portrait and in the pet window, "New name has been assigned to
      your teammate." shows, and one tag is used up. Cancelling the window, or using the tag on a
      partner, keeps the tag
- [ ] Pet Food (2077) with yourself or a partner selected: the chat says in yellow to feed it to your pet, and the food is kept
- [ ] Pet Food (2077) on the pet: its loyalty in the pet window goes up by 100, it gains some
      experience, the pet plays its eating effect, the yellow chat line "Your pet has eaten
      everything." shows, and the food is used up. A pet at 3000
      loyalty does not eat it; a partner does not either
- [ ] Fight with the pet following you: its loyalty goes down by 1 every 10 seconds (reopen the pet
      window to see it) and stops about 10 seconds after the last blow. When the pet is knocked out
      its loyalty drops by 50. At 0 it no longer attacks, "Your pet's loyalty has fallen to 0!" shows in
      the middle of the screen, and the chat says it in red together with "Feed your pet or go to your
      Miniland." A partner in the same fight loses nothing, and a fight of yours the pet takes no
      part in costs it nothing
- [ ] Below 100 loyalty the pet shows an unhappy sign every 10 seconds instead of its pick-up sparkle
- [ ] With the pet at 0 loyalty, go to your Miniland, or someone else's, and wait: its loyalty rises by
      100 every 10 seconds, up to 3000. On any other map it does not
- [ ] Special Pet Food (2187): "The pet can collect items from now on." and the pet window shows
      the pick-up ability; a second one on the same pet stays in the bag
- [ ] From then on, while that pet is out, it plays its pick-up sparkle (effect 3007) about every
      5 seconds, also after a relog or a map change; a pet that does not pick up never does
- [ ] NosMate Summoning Book (2419) on a NosMate that cannot be summoned: it can be now; on one
      that already can, "You have already used the NosMate Summoning Book for this NosMate."
- [ ] With the NosMate at home, press P and click the blue symbol on its portrait: the bar says it is being
      summoned, not "Send back", then it joins you with "The NosMate has been summoned."
- [ ] Release Box (2088) on the pet following you: "You cannot release your NosMate while it is
      accompanying you." On the pet at home it disappears from the pet window and the Miniland
- [ ] Handkerchief of Separation (2171) on a partner wearing gear: "You can only use the
      Handkerchief of Separation when your partner is not carrying any more equipment."
- [ ] With two partners, release the first one: the second keeps its gear after logging out
      and back in
- [ ] Skin for Bob (1103) on Bob: Bob takes the costume look, for you and for a second player
      on the map, and keeps it after changing map; on another partner "You cannot receive
      costumes that do not fit you."

#### Pet slots

`/mnt/project-files/pr-shots/pet-slots/scene.sh` puts a Pet Slot Expansion (5130) in the Main bag
of a character with ten pet slots.

- [ ] Double-click the Pet Slot Expansion: after the client's own "Use the item." box, "Do you want
      to permanently increase your pet slots by 10?" shows. Cancel keeps the item
- [ ] Confirm: "Pet slots permanently increased by 10 slots." shows, the item is used up, no Pet
      Basket icon appears, and the pet window lists a second page. The slots are still there after
      logging out and back in
- [ ] At 200 pet slots: "You have reached the maximum number of pet slots." and the item stays
- [ ] With as many pets as pet slots, catch another monster: "You cannot acquire any more pets."
      and the cast ends; taking a pet out of a Pet Bead in your Miniland is refused the same way
- [ ] `/mnt/project-files/pr-shots/partner-slots/scene.sh` puts a Partner Slot Expansion (5856) in the
      Main bag. Use it and confirm "Do you want to permanently increase your partner slots by 1?":
      "Partner slots will be permanently increased by 1." shows, and in Character Info the partner
      column has four open slots instead of three. At twelve partner slots: "You have reached the
      maximum number of partner slots." and the item stays
- [ ] With as many partners as partner slots, taking a partner out of a Partner Bead, or a rescued
      time-space partner joining you, is refused with "You have reached the maximum number of
      partner slots."

#### Pet skills

A pet whose creature has skills of its own casts them from its skill bar: an Otter (683) has
Sushi Party and Smackeroo, a Baby Raptor Blue (806) Tail Sweep, a Baby Panda (1488) Panda Roll.
Have such a pet in the team and a second client on the map.

- [ ] Log in with an Otter in the team: its skill bar shows Sushi Party then Smackeroo, and the
      third slot is empty
- [ ] With a pet that has no skill of its own (a Chicken, 333) in the team: no pet skill bar
- [ ] Without a pet in the team, catch one that has a skill, such as a Baby Panda: its skill bar appears with Panda
      Roll as soon as it stands beside you
- [ ] Put that pet in a bead, or let it be knocked out until it goes home: its skill bar goes away
- [ ] With the Otter beside a monster, select the monster and press Smackeroo (Shift+S): the
      Otter plays the skill, the damage number shows on both screens, the monster's bar drops
      and the Otter's MP in the party panel goes down by 20
- [ ] The slot greys out when the skill is used and is usable again 35 seconds later; pressing
      it in between does nothing
- [ ] With less MP left than the skill costs: nothing happens
- [ ] Select a monster across the map and press Smackeroo: the Otter does not hit it
- [ ] With a monster within a few cells of the Otter, press Sushi Party (Shift+R): the Otter plays
      the skill, the monster gets Short Blackout in its buff row, the Otter's MP goes down by 40
      and the slot cools down for 70 seconds
- [ ] The same cast gives the Otter itself Delicious Tuna and Battle Ready, and neither shows
      on the monster
- [ ] Kill a monster with a pet skill: it collapses as it does from your own hits
- [ ] Change map: the bar is still there
- [ ] Use Sushi Party, then take a portal within its 70 seconds: on the new map its slot is still greyed
      out with the time left counting down, pressing it does nothing, and it is usable again 70 seconds
      after the cast; a slot that was ready stays usable
- [ ] Cast Sushi Party, send the Otter back to the Miniland (the bar goes away) and take it out again
      before the 70 seconds are over: the bar is back, Sushi Party stays greyed out with its time left
      until 70 seconds after the cast, and Smackeroo is usable meanwhile
- [ ] With the Otter alone in the team, send it back: the bar goes away the same way as when a
      partner stays in the team, and logging in with no mate in the team shows no bar either
- [ ] In the Miniland, Company on a pet with other skills: the bar shows that pet's skills
- [ ] Let a monster knock the Otter out: the bar goes away, and comes back with the Otter
- [ ] Catch a monster with no pet out: no pet skill bar appears for it

### Cooked dishes and Full Belly

Before changing the schema, close sign-ins, let players log out and stop every WorldServer,
LoginServer and MasterServer. Stop WebApi too if enabled. LoginServer reads characters for the
server list, MasterServer for rankings and WebApi for action log searches. They all need the
`Fullness` column once upgraded.

- To upgrade, run the updated parser to apply `CharacterFullness` and import cards 861 to 863.
  Check that each card has its Full Belly trigger. If one is missing, the character keeps the dish.
- To downgrade, back up each character's ID and `Fullness` together. Verify the backup before
  clearing the balances. A nonzero balance stops the downgrade at `BackUpAndClearFullnessBeforeDowngrade`.
  Run the downgrade and check that all three triggers are 0. Keep the backup.
- To upgrade again, stop the servers as above, reapply the migration, import the cards again
  and restore the balances by character ID before starting the updated servers.

After each change, use binaries that match the schema. Start MasterServer, then LoginServer,
then all worlds and WebApi if enabled. Sign in with a test account, check the character counts
on the server list and enter a world before reopening sign-ins.

- [ ] Start with an empty gauge. Eat Bacoom Tail Crispy Noodles (2585) while standing. The eating effect plays
      and Full Belly I appears with 460 points. The dish's timed effect ends first. After about 66 seconds the gauge
      reaches zero and Full Belly I goes away.
- [ ] Eat two Fried Hill Strawberries (2570) in quick succession. The second fills the gauge to
      25,000 and the gain shown is only the space left. The icon is still Full Belly I.
- [ ] Eat Spicy Fried Sunfish (2584) to reach II. Try another Fried Hill Strawberries. The client
      explains the refusal and the stack stays the same. Eat more sunfish to reach 75,000, still II.
- [ ] Eat Fried Frogfish (2596). Full Belly III replaces II and the two timed effects appear.
      Change maps and log in again. The gauge and tier come back. Fight a monster and check that
      the gauge falls faster than at rest.
- [ ] Try Dodgy Dishes (2595) near a boundary. The gain is 130 or the loss is 90, and crossing
      the boundary changes the tier in either direction.

### Food and snacks

Lose some HP first, otherwise there is nothing to watch.

- [ ] Standing, use a Roasted Herring (`$CreateItem 2017`): the character sits down, the eat
      effect plays, and five green heal numbers of 140 appear two seconds apart
- [ ] Eat one and stand up after the first green number: the rest of the healing stops
- [ ] With room on the basic SP bar, sit down and eat a Fruit Tart (2290), Fruit Ice Cream (2309)
      and Fruit Omelette (2291) one at a time. Wait for five ticks between meals. Basic SP rises
      by 80, 200 and 300 per tick respectively, two seconds apart. Additional SP stays put.
      Check the pocket copies (10034, 10035, 10046) as well.
- [ ] Eat Fruit Omelettes in quick succession until "I'm full." appears. That omelette stays in
      the bag. The next tick restores 1,200 basic SP if there is room, then another meal goes through.
- [ ] Stand up after the first tick of a Fruit Tart. No more SP comes from it.
- [ ] With nothing digesting, eat one Owlbear Steak (`$CreateItem 2472`): no "I'm full.", and its
      ticks heal 600 each
- [ ] Sitting, eat five in a row: the fifth says "I'm full." and is still used up, and no green
      number goes above 600
- [ ] Use Fried Chicken (`$CreateItem 2027`) while standing or fighting: it heals over five ticks
      without sitting, and keeps healing when a monster hits you
- [ ] Eat five Fried Chicken in a row: the fifth shows "I'm feeling sick..." in chat and stays in the inventory, since
      1,000 is still to be digested
- [ ] Let it all digest, then eat one Fried Chicken and a second one after two green numbers: the numbers that follow are 80, five of them (what was left
      and the new one, spread again)
- [ ] With nothing digesting, eat a Fresh Cream Cake (`$CreateItem 2327`): 5% of your maximum HP and MP comes at once, 1,000 at least, then five
      ticks of 400
- [ ] Die with a snack half eaten and revive: the green numbers go on
- [ ] Food and a snack eaten together both heal
- [ ] With an injured pet in the team, eat Fried Chicken: at each tick a green number floats over the
      pet as well, its HP bar rises, and it keeps rising after your own HP is full
- [ ] With an injured pet in the team, eat a Roasted Herring: the pet floats no number and its HP bar
      does not move
- [ ] At full HP, food and snacks are still used up
- [ ] Wearing armour whose shell has "Increased item recovery: 20%", a Roasted Herring's ticks heal
      168 instead of 140 and Fried Chicken's grow the same way; a health potion heals what it did
      without the shell

### Snacks that give extra HP or MP

Use a character without a shield card, with full HP and MP.

- [ ] Use Mashed Potato (`$CreateItem 2132`): it is used up and the HP bar's text gains `(200)`, or 20 for
      every whole 100 of maximum HP if that is less. The HP itself does not change
- [ ] Keep using them: the number grows up to 20 for every whole 100 of maximum HP, then the next one does
      nothing and stays in the inventory
- [ ] Let a monster hit: its damage number is the full one, the HP does not move and the number in
      brackets drops by 120 for a blow of 100
- [ ] Once the extra HP is used up the brackets disappear and the next blow lowers the HP again
- [ ] Use a Taco (`$CreateItem 2131`), then cast skills: the MP stays as it was until the extra MP is
      used up, and a monster's blows do not lower the extra MP
- [ ] With less MP than a skill costs and enough extra MP, the skill can still be cast
- [ ] With some of either left, change map: the rest of it still pays for blows or skills

### NosMate beads

`$CreateItem 335` gives a partner bead and `$CreateItem 348` a pet bead.

- [ ] Use a bead outside your Miniland and confirm: "Can only be used in the Miniland." shows and
      the bead stays
- [ ] Use the partner bead in your own Miniland: it first asks whether to take the partner out,
      and after confirming the bead is gone, the partner stands in the Miniland at the bead's level
      and the "partner is out of the bead" message shows
- [ ] Do the same with the pet bead: the pet comes out, and it is still there after relogging
- [ ] Answer no to the question: nothing happens and the bead stays
- [ ] Put a pet in an empty bead (below) and kill the world server before its next save: after signing in again
      either the pet or the filled bead is there, never both and never neither. The same goes for taking it out
- [ ] Learn a skill from a teacher and kill the world server before its next save: either both the skill and its
      price are kept, or neither

`$CreateItem 285` gives an empty Pet Bead and `$CreateItem 286` an empty Partner Bead.

- [ ] Click your pet, then double-click the empty Pet Bead and confirm the client's "Use the item.":
      "Put the pet in the bead?" shows; confirm it and the pet disappears from the map and from the
      team portrait, "Pet is now in the bead." shows and the bead stays in the bag
- [ ] Use the empty Pet Bead with your partner selected, or nothing selected: "Cannot put NosMate in
      the bead." shows and nothing changes
- [ ] Select a partner that wears gear and use the Partner Bead: "You can put the partner in the bead
      after disarming it." shows; a partner in a costume is warned that the costume disappears
- [ ] Relog with a filled bead, enter your Miniland and use it: "Remove the pet from the bead?",
      then the pet comes out at the level it was stored with and the bead is gone

`$CreateItem 8570` gives an empty Pet Trainer Bead (8581 is the other one). Run the parser on the
database first so the item carries `"HoldsOnlyTopStarPets"`.

- [ ] Select a pet below 6 stars, double-click the Pet Trainer Bead and confirm: "Cannot put NosMate
      in the bead." shows, the pet stays and the bead stays empty
- [ ] Set a pet's `"StarRating"` to 6 in the `"Mate"` table, log in and use the Pet Trainer Bead on
      it: the pet goes into the bead as with a Pet Bead
- [ ] Use the plain Pet Bead (285) on that 6-star pet: "Cannot put NosMate in the bead." shows and
      the pet stays

### NosMate team blessings

The Celestial Spire floors are maps 2644 to 2648. Owning a team means having its four NosMates in
the pet window, out or not; no command adds them, so insert the missing ones in the `Mate` table
while logged out. Bushtail Blessing (card 1000, for the NosMates) asks for 156, 769, 1384 and 844;
Blessing of Water (card 1004, for the character) asks for 176, 581, 1446 and 2618.

- [ ] Own the four Bushtail NosMates with a pet and a partner out, `$Teleport 2644 <x> <y>`: the
      pet's and the partner's buff bars show Bushtail Blessing, yours does not
- [ ] Own the four Water NosMates and enter a Spire floor: Blessing of Water shows in your buff bar
- [ ] Release one of the four and enter a floor again: no blessing appears
- [ ] Leave the Spire for any other map while Blessing of Water still runs: its icon goes away
- [ ] Not verifiable yet: whether a blessing is renewed while you stay on a floor.
      The cards run 20 to 60 seconds and NosCore grants them each time a floor is entered

### Cards on pets and partners

Have a pet and a partner beside you. The Wild Keeper's Bear Spirit raises the maximum HP and MP of
everyone it reaches by 10%.

- [ ] Put on a costume with +4000 maximum HP and MP (4292), then `$Buff 155` (+10%): the maximum rises by a tenth of what it was
      without the costume, not by a tenth of the 4000 as well. The same for a partner under a flat and a percentage card
- [ ] Take the weapon of a magic partner off: its window shows a hit rate of 0, and 70 with a weapon
- [ ] Cast Bear Spirit: the maximum HP of the pet and of the partner goes up by 10%, in the bars beside
      yours and in the pet window; it goes back when the card ends
- [ ] Let a pet be poisoned: its bar beside yours goes down with each pulse, without a hit in between
- [ ] A pet under a card that stops recovery (Heartache) no longer regains HP on its own while you rest
- [ ] Give a partner a specialist card whose skill shortens cooldowns (Tiger Power): its other skills are
      ready sooner, and the icons of the partner's bar count down that shorter time
- [ ] Under a card that changes what skills cost, a pet's or partner's MP goes down by the changed amount
- [ ] Put a card that lengthens cooldowns on a monster: it uses its skills less often

### NosMate trainers

`$CreateItem 2079` gives a NosMate Trainer (a level 1 trainer) and `$CreateItem 2129` a Strong NosMate
Trainer (level 30). The Pirate, Scary, Rudolph's and Samurai trainers (2321, 2323, 2328, 2477) and the
Bushi Scarecrow (2478) work the same way.

- [ ] Use a trainer outside your Miniland: "Training is only possible in the Miniland." shows and the
      item stays
- [ ] Use it in your own Miniland with a pet in the team: the item is used up and the trainer stands
      two cells beside you
- [ ] Order the pet onto the trainer: now and then "<pet> ...'s attack level increased:" shows and the
      attack level on the pet's page rises by one, up to +10
- [ ] Let the trainer hit the pet: now and then "<pet> ...'s defence level increased:" shows and the
      defence level rises by one, up to +10
- [ ] A partner fighting the trainer never gains a level
- [ ] Select the trainer while it is hit, by yourself too: its MP goes down and its HP stays full
- [ ] Let the trainer knock out the pet of the team: it lies there for two seconds and gets up with half its HP, no
      Seeds of Power are used and nothing is said
- [ ] Let it knock out a pet that lives in the Miniland and is not in the team: it is back on its spot with half its HP

### Pets and partners changing the team

- [ ] In the Miniland open the character window and let another partner join: its page says "Company" and the page of
      the one it replaced no longer does
- [ ] Set `"OwnerBlessingCardId"` to 840 on a pet of yours (Golden Gloopy Cake, 709, has it already) and let it join:
      "You are under the effect of ..." shows. Send it back, or let another pet join: "Buff lifted: ..." shows and the
      icon goes

### Taking a pet out of a bead

- [ ] In your Miniland use a filled pet bead (`$CreateItem 4200`) and confirm: the chat says "Congratulations! You have a
      new party member: ..." and a window says "Pet is coming out of the bead."; its page shows 3000 loyalty
- [ ] Put the pet of the team in an empty bead while it blesses you: "Buff lifted: ..." shows

### Logging out while a pet is down

- [ ] With automatic revival on and Seeds of Power held, let a monster knock the pet out, log out and back in within
      three minutes: the pet stands beside you with 1 HP and heals from there
- [ ] Do the same but go to your Miniland instead: it gets up there with 1 HP. Going to any other map leaves it down
      until its three minutes are over
- [ ] With automatic revival off, let the pet be knocked out and go to the Miniland: it has about half its HP
- [ ] A pet with a higher attack level hits an ordinary monster harder than before
- [ ] Not verifiable yet: how often a hit should raise a level. The item texts only say "a certain
      chance", and NosCore uses 10 %

### Specialist Partner Card Holder

`$CreateItem 4801` gives the holder; have a partner in the team wearing a partner specialist card.

- [ ] Click the partner, double-click the holder and confirm: "Do you want to put the Specialist Partner Card into a
      Card Holder?" shows; confirm it and "You have put the Specialist Partner Card into a Card Holder." shows, and the
      partner's equipment page no longer shows the card
- [ ] With the partner transformed, the holder answers "You cannot put Specialist Cards in the Card Holder while
      the transformation is in progress." and the card stays
- [ ] With no partner selected, or a partner without a card: "No Specialist Card equipped."
- [ ] Double-click the filled holder and confirm "Do you want to remove the Specialist Partner Card from the Card
      Holder?": the card is back in the bag with its level and upgrade, the holder is gone and "You took the Specialist
      Partner Card out of the Card Holder." shows

### Partner specialist side effect

Have a partner in the team wearing a partner specialist card.

- [ ] Press the specialist button on the partner's portrait, wait for the transformation, then press it again:
      "Duration of transformation side effects: 10 seconds" shows in red and the button greys out
- [ ] 10 seconds later "The side effects of transformation have vanished." shows in red and the button is lit
      again
- [ ] Give the partner a card with one of its own skills, then transform it or turn it back: the icon beside its
      portrait goes
- [ ] Press the button without a partner in the team, then with a partner that wears no card: the middle of the screen
      and the chat in red say what is missing

### A transformed partner while its owner rides, and when it falls

- [ ] Transform a partner (4807), cast its second and third skills and mount: its skill bar goes, and the icons beside
      its portrait stay
- [ ] Get off: the bar is back, the two skills show the rest of their cooldown and light up when it ends, and the icons
      whose time is not up are still there
- [ ] Hold a partner Guardian Angel (2329) and let the transformed partner fall: it is back a moment later, still
      transformed, with its skill bar
- [ ] Do the same with 5 Seeds of Power instead: three minutes later it is back transformed, with half its HP
- [ ] Without either, it goes home, and the side effect line shows
- [ ] With the Seeds of Power, the fallen partner's body lies on the map and disappears before the revival: two minutes
      after the fall for Bob (317), nearly three for a Chicken (333)
- [ ] Cast a pet's and a partner's skill with a long cooldown in a raid and leave the raid: both light up on the map
      outside. Walking through an ordinary portal instead leaves them cooling down

### What others see on a character and a partner

- [ ] Character A wears a visible title and stands on a map; character B enters that map: B sees A's title
      under A's name, not only characters who arrive after B
- [ ] Use a title item whose effect gives a stat, then turn its effect on in the title window: the
      stat window shows the bonus at once. Turn the effect off: the bonus goes. Turning only the
      title's visibility on or off leaves the stats alone
- [ ] Turn on the effect of a title that raises the movement speed (item 13068, +2): the character walks
      faster at once, still does after a map change and a new login, and slows down when the effect is off
- [ ] A second client on the map while A uses a title item: B's title window does not change
- [ ] Transform a partner wearing a partner specialist card (Foxy, card 4807): the name under the partner
      becomes the card's name ("Foxy"); a second player entering the map sees the same; turning the partner
      back shows its own name again
- [ ] With the partner transformed, open its page (P): nothing else changes on the page
- [ ] Right-click a costume that binds when worn and one that cannot be traded: the first says it can be
      traded until equipped, the second says it cannot be traded

### Seen the same by who stood by and who comes later

`SeenAlikeCheck` compares, after every end-to-end scenario, what two players on one map were told about a third;
`SeenByOthersTests` changes one thing after another in front of someone who stays and someone who leaves and comes back.

- [ ] Change A's reputation icon (`$SetReputation`), hair, gender and class in turn while B watches: the change shows
      and no summon circle plays under A. A card's effect, a shop sign or hiding stay as they were
- [ ] A gains reputation without reaching the next icon: no `in` is written to B
- [ ] A sits, falls and is revived on the spot: B sees A standing
- [ ] A opens a raid team with others: no party number shows on them, for B or for someone who arrives later
- [ ] A makes a pet and a partner sit: B, entering the map, sees both sitting. A leaves the map with them: they arrive standing
- [ ] A pet, a partner and a monster bear a card with a lasting effect: B, entering the map, sees the effect on each

### Ordering NosMates

Have a pet and a partner out, and a second client on the same map watching.

- [ ] Order the pet to a free cell a few steps away: it walks there on your screen and on the
      second client's, and stays there until you walk
- [ ] Order the pet and the partner together: both walk, each to its own cell
- [ ] Walk far away from the pet, so that it has a long way to catch up, then order it across the map: it walks
  every cell without stopping, and a second player sees it at the same place
- [ ] Walk after ordering: both NosMates come back to your side
- [ ] Order the pet onto a wall or into water: it does not move on the second client's screen
- [ ] Become invisible (`$Invisible`) with a pet and a transformed partner out: both leave the map on both clients and
      their skill bars go. Become visible again: both are back beside you with their bars, still under their cards
- [ ] Send the pet back to the Miniland, then try to order it from the party panel: nothing
      happens
- [ ] Become visible again and take the pet back out with you, then make it talk: a speech
      bubble with your sentence shows over the pet on both screens, and the sentence is not cut
      at its first space
- [ ] With the pet beside a monster, attack the monster: the pet joins in and hits it, the
      damage number shows on both screens and the monster's bar drops; this works the same with
      a pet that has no skill of its own (a Chicken, 333)
- [ ] The pet's `su` lines read skill 0, animation 11, the pet's own basic cooldown and its own
      hit effect: 14 and 0 for a pet like vnum 709, 12 and 200 for vnum 9
- [ ] With a pet that has skills of its own (an Otter, 683), let it fight a while without
      touching its skill bar: none of its skills plays, its MP does not drop and no slot of its
      bar greys out
- [ ] The pet hits no faster than its basic cooldown, however often the client sends it in
- [ ] Kill a monster with the pet's help: it collapses as it does from your own hits, and what
      falls is what an ordinary kill of the same monster on the same map drops (drops are rolled,
      so compare a few kills)
- [ ] Select a monster across the map: the pet does not hit it from where it stands
- [ ] Send the pet at another player or at an NPC: nothing happens
- [ ] In a time-space with an escort whose kind has no attack skill (a guard, vnum 320), attack a
      monster: the escort hits it with skill 0 and animation 11 too
- [ ] In `timespace-407`, lead the first companion (vnum 503) into a fight: it strikes from afar with
      its own spell (skill 532), as it does before it joins you, not with a plain blow (skill 0)
- [ ] Keep a monster selected near all three companions: each strikes it about once a second, not once every two
- [ ] There, the blows it takes from a level 75 monster go up by 375 against before, critical or not

### A partner's card for more gold

Have a partner in the team transformed with Specialist Partner Card 4821, whose third skill Thunderous Anchor
gives the partner Plunder for 30 seconds (30% chance).

- [ ] Pick up gold while the partner holds Plunder: the chat line names the amount and what was added, 10% at
      skill rank F up to 40% at rank S, and your gold goes up by both
- [ ] Pick up gold once Plunder has ended, or after sending the partner away: nothing is added

### A NosMate knocked out

`/mnt/project-files/partner-skills/scene.sh` (stop the stack first) puts a Baby Dander that hits
hard next to your partner, a partner card on the partner and `SEEDS` Seeds of Power (default 7)
in the Main bag; `SPEED=10` lets the Dander walk to the partner.

- [ ] Transform the partner and hit the Dander with a partner skill: the Dander turns on the
      partner and hits it, and its HP in the party panel drops
- [ ] Order a pet at the Dander standing next to it: the Dander hits the pet back, and the blow
      that takes its last HP shows it falling rather than standing on at zero
- [ ] The round button at the lower left of the pet's and of the partner's portrait is coloured while its revival after
      death is on and grey while off. Each click switches it, only that one changes, and it is the same after a relog
- [ ] Create a character: both revivals, the mouse aim lock and quick get up are on
- [ ] With "Partner: revive after death" switched off in the game options, let the Dander knock
      the partner out: "NosMate dead: It has returned to your Miniland." shows, the seeds stay in
      the bag and the partner leaves the team panel
- [ ] Switch it on for the checks below. With 5 or more Seeds of Power, let the Dander knock the partner out: it leaves the map, five
      seeds are gone, "5 Seeds of Power used" and "NosMate dead: it will come back in 3 minutes"
      show, the partner is turned back and its skill bar goes away
- [ ] Wait 3 minutes: the partner is back at your side with full HP and MP
- [ ] With fewer than 5 seeds: "NosMate dead: It has returned to your Miniland because you don't
      have any Seeds of Power.", the partner leaves the team panel and is found in the Miniland

### Worn amulet effect

- [ ] Put on Phantom's Amulet (`$CreateItem 332`): a coloured effect plays around you right away
      and again every five seconds, and a second player on the map sees it on you too
- [ ] Hero's Amulet of Fire (`$CreateItem 4503`) and Mystical Glacier Stone (4504) glow differently on a swordsman, an
      archer and a magician; a martial artist keeps one of the three
- [ ] Take the amulet off: the effect stops
- [ ] Wear it, change map and relog: the effect carries on
- [ ] An amulet with no effect of its own (an Amulet of Reinforcement) plays nothing
- [ ] While dead, nothing plays; it comes back after revival

### Wing and Amulet of Return

- [ ] Away from the village, use a Wing of Return (`$CreateItem 2070`): it asks "Do you want to
      save your position and return to the village?"
- [ ] Confirm: after the five-second bar you land on your place of revival, and the wing is gone
- [ ] Use an Amulet of Return (`$CreateItem 2071`): it asks "Would you like to return to the place
      <map> (x, y)?" naming where you used the wing; Confirm, and after the bar you are back there and
      the amulet is gone
- [ ] With no point of return saved, the amulet says "You have not chosen a point of return."
      and stays in the inventory
- [ ] Use a wing somewhere else and Cancel: you still go to the place of revival and the wing is
      gone, but the amulet brings you back to the old point
- [ ] Inside a time-space or raid, either item says it cannot be used here
- [ ] Save a point in Act 5 (or take one a team mate shares there), then use the amulet in NosVille:
      it says it cannot be used here; from an Act 5 map it brings you to that point
- [ ] After a re-parse, save a point in Moritius (2628), then use the amulet from NosVille at champion level 0: "You
      cannot go back to the point of return." and the amulet stays. At champion level 10 it carries you there
- [ ] After a re-parse, save a point in the Oasis (map 261), then use the amulet in NosVille: it brings you back to 261.
      A fall in the Oasis still revives you in the Oasis
- [ ] Relog after using a wing: the amulet still knows the point of return
- [ ] Use a wing, then walk during the bar: the bar stops and you stay where you are, with the
      wing still in the inventory
- [ ] Use a wing while a monster is hitting you: the client drops the bar on the hit, sends no
      follow-up, and you stay with the wing
- [ ] Use a Wing of Return (Desert) (`$CreateItem 2384`) in NosVille: it says it cannot be used here.
      An ordinary Wing of Return says the same in the desert (`$Teleport 170 88 60`).
      In the desert (around Mortaz Desert Port) it asks "Do you want to save your position and return to the
      desert village?" and lands you on the desert's place of revival, and the Amulet of Return brings you back from an Act 5 map
- [ ] After a re-parse, use a Wing of Return in Cylloan (map 228): you stay in Cylloan. Fall on map 2553, off the
      desert, and decline the revival: you wake up in the desert's place of revival, not in NosVille
- [ ] Use Fafnir's Bugle (`$CreateItem 2611`) away from the village: it behaves like a Wing of
      Return but stays in the inventory afterwards

### Sunset Teleport

- [ ] After updating the database and rerunning the MapTypes import, use Sunset Teleport
      (`$CreateItem 2188`) on map 20. A five-second bar starts without a question. Stay still
      and check that you arrive on Sunset Cliff (map 98, 15/24) and one teleport is gone.
- [ ] Save a return point on map 20 with a Wing of Return. Use Sunset Teleport, then use an
      Amulet of Return on Sunset Cliff (map 98). It should still point to the saved cell on map 20.
- [ ] Walk during the bar. The character stays on the current map and keeps the teleport.

### Reputation shop equipment

- [ ] Buy a piece of equipment priced in reputation (the "Honourable" weapons of the Reputation Shop)
      and open its info: it has a rarity from 1 to 7, different from one purchase to the next. Equipment
      bought with gold keeps rarity 0

### NPC services need the NPC

NPC menus, shops, the bank, the NosBazaar and the upgrade windows only answer while the character
stands within 5 cells of the NPC whose dialog was opened, on the same map. Windows opened by an item
(savings book, NosBazaar medal) work anywhere on the map they were opened on.

- [ ] Click a shop-only NPC (no dialog), buy an item and sell one back: both go through. With a
      packet logger, the purchase answers `gold`, then `ivn`, then `s_memoi 0 117 0`
- [ ] Click a shop NPC whose dialog offers the shop, pick the shop and buy, then sell the item back:
      both go through
- [ ] Click a teleporter NPC from right next to it and pick a destination: the teleport and the fare
      behave as under "NPC teleporters"
- [ ] Open the Cuarry Bank window at the Representative, walk away and deposit: no gold moves; open it
      with the savings book anywhere and deposit: the deposit goes through
- [ ] In the NosBazaar, search by each sub-category with a matching item on sale: costume weapons and wings,
      costumes for one gender, mini pets, fairy beads (under Fairy), partner card holders by attack type, titles
      and fish are all found. A champion level band lists champion gear only, a normal one never does; the
      level of a shell and the stars of a pet in its bead narrow the list
- [ ] Open the NosBazaar at its NPC, walk away and search, list or buy: nothing happens; with a medal,
      the NosBazaar skill opens a working NosBazaar away from any NPC
- [ ] Sit down and open the NosBazaar with a medal: the character stands up
- [ ] Fill the Main tab, with one stack that is not full, and list part of that stack: withdrawing it,
      or buying the same item from another player, fills the stack without an empty slot
- [ ] Open the NosBazaar, stop the master server and search: after about ten seconds "Sorry, this is
      currently unavailable." shows and the character stays online; search again: it shows at once;
      start the master again and search a few seconds later: the listings show
- [ ] Open an upgrade window (equipment upgrade, specialist upgrade, cellon) at its NPC and upgrade:
      it works; walk away first: nothing is consumed
- [ ] Open a private shop on one character, stand next to it with another and buy: it works
- [ ] Respawn point: the NPC's question still appears and confirming saves the point (see
      "Respawn point")
- [ ] Change map with a shop or bank window still open and use it: nothing happens until an NPC is
      clicked again

### Parcels and private shops

- [ ] Two players open the same private shop; the first buys a whole stack, then the second buys it from
      their open window: "That item has already been sold." shows and the stack leaves their window. When some
      are left but fewer than asked: "The remaining items are insufficient." and the window shows the new amount
- [ ] Get three notes, delete the first, restart the master server while staying in the world: the
      other two still open under their own title, and deleting one removes that one
- [ ] `$Gift 1012 5 0 0 <your name>`: chat shows "Gift has been delivered." and, once, "A new
      parcel has arrived." in yellow; the parcel icon lights up
- [ ] Take that parcel: "Parcel received >> Seed of Power x 5" shows in red as the item lands
- [ ] Take a parcel with one click: the item lands, "Parcel received" shows once in the chat,
      and the parcel leaves the list once, with no second line or flicker
- [ ] Send yourself three gifts in a row, then open the parcel window: each is listed once, and
      taking each one puts exactly that item in the inventory and removes only that parcel
- [ ] Take a parcel's item with the inventory window open: the item appears in its slot at once,
      without a relog
- [ ] With the main inventory full, take a parcel: the "Your inventory is full!" window opens,
      the parcel stays in the list, and taking it again after freeing a slot delivers it
- [ ] Send a note to a character that is online: the note icon lights up for them at once, the
      note is in their received box, and the sender has it in the sent box
- [ ] Send a note to a character that is offline: it is in their box when they next log in
- [ ] With `CREATE FUNCTION no_mail() RETURNS trigger LANGUAGE plpgsql AS 'BEGIN RAISE EXCEPTION ''no''; END'` and
      `CREATE TRIGGER no_mail BEFORE INSERT ON "Mail" FOR EACH ROW EXECUTE FUNCTION no_mail()` in the database, send a
      note: "Sorry, this is currently unavailable." shows, "Note has been sent." does not. Drop the trigger again
- [ ] Open a received note: its text shows, and it is marked read after a relog
- [ ] Send a gift: the receiver gets one parcel and the sender finds the gift in the sent box, not
      the receiver
- [ ] The Postbox lists that gift under Sent with the receiver's name as Recipient, and the receiver sees
      the sender's name as Sender
- [ ] With the bag full, kill a boss or an elite monster: its item arrives as a parcel from NOSTALE, and
      nothing is added under Sent
- [ ] Delete a parcel and a note from the post box: each disappears and stays gone after a relog
- [ ] Get a note, use the Renaming Card and pick a new name: the note is still in the inbox, and deleting it
      takes it off the list at once
- [ ] Restart the master server with parcels waiting, then log in at once: every parcel is listed
- [ ] With the main inventory full, stop the master server, then win an item that goes straight to the
      bag (an elite monster's loot, for one) and start the master server again: within a minute "A new
      parcel has arrived." shows and the item is listed once, without a relog
- [ ] Add a `MallDelivery` row for your character, stop the master server, then open and close the NosMall: the thanks
      for the purchase show. Start the master server again: within a minute the item is listed once as a parcel from
      NOSMALL, and opening the NosMall again sends nothing more
- [ ] With a packet logger, gift yourself a Seed of Power (1012), a material from the Etc bag and a
      piece of equipment, then open the parcel window: each `parcel 1 …` line ends with the bag the
      item goes to, 1, 2 and 0
- [ ] `$SetReputation` above the current value shows "Reputation increased: +N" in green, below it
      "Reputation reduced: -N" in red, with N the difference; the same value shows nothing
- [ ] Give a player `$SetGold` up to the gold cap and have them open a private shop; buying from
      it shows the client's "Trade failed because shop owner has too much money." and no gold moves
- [ ] Put an item that can be traded but not sold to an NPC (Altair's Heart, 1250) in a private
      shop and open it: chat shows "You have items that cannot be sold in your shop!" in red, the
      shop window closes and no shop sign appears; the same shop with a Small Health Potion opens
- [ ] Open a private shop, say something in the chat, then press Close Shop and Confirm: the chat
      line shows, the shop sign leaves the map and the character stands up
- [ ] With a private shop open, drop an item, open a warehouse or use the upgrade window: nothing
      happens; a second character asking the owner to trade is refused
- [ ] Have a monster hit a player whose private shop is open: the shop sign leaves the map and the
      owner stands up
- [ ] Have a monster hit either side of an open trade: both trade windows close and nothing changes
      hands

### NosMall deliveries

Nothing in NosCore writes a NosMall delivery yet; for a test, add a `MallDelivery` row with a new `Id`,
the character's `CharacterId`, `VNum` 1012, `Amount` 3, any `CreatedAt` and an empty `DeliveredAt`.

- [ ] Log in: the client sends `mall`, the NosMall thank-you message names the Seed of Power, "A new
      parcel has arrived." shows once in yellow, the parcel window lists it from NOSMALL and the
      row's `DeliveredAt` is set
- [ ] Take the parcel: three Seeds of Power land in the inventory
- [ ] Change map so the client sends `mall` again: nothing new arrives and no second parcel is listed

### Buying from a private shop

- [ ] Open a private shop with a stack of 3 and a single item; from another character, buy 2 of the
      stack: the buyer gets 2, the owner keeps 1 in the same slot and receives the gold
- [ ] Buy the last item of the shop: the shop closes on the owner's side and for everyone around
- [ ] Sell a weapon with shell options from a private shop: after buying, the buyer's weapon shows the
      same options, and still does after both characters log out and back in
- [ ] Log out and back in on both characters after a sale: the bought item, the rest of the stack and
      the gold are kept, and neither character loses an item or reports a save error in the server log
- [ ] Two buyers press buy on the same stack at once: one gets it, the other's shop window updates
      and nothing is charged to them
- [ ] Close the shop, open it again, then click the owner from another character: the item list
      opens once
- [ ] With a shop open, take a portal or log out: the shop disappears for everyone around

### Cuarry Bank

The packet trace has no Cuarry Bank Representative on any map yet; for a test, add a `MapNpc` row with
VNum 2692 and Dialog 535 (bank) or 536 (VIP services, savings book) next to the character. Items
are easiest to use from the quick bar: a `QuicklistEntry` with Type 0, IconType = pocket and
IconVNum = slot puts an inventory slot on it.

- [ ] Talk to the Cuarry Bank Representative and pick "Use Bank Facilities": the Bank window opens
      with the credit rating and fee of the character's reputation (Red Elite: "Gold 1", "Fee 66,000"),
      the gold in custody and the gold carried
- [ ] Deposit 1500: the question reads "Do you want to deposit 1500,000 Gold?"; Confirm moves
      1 500 000 gold from "Gold in possession" to "Gold in custody" and the log shows "You deposit"
      and "Balance" lines; Cancel moves nothing
- [ ] Withdraw 500: the question quotes the fee; Confirm adds 500 000 minus the fee to the gold
      carried and logs "You withdraw ... (Fee: ...)"
- [ ] Withdraw with less gold carried than the fee: "You don't have enough Gold to pay the fee." and
      nothing moves; withdrawing past the gold cap: "You have exceeded the amount of Gold you may carry."
- [ ] With a private shop open, "Use Bank Facilities" answers "You cannot use the bank services while
      you have a private shop open."
- [ ] Open the Bank window first, then a private shop, and deposit: the same line shows and no gold moves
- [ ] Log out and back in: both balances are kept
- [ ] Use a Cuarry Bank VIP Medal (5838, 10 days; 5839, 30 days): the chat shows "Cuarry Bank VIP
      Medal (10 Days) effect activated" and the medal is used up; the Bank window then reads "VIP" with
      "Fee 0", and a withdrawal logs "(Fee: 0 Gold)" and charges nothing. A second medal is not used
      while the first is active
- [ ] With the Representative on Dialog 536, "Create Savings Book" gives one Cuarry Bank Savings Book
      ("You have received: 1x Cuarry Bank Savings Book"); asking again while holding one
      gives nothing and shows "You've already received it."
- [ ] Use the savings book anywhere: the Bank window opens without the deposit and withdraw buttons and
      logs the "Balance" line; the book is kept
- [ ] Close the Bank window with its X: nothing is logged as a decoding error on the server
- [ ] Without opening the bank first, open a trade with a second client and type an amount in the
      **B** (bank) field: it takes amounts up to the bank balance, and the line above it shows the
      character's credit rating and fee as the Bank window does (the fee written with thousands
      separators); the trade then moves that bank gold

### NosBazaar search

- [ ] List a weapon, an armour, a hat, a ring, a potion and a snack from one character, then
      open the NosBazaar on another
- [ ] Each category tab (Weapon, Armour, Equipment, Jewellery, Main, Usable) shows only its items
- [ ] Weapon and armour: the class drop-down, the level band (1-10 ... 81-90, Heroic), rarity and
      upgrade each narrow the list; Equipment and Jewellery: the slot drop-down picks the slot
- [ ] Searching an item by name shows only that item; searching with no name never empties the window
- [ ] List a Seed of Power, then search "Seed", a name several items share: the Seed of Power
      listing shows, not only listings of the first item the name matches
- [ ] With more than 50 listings, page 2 continues the price order of page 1 instead of repeating it
- [ ] Listings come in item-name order (in the client's language), then by the chosen price or
      amount order (the amount is what is left, as the list shows); an expired or sold-out listing does not show; the last page holds only the
      remainder
- [ ] With a medal and more than 30 listings, the Administration tab pages through every one of them,
      oldest first, and choosing a status lists only those, starting from page 1
- [ ] List a pet bead holding a pet, a partner bead holding a partner and an empty pet bead: the
      buy list and the seller's "My listings" show "[pet name] Pet Bead", "[partner name] Partner
      Bead" and a plain "Pet Bead"
- [ ] Right-click a filled pet bead in the inventory: the info window shows "<pet> In Custody", its
      level, 0 % experience, its star rating and its attack and defence levels; a partner bead shows
      no rating and an empty bead only its name

### NosBazaar buying and collecting

- [ ] List 50 of a 99 stack: the listing shows 50 and the seller keeps 49 in the same slot
- [ ] With less gold than the listing fee, list an item: "You don't have enough Gold to pay the
      listing fee." appears and the item stays in the bag
- [ ] List an item for 1 000 000 gold with a NosMerchant medal, once for 1 day and once for 30: the form shows a
      fee of 500 and of 15 000, and exactly that leaves the purse
- [ ] Without a medal, list one piece for 2 000 000 gold: it is accepted for a fee of 10 000
- [ ] Buy 3 of a 10 listing from another character: the buyer gets exactly 3, pays 3 x the price,
      and the seller's "My listings" shows 3 sold
- [ ] Buy from a listing while its seller is online anywhere, even on another channel: the seller's
      chat shows the green line "You have sold 3x [item] in the NosBazaar"
- [ ] Collect a listing that sold out: the chat names the gold only, with no "[item] x 0" line. Take back an unsold
      one: the item is named with its amount, then 0 gold
- [ ] Buy an item into a bag with free slots: the item lands in the first free slot, the gold drops,
      the "bought" line names the item and amount, and the result window names that slot; the
      listing refreshes on its own
- [ ] Buy the whole remaining listing: the buyer gets the item and is charged once; the seller's
      listing turns to sold out instead of disappearing
- [ ] The seller collects a partly sold listing: the "Complete sale" window's sale fee is 5 % of the
      sold part, rounded up (none with a medal), also above 655 340 gold, and exactly its total is added and the unsold rest comes back to the inventory; collecting again shows nothing
- [ ] After confirming that collection, a "Received" window names the item and shows its unit price,
      sold / listed quantity, sale fee and total
- [ ] With the gold nearly at its limit, take back a listing nothing was sold from: the item returns; one whose
      sales no longer fit answers with the maximum-gold line and stays listed
- [ ] The seller collects a sold-out listing priced above 330 000: the gold received is the price
      minus 5 %
- [ ] Change the price of a listing, then buy it from a window opened before the change: the buyer
      sees "The offer has been updated" and nothing is charged
- [ ] In the Administration tab press Change and keep the price, then ask for more than 2 000 000 without a medal: the
      first is confirmed, the second refused with the limit, and your listings stay on screen both times
- [ ] Let a NosMerchant medal run out with the NosBazaar open and list an item: "Your NosMerchant Medal has expired. Close
      the NosBazaar menu and open it again." and the item and the gold stay
- [ ] Two buyers press Buy at the same moment on a stack that holds enough for both: both get their items
- [ ] A listing whose usage time has run out (an item listed before this rule existed): buying it
      shows "The offer has been updated" and nothing is charged
- [ ] Log out and back in on both characters: the bought item, the returned rest and the gold are kept
- [ ] Buy from the NosBazaar, then stop the world server without logging out: after a restart the
      buyer has the item and was charged, and the seller can collect the sale
- [ ] List an item, then stop the world server right away: after a restart the item is either listed
      and gone from the inventory, or still in the inventory and not listed, never both
- [ ] Two characters on different channels buy from the same listing while the seller collects it:
      the seller is paid once for every item a buyer received, and the rest comes back
- [ ] Let a listing expire unsold: "My listings" shows it as expired with the time left before it is
      deleted (7 days, 30 with a medal); it can still be collected until then, and is gone from the
      list and the database a minute after that time passes
- [ ] Buy a listing from a window opened before it expired: the buyer sees "The offer has been
      updated" and nothing is charged

### Production

Recipes come from the parser, so re-run it on an existing database first. Malcolm Mix, the
NosVille alchemist, makes potions.

- [ ] Use Shop, then the Combine tab: the product list shows the potions he makes
- [ ] Click Small Health Potion: the material list shows 3 Empty Bottles, 5 Magic Potions,
      10 Herbs and 5 Red Fruits
- [ ] With those materials, press Produce and confirm: the progress bar fills, then
      "[Small Health Potion] has been produced." pops up, 10 Small Health Potions appear, the
      materials are gone, and the production effect plays. The centre of the screen also shows
      "You have produced: [Small Health Potion]"
- [ ] In Cylloan (map 228, 39/102), press Use Shop in the Priest of Transformation's talk: his production
      list opens
- [ ] With one material short, produce again: "Raw materials missing." appears and nothing is
      taken
- [ ] Walk away from him and produce with the window still open: nothing happens
- [ ] Fill the Main pocket so that the only free room would come from exact material stacks (e.g.
      exactly 3 Empty Bottles in one slot), then produce: it works, and the potions land in a slot
      the used-up materials left
- [ ] Fill it so that no material stack is used up, then produce: "Not enough space" appears and
      nothing is taken

At Elias's weapon shop in Desert Eagle City, open the Combine tab.

- [ ] Make Kertos' Fang (4913) from materials a few times. Each dagger has upgrade +0 and a
      rarity from 1 to 7. The rarity can differ between crafts. Check that the production
      notice and the item in the Equip pocket agree.
- [ ] Make armour (4919) the same way. Inspect it, log out and back in, then check that its
      rarity, upgrade and defence are unchanged.

The Shell Master in NosVille makes shell powder: a shell of rarity 1-3, 4-5, 6 or 7 gives 3, 3, 20 or 60 powder.

- [ ] Use Shop, then the bag tab: choose a powder and drag a shell of its rarity into the material slot. The slot
      takes it, Produce gives the powder, and that shell is gone while the others stay
- [ ] Drag a shell of another rarity: the slot does not take it

### Production scrolls

A parse stores what every production item lists (tools, recipes, parchments, blueprints, tokens).
The Consumables Recipe (1241) makes Attack Potions from itself, 5 Empty Bottles, 5 Magic Potions,
5 Orichalcum and 5 Apples.

- [ ] Carry scrolls 9564 and 13298, use 13298 and click the Dragon Gem: it asks for one coin (13301), not for the
      materials of 9564
- [ ] Double-click the scroll in the Main pocket, away from any NPC: the Combine window opens
      with the scroll's products, and a Produce (Loop) button
- [ ] Click Attack Potion: the material list shows the scroll, Empty Bottles, Magic Potions,
      Orichalcum and Apples
- [ ] Press Produce and confirm: after the bar, "[Attack Potion] has been produced." pops up,
      the potion appears, the materials are gone and one scroll is used up
- [ ] Production Tools for Swordsmen (1039) lists eight weapons and armours; Production Tools for
      Adventurers (1035) lists five items, among them the Refined Gold Necklace quest 1516 asks for
- [ ] With a free Equip slot, use Production Tools for Swordsmen to make a Bronze Sword (22).
      One tool, 30 Dona River Sand (1027) and 32 Normal Metal (2035) are used up. Inspect the
      sword in the bag and check that it has rarity 0 and upgrade +0.
- [ ] Hold two Simple Gold Necklaces and put the second one in the window for the Refined Gold Necklace: the
      second one is used up and the first stays
- [ ] With quest 1516 running, produce the Refined Gold Necklace from the tools, a Simple Gold
      Necklace and 14 Dona River Sand: the quest objective completes
- [ ] Malcolm Mix in NosVille (Use Shop, then the production tab) lists 20 products, the last two the
      Alchemist's Bag and Cella Powder; the bag takes 99 Dona River Sand, 30 of item 1016 and 10 of
      item 5987 and can be produced
- [ ] Malcolm Mix's Cella Powder asks for 140 Gillion Stones and gives 999 Cella Powder at once
- [ ] Any Raid Token of the Act 1-3 family (Mother Cuby to Massive Slade, or the Act 1-3 Token)
      opens the same list
- [ ] Orc Loa Weapons Production Scroll (5751): "Keep options" and "Random options" stand in place of
      Produce. Both give a piece of rarity 1 to 8 without its upgrade level. Keep carries the shell, its
      upgrades and the runes over; Random rolls new shell effects and drops the rest
- [ ] Do the same with a piece that has no shell effects: "Equipment to be sacrificed must have options to
      be able to start production.", and nothing is spent
- [ ] The scrolls that make champion gear from level 85 gear (5885, 5886, 5887) keep the Produce button

### NPC exchanges

The supply officers of Desert Eagle City trade Robber Gang coins for gear: Jamal takes Gold
Coins (1872), Ulman Silver Coins (1873) and Aaron Copper Coins (1874).

- [ ] Talk to Supply Officer Jamal and pick Exchange Coins: the Exchange window opens with the
      Desert Robbers' gear he trades for
- [ ] Click Robber Gang's Golden Tunic: Required shows 25 Gold Coins
- [ ] With 25 or more Gold Coins, press Exchange and Confirm: "[Robber Gang's Golden Tunic] has
      been produced." pops up, the tunic is in the Equip pocket and 25 coins are gone
- [ ] With fewer than 25 coins, press Exchange: the client answers "Too few coins." itself and
      sends nothing

### Base camps

- [ ] In Glacernon, two angels double-click an Angel Base Flag (1446) at the same moment: one camp stands, and the other
      player is asked whether to build theirs after removing the last one, with their flag still in the bag
- [ ] Restart the channel: the same one camp stands

### Campfires and the Ice Machine

- [ ] Run the parser again and restart the world server. Check that the existing production and
      exchange windows still work and that each station lists each dish once
- [ ] `$CreateItem 1375` (Wood for a Small Campfire) and double-click it: one is used up and a
      Small Campfire appears where the character stands, for everyone on the map
- [ ] Wood for a Large Campfire (1376) puts up a Large Campfire and the Ice Machine (1437) an Ice
      Machine the same way
- [ ] Leave the map and come back within three minutes: the campfire is still there
- [ ] Watch the station lose five HP per second. At 907 HP it disappears after about 181 seconds
      for everyone on the map. Only the two campfires play the effect every five seconds
- [ ] Place a fresh small campfire, large campfire and Ice Machine for the following checks.
      Replace any station that expires before you finish using it
- [ ] Use Luinia of Restoration (2127) beside a campfire with no injured NPC nearby. The item
      stays in the bag. With an injured NPC beside it, only that NPC gains HP and one Luinia is used
- [ ] Talk to each station. Its three recipes appear immediately. Select each in order and check
      the quantities shown are 1, 50 and 30
- [ ] At the small campfire use 3 of 2115 and 10 of 2295 to make 50 of 2288. The progress bar
      lasts three seconds. Only then do the ingredients leave the bag and the food appear
- [ ] At the large campfire use 5 of 2117, 5 of 2118 and 22 of 2295 to make 30 of 2293
- [ ] Bring four batches of ingredients to the Ice Machine. Use 5 of 2294, 1 of 2307 and 5 of
      2308 to make 50 of 2303. The recipe window closes when the result appears. Confirm the
      result, talk to the same machine again and select 2303. Check the preview, make another
      50 and confirm the result
- [ ] Fill the pocket with no room to stack 2303. Leave two batches in the ingredient stacks
      so cooking cannot free a slot. Reopen the recipes at a live Ice Machine, select 2303 and
      press Produce. After the bar the inventory warning appears, the window closes and the
      ingredients remain
- [ ] Make room for the result, reopen the recipes at a live Ice Machine and leave the window
      open until the machine disappears. Select 2303 and start the bar. When it finishes
      the window closes silently. No food appears and no ingredients are lost

### NPC exchanges

The exchanges come from the parser, so re-run it on an existing database first. Scene:
`npc-exchanges/reset.sh` in the project files copies an NPC next to a level 60 swordsman holding
both Grenigas seal halves, 55 Draco's Claws and 100 Akamur Coupons.

- [ ] Priestess Serizad, Restoring the Seal, Restore Seal: both halves are gone, the Raid Seal of
      Grenigas is in the Main pocket and "You have received: 1x Raid Seal of Grenigas" shows
- [ ] Choose Restore Seal again without the halves: "You don't have enough ingredients." and nothing changes
- [ ] Great Magician Kan, Exchange Draco's Claws, Exchange for Gladiator SP/...: a swordsman gets
      the Gladiator card for 50 claws; an archer gets the Fire Cannoneer card, a mage the Volcano
      card, and a martial artist nothing
- [ ] Kan, Exchange for Ruby of Completion: 5 claws become one Ruby of Completion
- [ ] Felix Frost: Create Raid Seal takes 20 Seeds of Power, 20 Ice Cubes and 20 Ice Flowers;
      the Glacerus' Mane exchanges mirror Kan's with the Battle Monk, Scout and Tide Lord cards
      and the Sapphire of Completion
- [ ] Kan's Make the Raid Seal of Lord Draco takes 20 Seeds of Power, 20 Dona River Sand and 20
      Gillion Stones
- [ ] Akamur Merchant Military Engineer, Exchange Akamur Coupons: 5 coupons give 10 Ice Flower Oil,
      90 a Magical Camel, 300 a Magical Camel Box
- [ ] Sarakael: three Soul Slivers give three Cleansing Powder, five Seeds of Damnation two Raid
      Seals of Witch Laurena
- [ ] With the pocket full, an exchange keeps the materials and shows "Not enough space"
- [ ] Give the scene NPC dialog 464 to make it Eric, then Exchange Sweets, Exchange 10 Yellow
      Pumpkin Sweets for a Halloween Costume Scroll: 10 Yellow Pumpkin Sweets (Event) become one
      Halloween Costume Scroll (Event); the Black Pumpkin Sweets button does the same with Black
      Pumpkin Sweets (Event)
- [ ] Eric, the two 30-sweet buttons: 30 Yellow or 30 Black Pumpkin Sweets give one Raid Seal of
      Jack O'Lantern
- [ ] Eric with 9 Yellow Pumpkin Sweets: "You don't have enough ingredients." and the sweets stay
- [ ] Mimi Mentor (dialog 3), Exchange 'New Year': Here are the letters for HAPPY! takes one Happy
      (Event) and gives one Happy New Year Golden Box; the (10x) H.A.P.P.Y! button takes ten and
      gives ten boxes
- [ ] Mimi Mentor, I've collected the letters for 'New Year'! takes one NewYear (Event) and gives one
      Happy New Year Box; the (10x) N.E.W. Y.E.A.R! button takes ten and gives ten boxes
- [ ] Mimi Mentor with 9 Happy (Event), the (10x) button: "You don't have enough ingredients." and the words stay
- [ ] Mimi Mentor, I have the Gift Bags and Lucky Charms!: 5 Stolen Gift Bags (Event) and 5 Stolen
      Lucky Charms (Event) become one New Year's Gift Box (Event)
- [ ] Eric, Exchange Bags of Sweets, Yes, I want to swap it for the Raid Seal of Jack O'Lantern: one
      Bag of Sweets (Event) becomes a Raid Seal of Jack O'Lantern and the Halloween Blessing buff shows
- [ ] Give the scene NPC dialog 6 (Malcolm Mix), Halloween Event, I'll retrieve your Pumpkins: 10
      Pumpkins become Malcolm's Halloween Box; dialog 9 (Eva Energy) gives Eva's Halloween Box and
      dialog 10 (Soraya Style) Soraya's Halloween Box for the same button
- [ ] Malcolm Mix, Exchange Mooncakes: 20 Red Mooncakes become the Red Magical Fairy; Exchange Potato
      Monster Seedlings: 5 seedlings become a Thanksgiving Gift Box; Happy Easter: the Soul of Easter
      and one Red, Blue, Yellow and White Easter Egg become the Egg Fairy
- [ ] Eva Energy (dialog 9), Exchange for Seal: 3 Rice, 3 Chicken Drumsticks, 3 Bamboo and 20000 gold
      become a Raid Seal of Grasslin and the gold counter drops by 20000; with 19999 gold "Not enough
      gold" shows and nothing is taken
- [ ] Santa Claus (dialog 443), Exchange Cakes: each of the four buttons takes 30 Fresh Cream Cakes or
      30 Chocolate Cakes and gives the Sealed Christmas Vessel or Raid Seal of Snowman it names
- [ ] Santa Claus, Hunt evil Rudolphs, Exchange Reindeer Antlers: 3 Rudolph's Antlers become Santa's
      Big Gift Box
- [ ] Dialog 28 (Christmas): Exchange Winter Event Gift Box takes 5 Christmas Stockings, 5 Falling
      Stars and 5 Jingle Bells; Exchange Raid Seal of Snowman takes 8 of each

### The Act 8 to 10 maps

- [ ] The miniland entrance of Olorun Village (60, 120) leads to your miniland.
- [ ] These maps hold only the portals, NPCs and monsters the packet.txt places: with one that never visits them they are
      empty, also after running the parser over a database an earlier version filled.

### The ship to the Mortaz Desert

- [ ] Talk to the harbour sailor (dialog "Act 5 - The Joys of Sailing") and choose Go to Mortaz Desert
      Harbour, then "Yes, I want to go on board" in the two minutes before a five-minute mark: you are
      taken aboard the Ship (the map name is the Act 5 ship's), with the sailor on deck, no gold is taken,
      and you are told the ship leaves in 1 minute (or 2).
- [ ] Ask earlier than two minutes before a five-minute mark: you are told the ship has not returned yet
      and stay ashore.
- [ ] Aboard, the ship warns one minute, 30 seconds and 10 seconds before it leaves, then says it raises
      the anchor.
- [ ] Fall on the deck (`$Kill`) and choose the save point: you wake up there at once instead of lying on the deck
- [ ] Once the anchor is raised you land at the Mortaz Desert Port at (127, 47).
- [ ] Two players boarding for the same departure share one ship and see each other aboard.
- [ ] Talk to the sailor aboard and choose to leave the ship: you are back on the harbour you boarded from.
- [ ] A dead player cannot board.

### The ships to Moritius

- [ ] At the Mortaz Desert Port, talk to Propga (91, 68), choose Off to Moritius! and "Yes. (Free)": you are
      aboard The Mukrash with Propga and orc townsfolk on deck, and told you will be in Moritius in 60 seconds.
- [ ] At Port Alveus with the quest "Off to New Shores!" (6501) done, talk to Merchant Ben (50, 28), choose Travel
      to Port Moritius and "Yes. (Free)": you are aboard The Saint Maria and told you will be in Moritius in 90
      seconds. The client hides the line until that quest is done.
- [ ] The line counts down every ten seconds, then you land at Port Moritius near (7, 46).
- [ ] Reconnect during the crossing: you are back at the harbour you boarded from and can board again.
- [ ] In Olorun Village with quest 6626 held or done, choose Celestial Spire Ground Floor Entrance at the Orc
      Guardswoman (153, 84), whose destination the parser reads from a packet.txt that visits it: you stand on the first floor of the Celestial Spire. The client hides the line
      without that quest.
- [ ] Not verifiable yet: the way back with Perkichan at Port Moritius, whose arrival cells no recording shows.

### Daily quests from NPC dialogs

- [ ] At level 81 or more, open the Daily Quest page of Serizad, the Fire Alchemist, the Akamur
      military engineer or the camp construction NPC and choose "Yes, I understand.": one of that
      NPC's daily quests appears in the quest window.
- [ ] Ask the same NPC again while the quest is held: nothing new is handed out, and a yellow line says
      "Already completing same quest type."
- [ ] Finish the quest and ask again the same day: a yellow line says the daily quest is already done.
- [ ] Below level 81 the NPC answers that your level is too low.
- [ ] At level 92+, finish one of the quests under "Daily Quests" in the Act 8 town (such as "Food Shortage"): it can
      be taken again the next day. So can Astaroth's "Defeat Lazekiel!", and Martas's crystal delivery (quest 7633, Olorun Village)
      still ends with "The Magic of the Goddesses" and its raid seal the second time.
- [ ] Fortune-Teller Nuki's Accept Quest (level 60+) and Malcolm Mix's daily (level 20+) hand out one
      of their quests the same way.

### Quests from NPC dialog buttons

- [ ] Open the High Scores NPC's dialog, pick Low-level Score Quest and then "Level 1 - 10 Score Quest"
      at level 1 to 10: "Challenge it! Time-Space Stone Score!" (quest 900) appears in the quest window.
- [ ] At level 1 to 10, pick the "Level 11 - 20" band: a yellow chat line says "Your level is too low to
      continue." At level 11 to 20, pick the "Level 1 - 10" band: "Your level is too high to continue."
      Nothing is added either time.
- [ ] Pick the same band again after taking it: nothing new is handed out.
- [ ] Run the parser again first, so the dialog buttons are stored. Then open the dialog of an NPC that
      offers no score quest (a shopkeeper next to you) and send `n_run 3002 0` naming that NPC, and
      `n_run 201` naming it too: no quest is handed out, and the world log shows nothing at error level.
- [ ] In the same way, `n_run 17 0` and `n_run 16 1` naming an NPC whose own pages hold neither line do
      nothing, also when its dialog has an "End Dialogue" button.
- [ ] Use a skill and talk to an NPC at once: a line in the middle of the screen refuses; 3 seconds later the
      dialog opens
- [ ] Open Raphael's dialog and send `n_run 3006 <id>` with a quest id that none of his buttons names:
      nothing is handed out.
- [ ] Holding a score quest, clear its time-space (Time-Space Challenge in the quest's dialog, or the
      stone) with fewer points than it asks: the quest window shows the points against the required
      ones ("650/800") and the quest stays open. Clear it again with more: the quest completes. A lower
      score after a higher one leaves the window at the higher one.
- [ ] A score quest is not counted by another time-space, a raid, or a failed run.
- [ ] Run the parser again first. Then, at level 20+, with no other Viking Family quest done, open Flake
      the Snow Fairy's "Level 65 - The Viking Family" page and press "(I'm going to try to talk to her.)":
      "The Viking Family" appears in the quest window. quest.dat makes its first quest require one the
      file does not hold, so the import drops that requirement.
- [ ] At level 55+, Soraya Style's "Remove Princess Sakura's Seal!": "Use Princess Sakura's Seal!" is
      handed out. At level 45+, the Jajamaru miner's "Accept Jajamaru Quest" hands out the Jajamaru Quest.
- [ ] Run the parser again first. At level 75+, Great Magician Kan's "Level 75 - Heroes of Fire" hands out
      the first Heroes of Fire quest; at level 80+, Felix Frost's "Level 80 - Glacerus the Ice Cold" hands
      out the first Glacerus quest. Sarakael's "Bewitched Soldiers" page, "I will try.", hands out
      Bewitched Soldier (1), and Mr Park's Second Son's "Someone Who Knows the Truth" page, "Okay, I'll go
      and meet him.", hands out the quest of that name.
- [ ] Raphael's "Ginseng Digger" (level 20+), Crusader Graham's "Sure, I'll help." in NosVille
      (level 85+), Amora's "I'm on it. I'll be back soon." (level 70+), Santa Claus's "Okay, I'll
      destroy those fiends." and Eva Energy's "Just a moment..." each put their one quest in the quest
      window: Ginseng Digger, Suspicious Person, Amora's Story, "Defeat the winter monsters." and
      "Gathering Ingredients for the Cake (Easter Event)". Pressing the button again after taking it adds
      nothing.
- [ ] At level 20+, Flake the Snow Fairy's "(I'm going to try to talk to her.)" hands out nothing: The
      Viking Family (quest 5970) follows quest 5969 in quest.dat, and quest.dat holds no quest 5969, so
      no character can have done it.
- [ ] At level 80+, Fisherman Wade's "Greetings. Is there a problem?", the Talking Mouse's "What
      powers?", Pet Trainer Lucy's "Oh, and what brings you here? (Accept)" and Soraya Style's "A
      Special Energy" hand out The Merling's Curse, The Talking Mouse, A Curious Rabbit and A Special
      Energy.
- [ ] At level 20+, Mr Park's First Son's "Okay, I'll bring you some." and "Yes, I'll vanquish that
      nine-tailed fox creature.", and Mr Park's Second Son's "Okay, I'll hunt them down." hand out Fresh
      Liver Please!, Foxy's Verdict and Fox Hunt. Each is given once.
- [ ] At level 20+, Eva Energy's Daily Quest "Alright! I'll return when I've defeated the snowman!"
      hands out "Daily Quest (Eva Energy)"; once it is done, pressing it again the same day shows the
      once-per-day message and adds nothing, and the next day hands it out again.
- [ ] At level 65+, Doctor Frox's two daily quest buttons do nothing until "Defeat Lord Melonoth (Event
      Quest)" has handed out and you have finished Revenge of the Melon Lord. After that, "All right.
      I'll take care of it. (Accept)" hands out Lab on Alert or Return of the Melon Lord, once a day each.
- [ ] Professor Macavity's "Nothing is free. *purr*" (level 30+), Soraya Style's Easter "Okay, great!"
      (level 20+), Merchant Ben's "Cause for the Arrival (Main Quest Act 7)" (level 80+), Amora's "Yes,
      of course." on her Valentine's Day page (level 70+) and Mary's "Of course I'll stop the ritual!"
      (level 20+) hand out The Path to the Lost Catacombs, Not Enough Ingredients! (Easter Event), Cause
      for the Arrival, Let Your Love Show! and The Cursed 13.
- [ ] Run the parser again first. During Halloween, at level 20+, Teoman Topp's "Trick or Treat" page and
      "Okay, I'll bring something to inspire you." hand out Trick or Treat (Teoman Topp).
- [ ] At level 88+, Crusader Graham's "Missing Scout" in Cylloan does nothing until Angels vs. Demons 27
      is done, then hands out Missing Patrol.
- [ ] At level 88+, finish The Survivor by finding the Wounded Crusader: its closing talk offers "Save
      him!" and "He needs to get back to town as quickly as possible.". The first hands out Ouch!, the
      second No Time to Lose!; once one is taken, the other adds nothing.
- [ ] At level 88+, finish Crusader Graham's Act 6 quest (6040): "To the Forgotten Archipelago" in its closing
      talk takes you to Cylloan.
- [ ] At level 50+, Barni's Soul's "Get Quest" in NosVille hands out An Unexpected Reunion. At level 80+,
      once Yertirand's Missing (3) is done, Jennifer's "Get Quest" hands out A Source of Information.
- [ ] During Easter, at level 20+, Slugg's "Story of the March Hare" page and "Great, I'll collect them
      for you." hand out Story of the March Hare (Easter Event); handing him an Easter Cake Slice
      finishes it and plays the March Hare's story.
- [ ] During Christmas, Santa Claus's "Help with Daily Preparations" and "Accept Quest" hand out the
      Santa Claus's Request hunt of your level range (at level 55, one of the 50-61 hunts). Once done
      and reported, pressing it again the same day shows the once-per-day message; the next day it hands
      out a hunt again.
- [ ] Run the parser again first. At level 80+, Ragnar's "Get Quest" hands out The Legend Begins, and
      Frigg's "Get Quest" shows "You must first complete the previous quest." until The Rift is done,
      then hands out A Delicate Issue.
- [ ] With The Legend Begins done and the quest after it held, Ragnar's "Get Quest" shows "The sub-quest has
      already been completed." and hands out nothing.
- [ ] At level 50+, when Gambling Debts (2) opens on its talk, "Give him 2 million gold" finishes it and
      hands out Biting the Bullet; "That's too much. Let's talk to Teodor Topp." hands out Negotiations
      instead. Once one is taken, the other adds nothing.
- [ ] Close that talk without answering and click Ragnar on Rock Canyon: the quest stays in the quest window and the
      talk with the two answers opens again
- [ ] At level 80+, once The Forgotten Masters is done, the Water Heroine's "New Information" hands out
      New Information. Manysales' "Filled with evil energy" in Kovolt Town hands out Like You're Possessed.

### Soulstones and the Pyjama Specialist Card

Run the parser again first, so the quests' interim talks and the Pyjama card prize are stored.

- [ ] At level 27+, talk to the Mysterious Soulstone in Sunny Meadows (216, 111) and choose "Stretch
      your hand out.": you land on the small soulstone platform (map 2107) next to the Yellow Soulstone.
      "Leave it." only closes the dialog.
- [ ] Walk onto the platform's portal (11, 5): you are back in Sunny Meadows at (213, 111).
- [ ] After re-importing maps, portals and map NPCs from captures that hold the SP4 and Pyjama runs:
      map 2107 shows the Yellow Soulstone (932) alone on its cell, and clicking it opens its own
      dialog rather than another soulstone's
- [ ] Talk to the Mysterious Soulstone on Fir Forest (map 46) and take the way in: you land in a room
      drawn on 2107's grid that holds only the Grey Soulstone (954), and clicking it opens its dialog
- [ ] Walk onto that room's portal (11, 5): you are back on map 46 at (11, 43)
- [ ] In Eastern Krem (map 21), step on the portal at (96, 150): you stand on the ledge at (77, 153), a few steps from the
      way into the wolves' cave (map 412). Leaving the cave brings you back to the ledge
- [ ] Room 2108 has no map yet, so put a copy of the Red Soulstone (MapNpc 13574, vnum 933) next to the
      player first (a `MapNpc` row on any map). A level 36+ swordsman holding quest 2013 talks to it: the quest completes and
      its closing talk opens ("Thank you, little warrior."). Pressing End Dialogue on its last page puts the
      Warrior Specialist Card in the EQUIP bag with "Received Specialist Card." and the Quest Clear window;
      an archer gets the Ranger card and a mage the Red Magician card. Quest 2020's closing talk pays the
      class's second card (Ninja, Assassin, Holy Mage) the same way, and pressing it again pays nothing.
- [ ] Any quest that pays a reward now waits in the quest window once done, and pays out when clicked
      there; log out between the two and the quest is still done and claimable after logging back in.
- [ ] Not verifiable yet: talking to the Yellow Soulstone on map 2107, and so its quest line
      (2000-2007: the Pyjama interim talk, the 50 Wool hand-in, time-space 518's "Time-Space
      Challenge", claiming the Pyjama Specialist Card from the quest window and the "same kind of
      quest" refusal) and the level 36 line's challenges into time-spaces 519-521. The soulstones
      stand stacked on one cell of map 2107, and a click there opens the Blue Soulstone's dialog
      instead
- [ ] Not verifiable yet: the other soulstones (933, 934, 948), whose rooms (2108, 2109, 2111) reuse
      map 2107's grid but appear in no capture, so the server has no map for them; a re-import takes
      their copies off the Yellow Soulstone's cell and their "Stretch your hand out." does nothing.

### Forming a party

- [ ] A invites B and B confirms: both see the other in the party panel and "In party" under
      both names. A gets "You are the party master." in an information box; B gets "Joined a
      party." in an information box and the party's looting mode ("Party looting: Loot in turn")
      as a yellow chat line
- [ ] B toggles the party sharing line: B is told only the leader can do that; A toggles it and
      both see the new looting mode
- [ ] A third joins and A leaves: B is told they lead now
- [ ] A party of two ends: each of the two sees the party-disbanded message once
- [ ] A types `$Party B` (or the client language's alias, such as `$Invitation B`): B gets the
      party invite, the same as from the menu. `$Party Nobody` answers "Unknown person."
- [ ] B invites A while A trades with C: Confirm puts A in the party and the trade stays open. With a private
      shop open on either side, the invitation is refused with the reason
- [ ] A types `$Partylocation` (or the client language's alias) alone: the chat says A is not in
      a party. In a party with B on a map, it names B with the map number; with B in a miniland or
      another instance, it says B is somewhere unknown. `$Partylocation B` names only B.
- [ ] In Glacernon an angel types `$Party <demon>`: "You cannot make a party with members of the
      other faction." appears and the demon gets no invite. Two angels there still party, and an
      angel and a demon outside Glacernon still party.
- [ ] A invites B again while they are in the same party: A reads "Already in the requested party." and B is
      not asked
- [ ] B opens a private shop and A invites B to a party: A reads "You cannot accept characters
      who have opened a private shop." and B gets no question

### Leaving a party

`/mnt/project-files/group-disconnect/scene.sh <checkout> <outdir>` groups Tester and Buddy and
closes Buddy's connection.

- [ ] Two characters group up and one logs out: the other's party panel empties and "In party"
      goes away
- [ ] Three characters group up and the leader logs out: the two left stay grouped and one of
      them is told they lead now
- [ ] Two married characters group up and one logs out: the other's Wedding icon goes away
- [ ] In a party, one member is wounded or drinks a potion: within a couple of seconds the HP
      and MP bars of that member in the others' party panel follow
- [ ] The party leader takes a portal to another map and comes back: they still lead (they can
      change the looting option), and the party panel keeps its order
- [ ] In a raid, the leader takes the room's portal first: the raid team panel still shows them as
      leader, and when a member leaves the panel keeps the order the team joined in

### Sharing the point of return

Two characters in a party, the sharer with a point of return set at a NosVille statue. Open the
party menu (the arrow above the party panel) and pick Return Spot.

- [ ] The sharer is asked to confirm; confirming asks every other member whether to take the
      sharer's point of return, naming the sharer
- [ ] A member confirms: they are told their point of return is now the sharer's, the sharer is
      told who took it, and after logging out the member's point of return is the sharer's
- [ ] A member cancels: they are told they refused, and the sharer is told who refused
- [ ] A sharer with no point of return yet is told sharing is not possible and nobody is asked
- [ ] A member leaves the party with the question still open, joins another party and then confirms: nothing
      changes and nobody is told anything

### Group loot

Two characters, A and B, in a party with A as the master, on the same map and channel; a third
character, C, outside the party. Use characters with no active collect quests. Quest drops
have no priority message and do not advance the turn. Kill monsters that drop items and gold
on a normal map. The looting mode is the master's "party sharing" line of the options window.

- [ ] Before inviting anyone, A toggles the party sharing line: A sees "Party looting: Share as
      group" or "Party looting: Loot in turn", and the checkbox reads the same mode as the
      message. If the checkbox and the message disagree, the option's on/off meaning is inverted
- [ ] A sets "Share as group": A and B both see "Party item looting has been changed to 'Share
      as group'."; B toggles the same line: B sees "You cannot change party mode because you are
      not the party master." and the mode does not change
- [ ] Share as group: A deals most of the damage to a monster. B picks up its item and its gold
      straight away; B receives them, B's gold counter rises by the whole stack and A's gold does
      not move
- [ ] Share as group: every member in the party sees, for each drop of a kill, the yellow chat
      line "(Party) [item name], Priority: All party members"
- [ ] Share as group: C presses pick-up on the same kind of drop straight away: "You don't have
      permission to pick that up." and the item stays. After 30 seconds C can take it
- [ ] A sets "Loot in turn" (both see "Party item looting has been changed to 'Loot in turn'.").
      Kill several monsters with both standing near. Both players see the yellow chat line
      "(Party) [item name], Priority: [member name]" for each drop. Regular drops alternate between
      A and B. If the hunter gets a bonus copy, both lines name the hunter and the next regular
      drop goes to the other member. Only the named member can take the drop for the first 30 seconds.
- [ ] Loot in turn: B presses pick-up on a drop handed to A: "This item belongs to the current
      party." and the item stays
- [ ] Loot in turn: B walks far from the fight (over 50 cells) or onto another map; drops from A's
      kills all go to A until B comes back
- [ ] A leaves the party: drops from A's kills belong to A alone again

### Character options

Two characters, A and B, on the same map and channel. Open the options window on A
(the game menu's option tab) and toggle each line; every toggle should print the client's
own message, in the client's language.

- [ ] A turns exchange off ("You will block trades from now on."); B requests a trade with
      A: B sees "A is blocking trades." and A gets no dialog
- [ ] A turns exchange back on; B's trade request opens the usual dialog on A
- [ ] A turns friend off; B adds A as a friend: B sees "A has blocked being chosen as a
      friend." and A gets no dialog. Turn it back on and the request goes through
- [ ] Same with B on a different channel: the friend block still applies
- [ ] With friend off, A adds B: B is asked and a yes makes them friends
- [ ] Not friends, and A's friend option back on: B adds A, and A turns friend off with the question still open. A's
      Confirm still makes them friends
- [ ] Not friends, and A's friend option back on: A ticks "Reject Friend" in the Messenger's friend list: B's request is refused with the same line and A
      gets no dialog. Unticked, B's request arrives. The option in the options window stays on throughout. The box stays
      ticked on another map; after A changes channel or logs in again it is unticked and requests arrive
- [ ] A turns whisper off and B whispers A. B sees "This person does not want to receive
      whispers." without a copy of the whisper. A receives nothing. Repeat with B on another
      channel. Turn whispers back on and check that both players see the next whisper once
- [ ] A whispers A's own name: the chat shows the line once, with no "(From A)" copy
- [ ] A turns party off; B invites A: B sees "This person's party option is blocked." and A
      gets no invite. Turn it back on and the invite arrives
- [ ] A blocks emoticons ("Some visual effects will now be hidden."); B uses an emoticon: A
      does not see it, a third client on the map does. A cannot send emoticons while blocked
- [ ] A blocks hero chat ("You cannot hear the speaker from now on."); B uses a speaker
      (`$CreateItem 2173`): A does not see the message, a third client does
- [ ] With hero chat still blocked on A, a top-three player sends a hero message (see "Hero
      chat" below): A does not see it, on A's channel or another, and a third client does
- [ ] Toggle every other line (family, pet and partner revive, HP display, buff display,
      quick get-up, mouse aim lock, Miniland invites, and the rest of the window): each
      shows the client's own message where it has one, and the checkbox stays where it was
      put
- [ ] Tick "Hat is invisible" and "Lock UI": each box stays ticked, unticks on a second click,
      and is still ticked after a relog
- [ ] Wear a dyed wig beside another player and tick "Hat is invisible". You see your own hair
      and colour at once. The other player still sees the wig. Put on a costume hat and check
      that only the other player sees it. Both pieces stay equipped.
- [ ] With the box still ticked, return to character selection and log back in. Your hats stay
      hidden on the list and when the map finishes loading. Change maps with the other player
      and take off another piece of gear. You see your own hair and they see the costume hat.
      Untick the box and check that the costume hat shows again. Take it off and check that
      the wig kept its colour.
- [ ] Ticking "Lock UI" shows "UI elements are now locked." in the middle of the screen, unticking it "UI
      elements are now unlocked"
- [ ] Tick "Toggle CD" and "Toggle HP": each box stays ticked, unticks on a second click, and is still
      ticked after a relog
- [ ] Set a mix of options, log out and back in: every checkbox in the options window is
      in the state it was left in, and the blocks above still apply
- [ ] Change map with options set: nothing resets

### Sending rules

Packets now declare the sender states they are refused in, and the server enforces them in one
place. A refused packet does nothing; only the specialist holder answers with a message.

- [ ] Die to a monster. On the death screen, press a potion, food and snack shortcut: nothing
      is drunk or eaten and the items stay in the bag
- [ ] Still dead: chat, whisper, use the family and group chat, open the friend list and invite a
      friend to a group: all of them work
- [ ] Still dead, as a game master: `$` commands still run
- [ ] Revive with each of the death screen's buttons: the revival goes through as before
- [ ] Alive, send `revival 1` from the packet sender if one is available: nothing happens
- [ ] On a vehicle, press a skill key: no skill is cast, and the skill bar still responds once
      you dismount (the server no longer sends a cancel in that case)
- [ ] Transformed, drop a card on the card holder's window: the "while the transformation is in
      progress" message appears and both items stay where they were
- [ ] During a trade: depositing gold in the bank, opening the bank at its NPC, sorting the bag,
      deleting an item, taking off equipment, wearing equipment and using an item all do nothing

### Trading

Two characters, A and B, on the same map, both with exchange allowed in the options window.

- [ ] A requests a trade with B: A sees "You invited B to trade." and B gets the dialog; B
      accepts and the trade window opens on both
- [ ] The upper half of A's window reads "The trade list of B", and B's reads "The trade list of A"
- [ ] A requests again, B declines: A sees that B cancelled the trade and B sees that the trade
      was cancelled; no window opens
- [ ] Fill B's bag, then A offers an item and both confirm: both see that there is not enough
      space for the trade, the window closes on both, and nothing moves
- [ ] A requests twice within five seconds: the second request shows the client's wait message
      with the seconds left, and B gets one dialog only
- [ ] A requests, B waits more than 30 seconds before accepting: no window opens
- [ ] B puts A on the blacklist; A requests a trade: A sees "B is blocking trades." and B gets
      no dialog. Remove A from the blacklist and the request goes through
- [ ] B puts A on the blacklist, a third client C watches on the same map. A speaks in map chat,
      keeps a speech bubble up and sends an emoticon: C sees all three, B sees none of them.
      Remove A from the blacklist and B sees the next message, bubble and emoticon
- [ ] A monster hits A; A requests a trade: A sees "Cannot trade during combat." and B gets no
      dialog. Twenty seconds after A's last hit or attack the request goes through
- [ ] A monster hits B; A requests a trade: A sees "Cannot trade with someone in combat."
- [ ] A offers 1 000 gold and B confirms; A changes the offer to 500 and confirms: the trade does
      not complete until B confirms again, and then 500 gold moves
- [ ] A offers part of a stack B already holds (5 of 10 Seeds of Power into B's 10): B's stack
      reads 15 and A's 5
- [ ] A offers a weapon with rarity, upgrade and shell options: B's item window shows the same
      rarity, upgrade and options. Both log out and back in: B still has it with its options and
      A no longer has it
- [ ] A trades a specialist card with job level and upgrades: B's card shows the same level,
      upgrades and points
- [ ] Complete a trade of gold and an item, then stop the WorldServer process straight away (before
      the next save). After a restart both characters show the traded gold and items, and neither
      has both or neither copy
- [ ] With a trade window open between A and B, A requests a trade with a third character C: A
      sees "You are already trading." and C gets no dialog
- [ ] A requests a trade with B, then trades with C or opens a private shop; B then accepts A's request:
      B reads that A is trading with someone else, or that shop owners cannot be traded with
- [ ] B's bag is full but holds a potion stack with room: A offers 10 of the same potion and the trade completes.
      Offered something B has no room for in any one pocket, both read that there is not enough space
- [ ] A, in a raid team, requests a trade with B: A sees "Raid members cannot trade." and B gets
      no dialog
- [ ] A, outside any raid, requests a trade with B while B is in a raid team: A sees "You cannot
      trade with a raid member." and B gets no dialog

### Miniland invite

Two accounts on the same channel. The owner holds a Miniland Bell and a Seed of Power.

- [ ] Outside the miniland, `$Invite <name>` says invitations only work in the miniland
- [ ] Inside an open miniland, `$Invite <name>` uses one Seed of Power and asks the other
      player whether to visit; Confirm puts them in the owner's miniland and the visitor
      counter goes up
- [ ] Cancel leaves them where they are, and a later Confirm on a stale dialog does nothing
- [ ] With the miniland locked, without a seed, to someone offline, or to someone blocking
      Miniland invites in their options: each gives its own message and no seed is used
- [ ] With ten visitors inside, `$Invite <name>`: "Miniland is full. You cannot invite any more." and no seed is
      used; a player invited before it filled up is told it is full, and gets in once a visitor leaves
- [ ] To someone who blacklisted the owner, or whom the owner blacklisted: the owner sees
      "You have already been blacklisted.", the other player is not asked, and no seed is used
- [ ] With a private shop open, Confirm on an invitation says the shop has to be closed first
- [ ] From the friend list, visit a friend's open miniland from the open world and from your
      own miniland: both work
- [ ] Try the same from inside a time-space or an arena: the client's "cannot be used here"
      line appears and you stay where you are

### Miniland points

- [ ] Log in and, before entering the miniland, open the Mini-Land window (menu, house icon):
      the theme, intro, visitors and Make Point are already filled in, and what stands in the miniland has a
      red frame
- [ ] Place or remove an object in the locked miniland: Make Point keeps showing the production
      points left for the day, not the object's own points

### Personal warehouse, pet basket and partner backpack

`/mnt/project-files/pet-backpack/scene.sh` gives the tester potions, a Miniland Bell and a
warehouse (3005) placed in the miniland; `mates.sh` adds a pet and a partner out and, with
`BONUS=1`, the bought pet basket and partner backpack.

- [ ] In the miniland, open the warehouse shed: the window shows 0/21. Drag potions into it: they
      leave the bag and the counter reads 1/21. Move them to another slot, then drag them back
      into the bag
- [ ] Equipment from the Miniland pocket cannot be dropped in, and nothing moves while trading
- [ ] Drag a quest item (a Black Diamond Key, `$CreateItem 1216`) into the warehouse: "You cannot
      store quest items in the warehouse." appears and the key stays in the bag
- [ ] With the pet basket bought, the pet in the party panel has a small icon; clicking it asks
      "Would you like to open the warehouse?" and Confirm opens the same 21-slot warehouse
      anywhere
- [ ] Without the pet basket the icon is not there
- [ ] When a Pet Basket (10 Days) 1278 runs out while you play, "Your magic items have expired." shows and the pet's
      icon goes within a minute, without logging out. The partner's icon stays: it only shows the hint from then on
- [ ] With the partner backpack bought, the partner's icon asks "Do you want to open your
      partner's backpack?" and Confirm opens the Partner's Backpack with 50 slots; deposit and
      withdraw work there too, and its content is separate from the warehouse
- [ ] Without a partner backpack, opening it shows the client's hint about the Partner's Backpack in the chat
      and an empty window
- [ ] Log out and back in: stored items are still in their slots
- [ ] Close the warehouse, open it again from the pet basket and deposit: the deposit works
      as before
- [ ] Two characters of one account each have a warehouse in their Miniland: what the first stores is there when
      the second opens its own. The partner backpack stays each character's own
- [ ] With a Small Warehouse installed and an Extra Large Warehouse only in the bag, the window shows 14 slots
- [ ] Install an Extra Large Warehouse (30 Days) (3112), stop the servers and set the item's `ItemDeleteTime` two
      minutes ahead. Back in the Miniland, within a minute of that time the warehouse disappears with "Item <name>
      has expired and disappeared", and what it stored is there again in the next warehouse installed
- [ ] With a packet logger, a deposit answers the warehouse slot (`stash`) before the bag slot (`ivn`)
- [ ] Deposit part of a stack, or withdraw a stack, then stop the world server without logging
      out: after a restart the items are where the transfer left them, once and only once
- [ ] Deposit a weapon with shell options and withdraw it again: right-clicking it shows the same
      options, and still does after a relog. With a full bag, the withdrawal leaves it in the
      warehouse, and taking it out later still shows them
- [ ] Drag a stack of potions onto a stack of the same potion in the warehouse, the partner's
      backpack or the family warehouse: the two add up in that slot and the bag slot empties. Drag
      one warehouse stack onto another of the same potion: they add up too. Near 999, only what
      fits moves and the rest stays where it was. Onto a different item, the deposit does nothing
      and a move swaps the two

### Invite cooldown and blacklist

Three characters, A, B and C, on the same map and channel. A is a family head (for the
family invite) and the miniland owner (for the miniland invite, with two Seeds of Power).

- [ ] A sends B a friend request twice within five seconds: B gets one dialog, and A sees
      "You cannot send the invitation. Please try again in N seconds." with N no higher
      than 5. After five seconds a new request opens the dialog on B again
- [ ] Same with `%Familyinvite` and `$Invite` from the miniland: the second within five
      seconds is refused with the same message and B gets no second dialog; after five
      seconds the dialog comes back. A second miniland invite while the
      first is still unanswered uses no second seed
- [ ] Right after inviting B, A invites C to the same thing: C's dialog arrives at once
- [ ] A party invite twice within five seconds still gives the same countdown message
- [ ] B blacklists A. A whispers B, invites B to a party, adds B as a friend and invites
      B to the family: each shows "You have already been blacklisted."
- [ ] With 50 friends on A's list, A sends a friend request to B: A sees "You cannot make any
      more friends because you have already reached the maximum 50 friends." and B gets no dialog.
      Delete one friend and the request goes through
      on A and nothing reaches B. Repeat the whisper with A on another channel
- [ ] A blacklists B and does the same towards B: still refused, as before
- [ ] With neither blacklisted, A invites B to a party, the family, a time-space or a trade, or to A's Miniland, then
      blacklists B with the question still open: B's Confirm does nothing. Clear the blacklist and repeat with B
      blacklisting A before confirming, and once with B on another channel while A blacklists: a family question
      answered after coming back does nothing
- [ ] B removes A from the blacklist: the whisper arrives and every invite opens its dialog
      again
- [ ] A and C, with no blacklist between them, whisper each other: the message arrives

### Item detail window

Open the inventory and right-click a piece of equipment.

- [ ] A weapon opens its detail window with its damage, hit rate, critical chance and price, the
      upgrade and rarity bonus included (a +5 rarity 3 Short Sword reads 123-149)
- [ ] An armour shows its melee, ranged and magic defence and its dodge
- [ ] A fairy shows its element and its element rate
- [ ] Gloves or boots show their defences and the four resistances
- [ ] A ring, necklace or bracelet lists the cellon options added to it
- [ ] Right-click a worn item in the character window: the same window opens

### Cellon options on accessories

Talk to an NPC whose shop menu offers the accessory shop and "add option" (the Fashion Boutique,
dialog 10), open the shop and switch to the second tab. Drag a necklace, ring or bracelet into
Accessory and a Cellon (`$CreateItem 1017 20` gives twenty level 1 cellons) into Cellon, then Add Option and Confirm.
Use an accessory that is not in the first inventory slot, and keep another one in that first slot.

- [ ] The window shows the price for the cellon's level (700 gold at level 1) and the option list
- [ ] Confirm: "You have successfully added an option.", the gold drops by the price and one
      cellon leaves the stack
- [ ] The option is on the accessory you chose, and the one in the first slot has not changed
- [ ] The accessory's window names what is really added: a maximum MP option raises the maximum MP once worn, an
      HP recovery option does not
- [ ] An accessory made before the parser was last run still gives its wearer the same bonuses, now under their right names
- [ ] Keep adding level 1 cellons to the same accessory: once a roll lands on a type it already
      has, "The Cellon has disappeared because you failed to add options." appears, the gold still
      drops by the price and one cellon still leaves the stack
- [ ] A cellon above the accessory's option level: "The Cellon's level is higher than that of the
      accessory.", nothing is charged and the cellon stack is unchanged
- [ ] An accessory already holding its maximum number of options: "You cannot add any more
      options.", nothing is charged and the cellon stack is unchanged

### Cellon options on a worn accessory

Add an HP and an MP option to a necklace, ring or bracelet, then wear it.

- [ ] Wearing it raises the maximum HP and MP by the options' values; taking it off lowers them again
- [ ] Sitting with an HP or MP recovery option, each tick refills that many more points than without it
- [ ] With a critical damage decrease option, a monster's critical hit takes that percentage off its
      critical bonus
- [ ] With an MP consumption option, every skill costs that percentage less MP, rounded up: 16 % off 60 MP leaves 51
- [ ] The same jewel left in the bag changes nothing

### Shells

Give yourself a level 60 rarity 5 weapon shell (`$CreateItem 565 5 60`), a level 70 weapon such as
a Flamberge (`$CreateItem 299 5`), Rainbow Pearls (`$CreateItem 1429 20`) and a Magic Eraser
(`$CreateItem 1430 1`), and wear the weapon.

- [ ] Right-click the shell: the window shows "RequiredLevel: 60Lv", the rarity and no options yet
- [ ] Double-click a Rainbow Pearl: the "Item appraisal" window opens; drop the shell in and it
      reads "Required: 11" (level / 10 + rarity)
- [ ] Appraisal: "The options have been identified.", 11 pearls leave the stack and the shell's
      window now lists its options
- [ ] Appraise the same shell again: "The options have already been identified." and no pearls go
- [ ] Not enough pearls: nothing is identified and the pearls stay
- [ ] Double-click the shell, then click the worn weapon in the Character window: "Do you want to
      add a shell to the item?"; Confirm shows "A new option has been added." and the shell leaves
      the bag
- [ ] The weapon's window shows "Rarity of the effects", "This is your exclusive weapon." and the
      shell's options
- [ ] An unidentified shell, an armour shell on a weapon, a weapon of lower rarity or a weapon
      below the shell's level is refused with its own message and the shell stays
- [ ] A shell on a weapon that already has options asks whether to replace them; confirming
      either replaces them or breaks the shell ("The shell has been broken.")
- [ ] Double-click the Magic Eraser, then click the worn weapon: "All the options have been
      removed.", the eraser is used and the weapon's window no longer lists options
- [ ] The eraser on a weapon without options: "This item has no options." and it stays
- [ ] Note the attack in the Character window, then put a shell with "Enhanced damage" on the worn
      weapon: the window's attack rises by that amount straight away, and falls back after the
      Magic Eraser
- [ ] An armour shell with a defence or resistance option raises that line in the Character window
      the same way
- [ ] After a parser run, wear armour whose shell reduces the chance of Hand of Death, Blind or Shock by 100%: that
      effect never lands and others still do. With "all negative effects" at 100% no bad effect lands; at 50% beside
      50% against Blind, Blind never lands
- [ ] A weapon shell with an SL option (SL damage, defence, element, energy or all) changes
      nothing until you transform; once transformed, the Character window's attack (or defence,
      element, HP/MP) is higher than with the same card and a weapon without the shell
- [ ] A worn piece whose effects raise or lower SL damage, defence, element or HP does the same
      once transformed, by the effect's value, on top of any shell
- [ ] Hit a Baby Dander (a low-level plant) several times with a weapon whose shell carries only
      "Increased Damage to Plants", then with the same weapon after the Magic Eraser: the range
      of damage numbers is higher by that percentage. The same weapon on a Kovolt, an animal or
      an undead monster changes nothing unless the shell names its race
- [ ] Hit Ginseng on Chicken Farm Path with a weapon whose shell carries only "Increases Damage to
      Map Bosses", then after the Magic Eraser: the damage numbers are higher by that percentage.
      The same weapon on a Weak Toxi Dander next to it deals the same damage either way
- [ ] Hit a monster with a weapon shell carrying Minor Bleeding, Bleeding, Heavy Bleeding,
      Blackout, Deadly Blackout or Freeze: now and then the debuff icon appears over the monster
      and, for bleeding, its HP keeps dropping between hits

### Relict examination

Roram the archaeologist stands in Act 5 (map 189, around 47, 139). Give a level 60+ character
`$CreateItem 1878 3`, `$CreateItem 1879 1` and at least 40 000 gold.

- [ ] Using a relict from the bag does nothing
- [ ] Talk to Roram and pick "Examine Relics": the "Examine relics" window opens next to the bag
- [ ] Drop an Unknown Relict in: the window shows 10 000 gold; a Mysterious Relict shows 30 000
- [ ] Confirm: the relict and the fee are gone, and one talisman, Broken Relic Piece or gemstone
      (Unknown) or one of the 28 listed pieces (Mysterious) arrives with its "received" line
- [ ] With less gold than the fee, "not enough gold" shows and the relict stays
- [ ] A level 59 character is told its level is too low and keeps the relict

### Gillion Stone refiners

Give a character `$CreateItem 1013 20`, `$CreateItem 1036 5`, `$CreateItem 1037 5` and
`$CreateItem 1038 5`.

- [ ] Double-click a Soul Gem Refiner: one refiner and one Gillion Stone are gone, 5 to 10 Cella
      Powder arrive and the chat says "You have acquired Cella Powder: Amount" with that number
- [ ] Keep refining: now and then a Soul Gem or, more rarely, a Complete Soul Gem arrives as well,
      with a "You have acquired a special item:" line naming it; most refines give Cella alone
- [ ] With one free Main slot and no Cella Powder held, a refiner says there is not enough space and stays, however
      often it is tried; with a second free slot it refines
- [ ] The Cellon Refiner gives cellons of level 1 to 6 now and then, level 1 most often
- [ ] The Crystal Refiner gives New Moon Crystals now and then, and more rarely a Half or Full Moon
      Crystal or a red, blue, white or black crystal piece
- [ ] With no Gillion Stone left, double-clicking a refiner says "You have no more Gillion
      Stones." and the refiner stays
- [ ] With the Main pocket full and no stack of the extra item to join, a refine that draws one
      shows the not-enough-space message and nothing is used up

---

## Arena

### Individual Arena and Family Arena

Two characters with at least 1 000 gold each, in different groups, next to the arena NPC
(Titus Trip, NosVille). Keep one of them low on HP so the fall comes quickly.

- [ ] Talk to the NPC: the menu offers the arenas
- [ ] Individual Arena: a question asks "500 Gold is required to enter. Continue?" and no gold
      is taken yet; Cancel leaves everything as it was
- [ ] Confirm: 500 gold leaves the gold counter and the player lands on the arena floor, never on
      the central platform where the arena merchants stand
- [ ] Stand still in the Individual Arena. After about 3.5 seconds, only the entrant sees the
      yellow PvP notice, once. Leave and enter again, walking straight away. The timing stays the same
- [ ] Family Arena: the question names 1 000 gold, and confirming takes it and lands the player in
      that arena
- [ ] Ask, walk away from the NPC, then confirm: no gold is taken and nobody moves
- [ ] With less than the fee, confirm: "You don't have enough Gold to pay the fee!" in yellow,
      the gold stays and nobody moves
- [ ] Asking twice within four seconds: the second request is refused
- [ ] Both players inside: each can target and hit the other, and the damage is half what the
      same skill does to a monster of similar defence
- [ ] Two players in the same group cannot hit each other
- [ ] In the Family Arena, two members of the same family cannot hit each other either, with or without a
      group; in the Individual Arena they can
- [ ] A player standing on the central platform can neither hit nor be hit
- [ ] Bring one player to 0 HP: they fall and are asked "When you are revived, your HP and MP
      are fully restored and in PvP mode you are invincible for 5 seconds..."; no dignity or
      reputation is lost
- [ ] Confirm: 100 gold is taken, HP and MP are full and the player stands on the cell they
      fell on
- [ ] Right after the revive the buff bar shows the protection icon (card 169) for five seconds
- [ ] Closing the question with Escape counts as Cancel
- [ ] Hits in the first five seconds after the revive show "MISS"; after that they land again
- [ ] Cancel instead: the player is sent to their respawn point and the arena keeps no gold
- [ ] Walk onto the arena's exit portal: the player is back on the map and cell they entered from
- [ ] A character whose saved map is an arena (an account saved there before the arena became an
      instance) can be selected and logs in next to the arena NPC in NosVille

### Battle record board

Same setup as above. "K" is kills, "D" is deaths and "CK" is the current kill streak.

- [ ] Enter the Individual Arena: the board in the bottom right shows "All battle records" and
      "Battle Record in Arena", both at 0 K, 0 D, 0 CK
- [ ] Kill the other player: the killer's board reads 1 K, 0 D, 1 CK on both lines and the
      fallen player's reads 0 K, 1 D, 0 CK; another kill raises CK to 2
- [ ] Leave and enter again: the arena line starts over at 0 while "All battle records" keeps
      the kills and deaths since login
- [ ] In a group, the board adds "Battle Record in Party" with the group's kills and deaths in the
      arena
- [ ] Form a party inside the arena: the party line appears at once for both; leave it, or disconnect: it
      goes away at once for the one left behind
- [ ] Walk out of the arena: the board closes
- [ ] Join or leave a family while standing in the Family Arena: the battle record at the bottom right gains or loses its
      family line at once
- [ ] Not verifiable yet: the Family Arena board label (type 2) has not been checked in the client

### Revival protection

Same setup as above, with both players inside the arena.

- [ ] Confirm the arena revive: every player on the map sees the "Invincible in PvP" buff icon on
      the revived player, and its timer starts at five seconds
- [ ] While the icon is up, the other player's skills and basic attacks show "MISS" and the HP bar
      does not move
- [ ] While the icon is up, the revived player's own attacks show "MISS" too, and attacking does
      not remove the icon
- [ ] Walk around while the icon is up: it stays
- [ ] After five seconds the icon disappears for everyone, and hits in both directions land again
- [ ] Outside an arena, revive in place and at the respawn point: no buff icon appears, and a
      monster's hit lands straight away
- [ ] Not verifiable yet: a protection that fails to apply keeps the fighter revived and the fee
      paid, and the failure is counted at the packet boundary; a client cannot make it fail

### Watching the Arena of Talents and the Arena of Masters

One Arena of Talents match and one Arena of Masters match running at the same time, and a third
player in the arena who is not registered.

- [ ] Victoria > watch the Arena of Masters: the player lands in the stands of the Masters match,
      and the score window shows its fighters
- [ ] Victoria > watch the Arena of Talents: the player lands in the stands of the Talents match,
      never the Masters one
- [ ] With only a Talents match running, ask to watch the Arena of Masters: "No battle is currently
      taking place." and the player stays where they are

### Falling in an arena match or in Icebreaker

A match of either arena with at least two fighters a side, one of them this client; then an Icebreaker.

- [ ] Fall in the ring: the character lies down for about two seconds, then stands on their team's
      side, and everyone else sees them stand up
- [ ] Call a helper and let the helper fall: the helper is sent back standing, and when their own
      bout comes they can walk and attack
- [ ] The last fall of the match: the character is back on the map they came from, standing and able
      to walk
- [ ] `$Kill` yourself, then answer yes to the Icebreaker question before reviving: the refusal shows and no gold is taken
- [ ] Fall in Icebreaker: the character lies down, stands up after about two seconds under the
      frozen effect, and a teammate can click them to free them

### Arena of Masters monthly reset

Master points and Arena of Masters entries are cleared once per month, from midnight on the first,
server time. `Character.MasterArenaResetAt` records the last clear; set it to a date in the previous
month to make one due without waiting.

- [ ] Use an Arena of Masters Ticket so the character has an entry, and win a Masters match so it
      has a master point. Open the Arena of Masters rankings: the character is listed
- [ ] With the character logged in, set its `MasterArenaResetAt` to last month in the database.
      Within a minute, registering a party with it for the Arena of Masters is refused with the
      client's "number of entries is too low" line, and the rankings no longer list it
- [ ] Log out, set `MasterArenaResetAt` of another character with points to last month, and open
      the rankings with a third character: that offline character is not listed
- [ ] Use a ticket again: one entry is added and stays after the next minute passes
- [ ] Set `MasterArenaResetAt` and `Act4ResetAt` of a character with points in both to last month and log in: the client says
      right away that the contribution points and battle history and the Arena of Masters' high score and entries were
      reset, the record box shows zeros, and logging in again says nothing
- [ ] Not verifiable yet: the "Last winner of the
      month" places and the monthly prizes, which no trace shows

---

## Chat

### Muted accounts

A mute is a row in `PenaltyLog` for the account (`Penalty` 0, `DateEnd` in the future). A game
master or moderator gives one with `$Mute <character> <minutes> [reason]` and lifts it with
`$Unmute <character>`. It is read on every line, so it applies from the next one.

- [ ] With the GM: `$Mute <second character> 30 spam`. The GM sees "<name> has been punished for
      30 minutes." across the screen, and a `PenaltyLog` row names the GM and the reason
- [ ] `$Mute Nobody 30`: the GM gets the client's "unknown character" window and nothing is written
- [ ] `$Ban <second character>` without days bans nobody: the arguments of the command show in yellow, and no `PenaltyLog` row is written
- [ ] `$Unmute <second character>` answers "Done" in green when a mute was running, and in yellow that there was none otherwise

- [ ] Say something in general chat: a speech bubble with the client's own "<I am serving a
      penalty.>" appears over the character, and "Remaining punishment: N minutes" shows in red
      in the chat window. The client still prints the line you typed in your own window
- [ ] A second player on the map sees the bubble and never the words
- [ ] Use a speaker item: the red line shows, nobody hears it and the speaker stays in the bag
- [ ] Use a Speech Bubble (2174) and confirm a text: the red line shows, no bubble appears over the
      character and the item stays in the bag
- [ ] Whisper a second player, talk in party chat, family chat and to a friend from the
      messenger, and shout to the family as its head: each time the red "Remaining punishment"
      line shows and nobody receives the words
- [ ] Send a note from the postbox: the red line shows, "Note has been sent." does not, and no note arrives
- [ ] Set `DateEnd` to the past: the next line is said normally
- [ ] Mute again, then `$Unmute <second character>`: the next line is said normally

### Game master shout

A GM account and a second character, on two channels if you have them.

- [ ] With the GM: `$Shout The arena opens in five minutes`. Every connected player gets the
      line in yellow in the chat window as "(Administrator) The arena opens in five minutes" and
      the same text across the screen as a notice. The `sayi2` line in a packet logger reads
      `sayi2 1 -1  10 90 999 The arena opens in five minutes`: the client adds "(Administrator)"
      itself
- [ ] The chat line shows "(Administrator)" and the text once each, with no stray number in front

### Hero chat

Run two world servers (two channels). You need a GM account to set reputation, and five
ordinary player characters on the same server: A and B, plus C, D and E to fill the ranking.
Staff are left out of the reputation ranking, so a GM cannot send hero messages. The ranking reads other characters' saved
reputation, so have each player relog after a `$SetReputation` on them.

- [ ] With the GM: `$SetReputation 100000 A`, and keep B and every other player character
      on that server below it; A relogs
- [ ] A on channel 1, B on channel 2. A opens the hero chat and sends "hello heroes": B sees
      `[A]:hello heroes` shown as a hero message, and A sees it too
- [ ] A sends a message with leading and trailing spaces: it arrives trimmed
- [ ] A sends an empty message: nothing appears on either channel and no error shows
- [ ] Give C, D and E more reputation than B (but less than A) and have them relog. B tries
      the hero chat: the client's own "Only the top three players from the rankings can use
      it." appears in red, in the client's language, and nothing reaches A
- [ ] Give C, D and E more reputation than A and have them relog: A is now refused with the
      same message
- [ ] The ranking is re-read every 30 seconds: a change of saved reputation can take that long
      to decide who may use the hero chat, but A's own live reputation counts at once

### Speaker

Two characters, A and B, on the same channel. A has a Speaker (2173) in the Etc pocket and a weapon
in the Equipment pocket.

- [ ] A uses the speaker with "Hello from the speaker": B's chat shows the client's own speaker
      prefix, then `[A]:Hello from the speaker` in purple, and one speaker is used up
- [ ] A uses the speaker again and links the weapon into the message: B's chat shows the weapon's
      name in braces where A put it, never a raw `{%s}`
- [ ] B clicks the linked weapon in the chat line: its info window opens with A's upgrade and rarity
- [ ] A links a specialist card, then an ordinary item such as a potion: the card opens its own
      info window, and the potion shows its name
- [ ] A links the weapon in a message holding `50% off` and `%s`: B reads both as typed, with the
      weapon's name where A put it, and B's client stays open

### Dye Bomb

- [ ] Wear a Wig and double-click a Dye Bomb, then confirm: the wig takes another colour, a second
      player on the map sees the same colour, and the bomb is used up
- [ ] Equip a Wig dyed earlier: it shows its own colour rather than the hair colour, also after
      changing map and relogging
- [ ] Use a Dye Bomb with no hat, or with a hat that has no colours: "You're not wearing this
      item." appears and the bomb stays

### Savage Dyes

A male character with the Faux Hawk Undercut and a female one with Choppy Bangs (the hair waxes
2535 and 2537 give them), each with Savage Dyes (2533) in the Etc pocket.

- [ ] Double-click the dyes and confirm: the hair takes its two-tone dyed look, a second player on
      the map sees it too, and one dye is used up
- [ ] Use the dyes again on the dyed hair, or on any other hairstyle: "You can only use it with
      punk and bomb hairstyles." appears and the dyes stay

### Hair waxes

- [ ] Use a hair dye (2050-2059) twice: the second time "This colour is already being used." shows and the dye stays. A wax
      of the style you already have says "This wax is already being used."
- [ ] As an adventurer, use a Super Hair Gel (2161): "You cannot use this item." shows, the hair and the gel stay
- [ ] As a male swordsman, use a Choppy Bangs Hair Wax (2537): "The item can only be used by the other gender." shows
      and the wax stays; a Jelly Rolls Hair Wax (2534) changes the hair and is used up
- [ ] A Hairstyle Potion (2130) works for an adventurer of either gender

### Speech bubble

Two characters A and B on the same map; A has a Speech Bubble (2174) in the Etc pocket.

- [ ] A double-clicks the bubble and confirms: a "Speech Bubble Text" window opens
- [ ] A types "Hello world" and confirms: the bubble is used up and "Hello world", spaces
      included, shows above A on both clients within about 5 seconds
- [ ] B leaves the map and comes back: the bubble is above A again within about 5 seconds
- [ ] A confirms the window empty: nothing shows and the bubble stays in the inventory
- [ ] After 30 minutes the bubble is gone on both clients; A relogging removes it at once
- [ ] Not verifiable from a stock client: once A's bubble has faded (the client then sends `csp_e`), a
      `csp` A still sent would no longer be shown to the map (`SpeechBubbleTests`). A stock client stops
      sending `csp` there

### Whispers and friend messages

Two characters, A and B, on the same channel, then on different channels.

- [ ] A whispers B while B is offline. A sees the whisper once, then the notice that B is not playing
- [ ] B logs in and A whispers B at once, also right after A whispered B while B was still
      away: the whisper arrives. The same for a friend message to a friend who has just logged in
- [ ] A whispers B several times in a row: every whisper arrives, in order
- [ ] A blacklists B, then whispers B straight away: A is refused with the blacklist message and B
      receives nothing. A removes B from the blacklist and whispers again: it arrives
- [ ] A types `$Adding B` (or the client language's alias): B is asked "Become friends with A?",
      and confirming makes them friends. `$Adding Nobody` answers "Unknown person."
- [ ] A asks B to be friends twice, more than 5 seconds apart, and B answers No to both questions: A reads
      the refusal once and is asked nothing
- [ ] B whispers A from another channel and A types `$bl B`: B is on A's blacklist, and B's next whisper is refused
- [ ] A has several friends, some online, some not: the friend list shows each with its name
      and the right online state; a friend message to an online friend arrives, to an offline
      friend shows "friend offline"
- [ ] B logs out while A has B's conversation window open; A's friend messages from then on,
      including the first ones, each show "Friend is not online"
- [ ] The blacklist window lists every blocked character by name
- [ ] Blacklist a character already on the list: "The character has already been blacklisted."
      and the list is unchanged
- [ ] With 50 characters on the blacklist (seed `CharacterRelation` rows of type -1), blacklisting
      one more gives "Because you already have 50 people on your blacklist, you cannot add any more."
- [ ] Blacklisting a member of your own party gives "You cannot blacklist party members.", and of
      your raid team "You cannot blacklist members of your raid group."; neither is added
- [ ] A and B are friends and B logs in: A reads "B is online" as a yellow chat line, and B shows
      as online in A's friend list
- [ ] B is on another channel and that world server is killed: within half a minute B turns offline in A's
      friend list and family list. The same when B's client is closed during a move between channels
- [ ] B logs out while the master server is stopped: B turns offline in A's lists once it is started again
- [ ] Friends A on channel 1 and B on channel 2, both in A's family. Hold B's world server still for half a
      minute (`kill -STOP`, later `kill -CONT`). Once B shows offline for A, and before the server goes on, A
      dismisses B from the family and sends B a note. Within 20 seconds of B's server going on, A sees B online
      again, and B has no family left, over the head or in the window, and gets the note, all without logging in
      again
- [ ] A sends B a note while B's client is still loading into the world: once B is in, the note is in the mail list
- [ ] A whispers to B while B's client is still loading into the world: the whisper shows in B's chat once B's map is on screen
- [ ] Choose a character and freeze the client before the map shows (suspend its process), then wait a minute: the world
      server logs that the game was never started and closes the connection. A client that enters normally stays connected
- [ ] A and B in one family, on two channels. Hold B's world server still for ten seconds while A says numbered lines in the
      family chat: once the server goes on, B reads every line, in the order A said them
- [ ] A and B are friends. A logs out at the moment B enters the world: B's friend list shows A offline

---

## Family

### Family member list

- [ ] Family window > member list: a member who left three hours ago reads "(3 hour(s) ago)" after the name, one who
      left two days ago "(2 day(s) ago)", one who just left "(within 1 hour(s))"; a member online reads none of them
- [ ] A member who has not logged in since the update that added this shows no time

### Founding a family

Three characters with a class (not Adventurer) and no family, in one party, next to the
family NPC (Mimi Mentor in NosVille, dialog 3). The asker carries 200 000 gold.

- [ ] Families > "I want to start a family." opens an "Enter a family name." box
- [ ] Confirm with a 3 to 14 character name: everyone on the channel reads "Congratulations!
      The '<name>' Family has been created!", 200 000 gold leaves the asker, and the asker
      gets `<name>(Familyhead)` and the other two `<name>(Familydeputy)`
- [ ] With only two in the party the NPC answers "You need three members in your party."
      and no box opens
- [ ] A party member already in a family, an Adventurer in the party, less than 200 000
      gold, a taken name, or a name of 2 or 15+ characters each get their own message and
      found nothing

### Disbanding a family

The head of a family next to the family NPC.

- [ ] Families > "I want to disband my family." asks "Are you sure you want to disband your
      family?"
- [ ] Confirm: the head reads "Family disbanded." and every member's family tag disappears
- [ ] A deputy, keeper or member, or someone with no family, gets "Only the family head can
      disband a family." and no question

### Family warehouse

A family with a warehouse: buy one as in "Family extensions", or set `Family.WarehouseSize`
to 21 (or 49). Members stand next to Salim (vnum 1431, dialog 462).

- [ ] With `WarehouseSize` 0, "Open Family Warehouse" shows "You are not qualified to use the
      warehouse."
- [ ] With a warehouse, it opens "Family's warehouse" with `0/21` and the inventory beside it
- [ ] Dragging a stack in stores it with its amount shown and empties the bag slot; the
      counter goes to `1/21`
- [ ] Dragging it to another warehouse slot moves it and leaves the old slot empty
- [ ] Dragging it back into the bag returns the whole stack and empties the warehouse slot
- [ ] Closing and reopening shows the same contents; another member sees them too
- [ ] A member whose rank has no warehouse rights gets "You are not qualified to use the
      warehouse."; with deposit-only rights they can put items in but not take them out
- [ ] An untradable item, or equipment bound to the character, stays in the bag when
      dragged onto the warehouse, and "This item could not be put in the warehouse." appears
- [ ] A quest item (a Black Diamond Key, `$CreateItem 1216`) stays in the bag and "You cannot
      store quest items in the warehouse." appears
- [ ] With a full bag, dragging a stack out leaves it in the warehouse
- [ ] Two members dragging the same stack out at once: only one of them receives it
- [ ] A weapon with shell options dragged in, then out by another member, keeps its options for
      them, also after a relog
- [ ] With the warehouse open on two members, one takes an item out and the other drags that same item: it
      leaves the second window and nothing lands in the bag. Dropping an item on a slot the other member
      has filled shows what is there.
- [ ] Disbanding the family empties its warehouse
- [ ] "View Warehouse History" opens the history window: every deposit shows as "List
      <name> > <item> X <amount>Piece" and every withdrawal as "Remove ...", newest first, with
      "(within 1 hour(s))" or "(N hour(s) ago)" / "(N day(s) ago)"
- [ ] The history keeps the newest 200 entries; scrolling to the bottom shows the 200th
- [ ] With the window open, another member's deposit appears at the top after pressing Update
- [ ] A member whose rank may not read the history (family settings) gets "Not authorised."
      instead of the window; the head and assistants always see it
- [ ] The family's own history window (fhis) still leaves warehouse entries out
- [ ] A member who has taken items out 100 times since 5 AM gets "The daily limit for using the
      warehouse (100 times per player) has been reached..." and the item stays; another member can
      still take items out. Seed the removals as `WareHouseRemoved` rows in `FamilyLog`.
- [ ] Once the family has 200 removals since 5 AM, every member but the head gets "The daily limit
      for using the warehouse (200 times per family) has been reached..."; the head still takes items
      out, and anyone can still put items in

### FXP Booster

- [ ] Use an FXP Booster (5738–5741): "FXP Booster (N Days) effect activated" shows in the chat and one
      booster is used up
- [ ] With the booster running, a family member reaching level 30 adds 1 200 family experience to the
      family history instead of 600; a time-space's family experience is doubled the same way
- [ ] A family member who reaches level 30 from a time-space's clear reward (not from its last kill) adds the same, and
      the family window of a member on another channel shows the new level
- [ ] A second booster used while one runs is used up and adds its days

### Family extensions

The parser fills `FamilyUpgrade` only when `packet.txt` holds the family manager's list, e.g.
`n_inv 2 2089 0 9679|2|0 ... 9697|2|18`. Seed a family as in "Family membership" with
`FamilyLevel` set per check, and stand next to Salim (vnum 1431, dialog 462) as its head.

- [ ] "Purchase Family Extensions" opens a shop window with four rows: Family Warehouse
      (Level 1/2) and Increase Max. Family Members (Level 1/2), whatever the family level
- [ ] Double-clicking a row asks for the amount with its price: 500 000, 2 000 000,
      5 000 000, 10 000 000
- [ ] At level 2, buying the warehouse takes 500 000 gold and shows "Purchased: Family
      Warehouse (Level 1)"; "Open Family Warehouse" then opens at `0/21`
- [ ] A row the family is below the level for: "Your family level is insufficient.", gold
      unchanged
- [ ] At level 7 with that warehouse, the second warehouse row expands it to `0/49`
- [ ] At level 5, the first member row raises the family window's member count to `/70`;
      at level 9 the second raises it to `/100`
- [ ] With less gold than the price: "Insufficient Gold available.", gold unchanged
- [ ] As a deputy: "Only the family head can purchase it.", gold unchanged
- [ ] Clicking a row already bought: "This has already been purchased."
- [ ] A member logged in on another channel sees the new member limit in their family
      window without relogging
- [ ] Double-clicking a row quickly takes the gold once and buys it once

### Family membership

Found a family as above, or seed one: a `Family` row, then a `FamilyCharacter` row per
member (`Authority` 0 head, 1 assistant, 2 manager, 3 member). Log two members in on the
same map.

- [ ] Each member sees the other's tag under their name as `Name(Rank)`, the rank once and
      in the client's own wording (`Testers(Member)` for a plain member), and nothing
      printed after it
- [ ] A third character arriving on the map after them sees both tags at once, without
      any family change happening first
- [ ] Your own tag shows under your own name after character select, with the rank once
      and nothing after it
- [ ] A character with no family has no tag, and nothing in its place
- [ ] Opening the family window shows the name, the head, the level bar and the notice,
      with the notice's spaces intact
- [ ] With one member in the game, log the other in: the first sees a yellow chat line that
      the member has logged in, with their rank (head, deputy, keeper or member), just before
      the member turns online in the family list. A member who is also a friend gives the
      friend's online line first, then this one
- [ ] Logging that member out only greys them in the family list, with no chat line

### Messenger rankings

The Messenger window (`N`) has three ranking tabs. The master server builds them once a day at 5 AM
server time and stores them for every channel; a master that was off at 5 AM builds them when it starts. A value
changed in between only shows the next day, also after a restart.

- [ ] Stay in the game over 5 AM: within a minute the three tabs show the new lists without a relog
- [ ] Popularity List: characters by the compliments of this month, highest first, as rank, level, name and
      count; a hero level shows as `Lv80(+7)`
- [ ] Rep. Rankings: the same by the reputation gained this month; reputation lost or spent is not taken off
- [ ] CP Rankings: the same by the contribution points earned this month; paying a raid entry or dying in Glacernon
      lowers the points left in the record box, not the points of the month and not the place in the list
- [ ] Restart one of two channels after a character on the list gained reputation: both channels still show the same
      three lists until the next 5 AM
- [ ] At 5 AM on the 1st, compliments go back to 0 (record box, and "Popularity rankings have been reset." for a
      player who had some) and both lists start again; the reputation itself stays
- [ ] Ten minutes later one parcel from the game arrives, also for players who are offline: "Reward Box: Popularity
      Rankings" for the first 3 of the month that ended, "Reward Box: Reputation Rankings" for the first 100 and
      "Reward Box: Score Rankings" for the first 10 in contribution points. Restarting the master sends nothing twice.
      The first month a server closes pays nothing
- [ ] A character with 0 in a list's value is not in that list
- [ ] Characters of a game master account are in none of them, however high their values
- [ ] Above 5 000 000 reputation, the icon next to the name and in the reputation window follows
      the character's place in Rep. Rankings: 4th to 20th, 21st to 50th and 51st to 100th each draw
      their ranked icon (icons 30, 29 and 28); 3rd, 2nd and 1st draw Ancient, Mysterious and
      Legendary Hero (icons 31, 32 and 33, named in the Character Info tooltip); past 100th keeps
      the highest Elite icon, and a ranked character under 5 000 000 keeps its band's icon

### Record box and information cards

The record box is the grey box under Mana in the character window (`P`). A card opens with a right-click
on the HP bar of the selected target.

- [ ] The record box shows the character's kills, deaths, popularity, monthly CP and CP left as they stand
      in the `Character` row, right after login and after a relog
- [ ] Have another player compliment you: Popularity goes up by one at once
- [ ] Defeat an enemy player in Glacernon: K, monthly CP and CP left change at once, and the victim's D and points too
- [ ] Defeat a monster in Glacernon: monthly CP and CP left go up at once, K stays
- [ ] Another player's card shows the family with the rank, both CP numbers, the Arena of Masters points and,
      on its own line, the number of entries left
- [ ] Your own pet's card opens with the same numbers as its page in the character window (`P`), and its
      name; a partner's card counts the gear it wears
- [ ] A monster's card shows the level and health of that very monster, also in a time-space that gives it another level
- [ ] The Family tab lists the family history right after login, without pressing Update

### Family chat and shout

Same seeded family, with a third character outside it.

- [ ] `:hello` from any member shows in every member's Family tab as `[Name]:hello`,
      and nowhere for the outsider
- [ ] A member on another map sees the line with the sender's name in it
- [ ] `%Familyshout hello` from the head or an assistant puts `<Family shout> hello`
      in the middle of every member's screen, in the reader's language
- [ ] The same shout from a manager works only while the family lets managers shout; a
      plain member, or a manager while the family forbids it, gets "You are not authorised to
      change the family shout." and nobody sees a shout

### Family invite, leave and dismiss

Same seeded family, plus a second account whose character has no family, both on the
same map.

- [ ] Delete a family member's character: the others' family window counts one member less. Delete the head's:
      the client says the family head cannot leave, and the character stays
- [ ] `%Familyinvite <name>` from the head asks the other player whether to join the
      family; Confirm puts `Testers(Member)` under their name on both screens and every
      member reads `<name> has joined your family.`
- [ ] Cancel tells the head the player does not want to join
- [ ] `%Familyinvite <name>` from a character with no family does nothing at all
- [ ] A plain member's invite, a manager's while the family forbids it, an invite to
      someone in another family or blocking family requests, and an invite into a full
      family each give their own message and send nothing
- [ ] `%Familyinvite <name>` to someone already in the inviter's own family gives "Player is
      already a member of this family." and sends nothing
- [ ] Blacklisting a member of your own family, from the friends window or from their
      character menu, gives "You cannot blacklist family members." and adds nobody; a player
      from another family is blacklisted as usual
- [ ] `%Familyinvite <name>` from the head in Glacernon (the angel citadel, map 130) gives "You cannot
      invite new family members while you are in Glacernon." and sends nothing
- [ ] `%Familyleave` from the member asks "Do you really want to leave your family? (You cannot
      join a new family for one day.)"; No changes nothing, Yes says they left and the tag
      disappears on both screens. From the head it says the head cannot leave
- [ ] `%Familyinvite <name>` to that member within a day gives "Player cannot join a family yet." and
      sends nothing, also after they log in again. The wait is their row in `FamilyWait`: with
      `EndsAt` in the past the invite goes through. A dismissal starts the same wait
- [ ] A party member within that day keeps the party from founding a family: the founder reads
      "<name> cannot found a family yet."
- [ ] After the head disbands a family, the head and the deputies wait three days and the others one
- [ ] With the Family tab open, a member who leaves or is dismissed sees the tab empty at once, with "You
      don't belong to a family!" and no family name, head or level
- [ ] `%Familydismiss <name>` from the head or an assistant removes a lower rank and
      the tag disappears; nobody can dismiss the head or their own rank

### Family ranks and permissions

Same seeded family, with a plain member on the same map as the head.

- [ ] `%Familydeputy <name>` from the head says a new deputy was appointed and the
      member's tag becomes `Testers(Familydeputy)`; a third deputy is refused, and the same
      command on a deputy says "Dismissed" and makes them a member again
- [ ] `%Familydeputy <new> <former>` with two deputies swaps them; a second name that is no
      deputy cannot be found
- [ ] `%Familykeeper Appointment <name>` from the head or a deputy appoints a keeper, and a
      fourth keeper is refused; `%Familykeeper Dismiss <name>` says "Dismissed" and makes them
      a member again; a deputy cannot change the head or another deputy
- [ ] `%Familykeeper Appointment <name>` from a keeper or a plain member gives "You are not authorised to
      change the family keeper." and changes nothing
- [ ] `%Familyhead <name>` from the head to a deputy says the head changed and swaps both
      tags; to a plain member it says only a deputy can become head
- [ ] The family window's member list shows every member with level, class, rank and who
      is online, and changing a rank there does the same as the commands
- [ ] With the head's member list open (Family tab, Family management), another member
      logging in turns their line white at once and logging out greys it again, and a
      member levelling up shows the new level without reopening the window
- [ ] Ticking a keeper or member permission in the family window as the head keeps it
      after reopening the window and relogging, and the keeper's invite and shout follow it

### Family notice, daily message, titles and head gender

Same seeded family, with a plain member on the same map as the head.

- [ ] `%Notice <text>` from the head or an assistant shows the text as the notice in the
      family window of every member; a keeper's works only while the family lets keepers
      post notices, and a plain member's says they are not authorised
- [ ] `%Today <text>` from any member shows as that member's line in the family window's
      member list
- [ ] `%Title <name> <rank>` from the head changes that member's title in the member list;
      a name outside the family says it cannot be found, and nobody else can give titles
- [ ] The member given the title sees "The family head has given you a title.", also when they
      are on another channel; nobody else does
- [ ] `%Gender <0|1>` from the head switches the family's titles to the matching set and
      clears every member's title

### Family changes keep what was saved elsewhere

Same seeded family, with the head in the world. Before **each** command below, raise the
family and a member behind the session's back, with a new value every time. This stands in
for experience earned on another channel since the head's window was last refreshed:
`update "Family" set "FamilyLevel" = "FamilyLevel" + 1, "FamilyExperience" = "FamilyExperience" + 100 where "Name" = 'Testers';`
`update "FamilyCharacter" set "Experience" = "Experience" + 100 where "CharacterId" = <member>;`

- [ ] After each of `%Notice <text>`, `%Today <text>`, a permission tick, `%Title <name> <rank>`,
      `%Familydeputy <name>` and `%Gender <0|1>` as the head, the family window shows the level
      just set and the two rows still hold the raised level, experience and contribution
- [ ] `%Familydismiss <name>` removes the member's row and leaves the family row as it was
- [ ] With the head in the world and the Family tab open, swap the ranks behind the session
      (`Authority` 3 for the head, 0 for the member), then type `%Notice <text>` as the former head:
      the hint stays as it was, and the window and the tag under the name now show the stored ranks
- [ ] The same demoted character then gets the ordinary refusals: `%Familydismiss <name>` says they
      are not authorised, and ticking a permission changes nothing

### Family history, ranking and daily message windows

Same seeded family, with a plain member on the same map as the head, and at least two other
families in the database with different levels.

- [ ] Opening the history tab of the family window as the head lists the family's events
      newest first (joins, leaves, appointments, permission changes, daily messages, member
      level milestones), each with how many hours ago it happened
- [ ] With the history window open, `%Familyinvite` a new member and accept: the history
      refreshes on its own and the join is at the top, also on the other member's open window
- [ ] As a plain member, the history tab shows nothing while "members can read the history"
      is unticked, and the entries once the head ticks it; a keeper follows the keeper box
- [ ] In the family ranking window, More / FXP Rankings lists families by level, then experience, with
      rank, name, level and experience; families with the same level and experience share a rank
- [ ] More / Reputation Rankings lists families by the summed reputation of their members
- [ ] Current Rankings / Cur. FXP Rankings lists the family experience earned since 5 AM on the 1st, and goes up
      after a family mission; a family that earned nothing is not listed
- [ ] Current Rankings / Angels and Demons list the families of that side with one point for each enemy
      player defeated in Glacernon this month
- [ ] After 5 AM on the 1st, the Monthly Rankings tab shows those three lists as they ended and the Current ones are empty
- [ ] Within a few minutes after 5 AM on the 1st (5:05 or 5:06), the family that came first for experience (level 6 or higher), and the first of the
      angels and of the demons (level 4 or higher), have "1st Place in Monthly ... Rankings" completed with today's date
      under Missions / Ranking Achievements, and a line in the family history. After 5 AM on the next 1st it is open again
- [ ] A family that came first last month gains 10% fewer points in that Current ranking, 20% after two months in a row, up to
      50%; its family experience bar still fills at the full rate
- [ ] Spire Catacombs is empty
- [ ] The daily message button in the family window opens the input box for a member; a
      character without a family gets nothing

### Family history log

Same seeded family, with a plain member on the same map as the head. Each row also appears
in the family window's history tab (see "Family history, ranking and daily message
windows"); the table shows the stored arguments:
`select "FamilyLogType", "FirstArgument", "SecondArgument", "ThirdArgument", "FourthArgument", "Timestamp" from "FamilyLog" order by "Timestamp";`

- [ ] `%Today <text>` from a member writes a row of type 1 with arguments `<name>`, `<text>`; a second
      `%Today` from the same member before 5 AM says "The 'Quote of the Day' has already been
      published. (Possible again from 5 AM)" and leaves both the member list line and the table
      unchanged; after 5 AM the member can write again, even if the last one is an hour old
- [ ] `%Today Hello family` shows "Hello family" in the member list and the history, with a space
- [ ] Win an Instant Combat, or a raid that is one of the day's missions, as a family member: the chat says in yellow that
      you received 200 action points and your contribution in the member list grows by 200. A second win that day gives
      nothing, a first win of another mission does, also when the family has finished that mission already
- [ ] Completing a family mission writes type 15 with its name's quest number, and the history tab says
      "Family mission [<name>] completed"
- [ ] A member going from champion level 9 to 10 by a kill writes type 14 with `<name>`, `10`, and the
      history tab says "<name> > 10 champion level achieved"; 10 to 11 writes nothing
- [ ] Accepting a `%Familyinvite` writes type 11 with `<inviter>`, `<newcomer>`; cancelling
      writes nothing
- [ ] `%Familyleave` from the member and `%Familydismiss <name>` from the head each write
      type 10 with the name of whoever left; the head's refused leave writes nothing
- [ ] `%Familykeeper Appointment <name>` from the head writes type 9 with `<head>`, `2`, `<name>`; a refused
      appointment (a third deputy) writes nothing
- [ ] Ticking "keepers can read the history" in the family window as the head writes
      type 8 with `<head>`, `2`, `4`, `1`
- [ ] Levelling a family member from 29 to 30 writes type 6 with `<name>`, `30`; 30 to 31
      writes nothing, and every level past 80 writes one row
- [ ] Upgrading a weapon or armour from +4 to +5 at the upgrade NPC writes type 7 with `<name>`,
      `<item vnum>`, `5`, and the history tab shows "<name> has successfully upgraded the item
      <item>+5"; a +3 to +4 success, a fixed roll and a failed roll write nothing

### Family experience

Same seeded family, with the head and a plain member both in the world and the head's family
window open. Stage the member and the family with both characters logged out, since a character
is saved when it leaves:
`update "Character" set "Level" = 29, "LevelXp" = 1060199 where "Name" = '<member>';`
`update "Family" set "FamilyLevel" = 1, "FamilyExperience" = 79800 where "Name" = 'Testers';`
`update "FamilyCharacter" set "Experience" = 0 where "CharacterId" = <member>;`
The member is then one experience point short of level 30 and the family 200 short of level 2
(`79 800 / 80 000`). `$SetLevel 30` does not stand in for the kill: it sets the level without the
member earning it and gives the family nothing. Any kill that gives the member experience will
do; a monster ten or more levels below gives a tenth of its experience, so pick one that is
worth at least 10.

- [ ] Before the kill the family window shows level 1 with `79 800 / 80 000`
- [ ] The member kills a monster and reaches level 30: the level bar in the family window of
      both characters moves on its own to level 2 with `400 / 96 000`, without reopening it
- [ ] Another player on their map is sent both members' family tags again with level 2
- [ ] Both read "Family level increased to 2!"; the member is sent it right after their own
      "Your level has increased."
- [ ] The history tab gains three lines, newest first, on both screens without reopening it:
      "Reached family level 2!", "<member> has earned 600 action points!" and the member's
      level 30 line; the table holds type 5 with `2`, type 4 with `<member>`, `600` and type 6
      with `<member>`, `30`
- [ ] The family window's member list shows 600 as the member's experience and 0 as the head's
- [ ] With the family at `0 / 80 000` instead, the same kill only moves the bar to `600 / 80 000`
      and writes the type 4 and type 6 lines: no level-up message, no type 5 line
- [ ] Reaching 31, or 20, gives the family nothing; reaching 40 gives 800
- [ ] With the head on the second channel, the head's window, history and "Family level
      increased to 2!" follow in the same way
- [ ] What is gated on the family level follows: with the head next to Salim (see "Family
      extensions") and carrying 500 000 gold, the first Family Warehouse row is refused before
      the kill with "Your family level is insufficient."; after the kill, without logging out,
      the same row is bought
- [ ] Logging both characters out and in again shows the same level, bar and history
- [ ] Not verifiable yet: experience from time-spaces and raids, which do not exist yet. Winning
      an Instant Combat only counts toward the daily mission (see "Family missions")

### Family achievements

Run the parser's quest import first. `/mnt/project-files/family-quests/reset-family-quests.sh quote`
seeds the family above with 19 of the 20 quotes of the day. The family window's Missions button
opens the list; its Achievements tab holds them.

- [ ] The list keeps the state it had when the window was first built, so pick another entry in
      the filter after logging in: "Enter 20 Quotes of the Day" moves to the top with
      "[Progress: 19/20]"
- [ ] `%Today <text>` with the window open: the 20th quote completes it ("[Completed: <date>]"),
      "Enter 100 Quotes of the Day" shows 20/100, everyone online sees "Family Testers unlocked
      achievement: Enter 20 Quotes of the Day", in the family or not, and its 10 000 FXP takes the family to level 2,
      which also completes "Family Level 2 Unlocked" with its own message
- [ ] Levelling a member up to fill the bar instead also completes "Family Level 2 Unlocked"
- [ ] Logging in again keeps every completed date and the 20/100 count
- [ ] Not verifiable yet: the other achievements (raids, Rainbow Battle, time-spaces), which have
      nothing that counts them yet

### Family missions

Run the parser's quest import first. `/mnt/project-files/instant-combat/reset-family-mission.sh`
puts Tester's family at 9 of the 10 Instant Combats of "[Daily] Complete 10 Instant Combats".
Open the family window's Missions button and pick "Daily Challenges" in the filter.

- [ ] The mission shows "[9/10] (Total: 0)"
- [ ] Every other mission the family's level allows shows its count from 0, such as "[0/5] (Total: 0)"; the red
      "[Requirement: ...]" line is only on missions above the family's level and achievements whose previous one is missing
- [ ] The window's Rewards tab lists the highest level of each upgrade bought from the Family Manager and of each bonus won,
      with "[Effect active]". Using an FXP Booster adds it at once with the hours, or from 24 hours on the days, it still runs
- [ ] Winning an Instant Combat completes it: every member sees the unlock message, the family
      gets its 3 000 FXP and the entry shows today's date
- [ ] A second win by the same member on the same day does not count
- [ ] At 05:00 server time, not at midnight, a finished daily mission shows as not started, with its
      total kept. A member who stays online sees it within a minute. An unfinished one keeps its count
- [ ] Winning the Mother Cuby raid moves "[Daily] Complete the Mother Cuby Raid 5 Times" to
      "[1/5]" and leaves the other raids' missions untouched
- [ ] A second Mother Cuby win by the same member on the same day does not count; another
      member's win does
- [ ] A raid win writes nothing to the family history: its "Raid" line is for Glacernon family
      raids
- [ ] `/mnt/project-files/family-glacernon-kills/run.sh <checkout> <outdir>` puts the family at 9 of
      the 10 kills of "[Daily] Defeat 10 Enemies in Glacernon", with Tester watching and a family
      member and a demon logged in by bots in the angel citadel. When the member defeats the demon,
      the mission shows today's date and "(Total: 1)", and the family level bar moves by its 1 000 FXP
- [ ] A kill between two players of the same faction does not count
- [ ] A Mother Cuby raid opened with the Raid Seal of Hardcore Mother Cuby (13259) moves "[Daily/Hardcore] Complete the
      Mother Cuby raid 5x" and "Defeat [Hardcore] Mother Cuby 5000x" instead, not the ordinary mission

### Family bonuses

Run the parser's item import (it writes each bonus prize item's BCards) and quest import (it links
each family quest to its bonus prize item) first. Completing 5000
heroic raids is not practical, so mark achievement 9116 ("Defeat [Hardcore] Ginseng 5000x", prize
"Dodge Boost (Level 1)") and 9125 ("Defeat [Hardcore] Glacerus 5000x", prize "Gold Boost (Level 1)")
completed for the family by giving their `FamilyQuestProgress` rows a `CompletedAt` date, then log in
a member.

- [ ] The member's dodge is 50 higher than outside the family, and monster gold is 2% higher
- [ ] With 9123 ("Max HP Boost (Level 1)") marked too, the member's maximum HP is 2500 higher
- [ ] With 9132 ("Champion XP Boost (Level 1)") marked, a member with a champion level earns 3% more
      champion XP: a level 60 monster 2004 gives 173 instead of 168 (scene:
      `/mnt/project-files/pr-shots/family-champion-xp/scene.sh`, `HEROXP=827` shows 0.10% against 0.11%
      in the Character Info window, key P)
- [ ] With 9126 ("Increased Damage to Demons (Level 1)") marked, a member's skill of a fixed damage takes 3% more
      from a demon; 9127 does the same for angels, and 9133 and 9134 give 2% each against high-level dragons
- [ ] Leaving the family takes the bonuses away
- [ ] Not verifiable yet: NosMate and
      Celestial Spire Catacombs bonuses, which NosCore has nothing to apply to

---

## Instances

### Time-space entrances

The parser points every time-space stone it imports at `timespace-<id>`, the time-space id
the stone announces written with at least two digits, so `timespace-01.csx` runs the level 5 stone. A stone
without a matching file stays shut. For a test stone anywhere else, add a `ScriptedInstance`
row with `Type` 0 (time-space) on a map you can reach, its `Script` naming a file in the world
server's `instances/` folder without the extension (`timespace-sample` runs `instances/timespace-sample.csx`).
The script holds the level range, required items, rooms and start coordinates. Stand on the
stone.

A script is C# compiled into the world server and runs with the server's full rights, the
same trust as the server's own code, so only the operator should be able to write to
`instances/`. Only files directly in that folder are loaded: a `Script` such as `../x` or
`sub/x` is refused.

- [ ] Point the stone's `Script` at a file that is not in `instances/`: standing on the stone
      opens no panel, and the world server logs no error about it

- [ ] A `Script` of `../timespace-sample` opens no panel, and the world log says it is not a
      script name

- [ ] Walking onto the stone opens the time-space panel with its name and level range, and
      empty reward slots when the script declares no rewards
- [ ] A character outside the level range is refused with a message and stays put
- [ ] A character without the required items is refused with a message and keeps what
      they had
- [ ] Short of the Seeds of Power a stone asks for (Time-Space 3 asks one): START shows "You don't
      have enough Seeds of Power." in the centre, "Oh! I need N Seeds of Power for the mission."
      in the chat and the "Could not execute the energy field." box, and nothing is taken
- [ ] With the items, START moves you into the first room at its start coordinates
- [ ] The required items leave the inventory, across stacks if split, and no more than asked
- [ ] Entering with Seeds of Power: the chat shows "You have used Nx Seed of Power." in yellow, N
      being what the stone asks for
- [ ] A `Script` naming a missing or broken file opens no panel, and the world log says why
- [ ] START says "You have used 2 Seed of Power" in the chat for a stone asking two seeds

#### Joining a party member inside

Two characters in a party, both able to enter time-space 16 (Sunny Meadows, two Seeds of Power
each). The leader enters it and stays in the first room.

- [ ] The member walks onto the same stone: instead of the panel, "Do you want to join your party
      members?" asks Yes or No
- [ ] No opens the usual panel; START from it opens a run of the member's own
- [ ] Yes takes two of the member's own Seeds of Power, says so in the chat and puts the member in
      the leader's first room within four cells of the start, on the leader's cell only by chance, the room map
      showing the first room
- [ ] The member leaves with the mission window's exit button before the start, walks back onto the stone and
      answers Yes again: the room map, the mission window and its exit button are all there again
- [ ] The member walks onto the first room's way out before the leader starts: "Cannot move
      before mission start." shows and the member does not move; no start question is asked
- [ ] The leader takes the way out and answers Yes: the leader alone gets the opening talk, the
      member's clock starts running, and the member can now go through the doors alone
- [ ] The leader leaves the time-space before starting: the member's way out asks the start
      question instead
- [ ] Party of three, A inside: B and C both have the question open. B says yes, then C says yes: both end up beside A
- [ ] A member outside the party, or a party member standing on another time-space's stone, gets
      the usual panel
- [ ] Yes without two Seeds of Power says which item is missing and leaves the member where they
      stand
- [ ] Once the leader has answered Yes to the start question, the member walking onto the stone
      gets the usual panel, not the join question
- [ ] A Yes to the join question given after the leader started says "The mission has already
      started so you cannot join anymore.", keeps the member's Seeds of Power and leaves them outside

A clock waiting for the start is not drawn, for the member as for the leader, though the traces
draw it held (`evnt 1 -1`).

#### Cleared stones

Run the parser again first, so every stone row carries its time-space number (`TimeSpaceId`).
A level 15 character on NosVille Meadows (map 2) sees time-spaces 1 to 4.

- [ ] Clear time-space 4 (The Defence of NosVille): back on the meadow its stone shows as done on
      the minimap, the stones you have not cleared still show as open
- [ ] Log out and back in: the stone still shows as done; another character of the account sees it
      open
- [ ] Fail time-space 1 or walk out of it: its stone stays open
- [ ] With a level 14 character, look at time-space 6 (level 15) on the minimap of map 3: it is
      drawn as locked; reach level 15 and change map: it is drawn as open; clear it: it is drawn as
      done
- [ ] Open the panel of a stone the character has cleared and of one it has not: compare how the
      two panels show it
- [ ] In time-spaces 39, 51, 52, 54, 56, 58 and 62, target a monster its script names in `MonsterLevel`: its
      panel shows that level (253 is level 55 in 39, 116, 119 and 122 are level 56 in 52, 147 is level 59 in
      58), not the level it has in the field. In 52 the 122s of the two-minute hold-out on map 4615 are level 60
- [ ] Hit a monster, then step onto a time-space stone within 16 seconds: no panel opens and the
      yellow chat line "You cannot enter when you're in combat." shows; after 20 seconds without
      fighting the panel opens
- [ ] Enter time-space 6 (or any on map 4100) several times: the first room puts you on a
      different cell each time, always within four cells of (11, 11) in both directions, never at
      the room's edges or on a wall
- [ ] Not verifiable yet: whether each member of a party draws their own cell. Only the leader
      enters through the stone; the traces hold no member's first arrival

#### Stones that need another one cleared first

Time-space 9 (The Kovolt Riot, map 6, level 18) stays shut until time-space 6 (The Maze) is cleared.
Use a level 18 or higher character that has not cleared time-space 6, with a Seed of Power.

- [ ] Open time-space 9's panel: compare it with the panel of a stone the character can enter, and
      note how the client shows the stone as shut
- [ ] Press START: "Some Time-Space Stones have not been completed." shows in the middle of the
      screen, the character stays on the map and keeps the Seed of Power
- [ ] Clear time-space 6, come back and open time-space 9's panel again: it shows as open and
      START moves the character into the first room
- [ ] Log out and back in after clearing time-space 6: time-space 9 still lets the character in
- [ ] Not verifiable yet: other stones that need one cleared first. Only time-space 9 has been
      captured shut for that reason, no client data lists such requirements, and how the minimap
      draws a stone shut this way is not captured

### Time-space stone items

An item with effect 140 opens the time-space named by its effect value (`timespace-<value>`)
where its user stands, with no panel. Gate 1, Gate 2 and Gate 3 (vnums 1184-1186) open
`timespace-624`, `-625` and `-626`, the Jerico gates. Give a level 30+ character one with
`$CreateItem 1184` on a normal map.

- [ ] Double-clicking Gate 1 moves you straight into the lobby; the clock only starts, at 3:20,
      when you step through its portal into the first room
- [ ] Each room has Scarecrows (Gate 1); clearing a room opens the door to the next, and the
      last room's exit ends the run with Mission Clear
- [ ] Gate 3 ends with Jerico after the 190 s survival room; killing him wins the run
- [ ] After a win the gate is gone from the inventory; after a time-out it is still there
- [ ] Leaving the run puts you back where you used the gate
- [ ] Using a gate inside a time-space, raid or miniland says it cannot be used here
- [ ] A character under level 30 is refused with the level message and keeps the gate
- [ ] Using a gate, or a time-space stone, while in a raid team says "Team member cannot enter Time-Space Stone." and the
      character stays outside
- [ ] Not verifiable yet: the other effect 140 items (partner and specialist time-space stones,
      Tombstone Gate and so on) have no script yet, so they say the time-space does not exist

### Hidden time-spaces found with a Dowsing Rod

A map that a hidden time-space stone's data names (DATA[5] of an effect 930 item) hides an energy
field. On Earth Tunnel -3 (map 115) that is the Basilisk stone (1833, time-space 529). Give a level
65+ character `$CreateItem 2155 10` (Dowsing Rod), `$CreateItem 1317` (Basilisk Time-Space Piece)
and 10 Seeds of Power (1012), then go to Earth Tunnel -3.

- [ ] Double-clicking the rod draws a 2 s bar; a step cancels it and keeps the rod
- [ ] When the bar ends one rod is gone and, away from the field, an arrow points towards it
- [ ] Walking the way the arrows point, a search within about five cells of the field says
      "You have discovered an energy field." and lights it up
- [ ] Double-clicking the piece before finding the field says it cannot be used; after, it opens
      the Combine window listing the Basilisk stone
- [ ] Producing the stone takes the piece, puts the stone up on the field titled with your
      name, and says the Hidden Time-Space Stone has been created
- [ ] Clicking the stone opens time-space 529's window; START takes the seeds, says the dowsing
      data was reset, takes the stone down and enters the Basilisk entrance room
- [ ] Another player clicking your stone gets nothing
- [ ] Not verifiable yet: what the rod says on a map with no hidden time-space, how long a stone
      stays up, whether party members can enter with its owner, and the other pieces (1318-1320)

### Quests that hide the place to explore

Quests 6100 to 6102 (map 242) and 6119 to 6121 (map 244), "Ancelloan the Creator and Fernon the
Destroyer", name a map but no spot on it. Only the Shining Dowsing Rod (2457, sold by the Priest of
Supply on map 243) finds the spot.

- [ ] In your Miniland or a time-space any rod says "Dowsing Rod can only be used on an ordinary map." and stays
- [ ] An ordinary Dowsing Rod (2155) does nothing there; the Shining one draws the 2 s bar
- [ ] It points the way like the ordinary one does for a hidden time-space, one rod per search
- [ ] Finding the spot completes the quest, and the next quest hides its spot somewhere else
- [ ] Walking around the map without the rod never completes the quest
- [ ] Not verifiable yet: whether the official server names the find an energy field here too

### Glacerus' Ice Seal time-space and the lent specialist card

Quest 5998 lends the player the Battle Monk, Scout or Tide Lord card (4494-4496) of their class for
this time-space, together with its stone (5513). Use a level 80+ swordsman on that quest holding
Elisia's Hair Accessory, and stand by the Frozen Soulstone on Chaos Environment (map 186).

- [ ] Giving the accessory to the Frozen Soulstone and claiming the reward puts the stone and one
      card in the bag: Battle Monk for a swordsman, Scout for an archer, Tide Lord for a mage. The
      card is level 80 and +10
- [ ] Wearing the lent card and pressing the transform key outside the time-space says the character
      cannot transform here, with no transformation bar
- [ ] Double-clicking the stone 5513 on map 186 enters the first room; the clock waits until the
      start is confirmed at the first room's door
- [ ] Inside, the lent card transforms after the 5 s bar and shows its 15 skills
- [ ] The second room opens the "only their power is effective" talk; each fight room opens its
      talk, and closing it brings the guards and "Defeat all the enemies!"
- [ ] In the first fight the fifth kill brings three more guards; the door on opens once all fall
- [ ] The commander's fall clears the last room, takes the rest of his guard away, and closing
      the ice storm talk wins the run; the stone is gone and quest 5999 is done
- [ ] Back on map 186 the transformation ends by itself; the card stays worn and transforming
      again is refused
- [ ] With the card worn, Return Borrowed Power at the Frozen Soulstone says there are
      not enough ingredients; with it taken off, it takes the card and gives the Mystical Glacier Stone (4504)
      and the Scroll of Icy Coldness (5518)
- [ ] Not verifiable yet: whether the card transforms in other time-spaces

### Intermediary seal time-space (81)

The stone stands at (113,162) on map 208 (Valakus' Claws). Use a level 81-99 character holding
20 Seeds of Power. Rooms are named by their place on the minimap grid, the entrance being (5,11).

- [ ] The stone shows "Intermediary seal of the Burning Sword", Lv. 81~99 and 20 seeds; starting
      it takes the seeds and shows "Escape to Exit" with no clock
- [ ] (5,8) is empty of enemies until its talk is closed; clearing the room opens the way on
- [ ] In (5,6) the lever opens nothing; clearing the room opens the west door
- [ ] In (2,8) enemies keep coming every 30 s; after 200 s they leave and the door opens
- [ ] The lever in (2,4) brings two enemies; clearing them opens the door north of (5,6)
- [ ] The lever in (5,1) brings enemies; clearing them says that a door opened somewhere and
      opens the one from (6,3) to (7,3)
- [ ] In (8,3) a talk opens and the exit is open; walking onto it shows Mission Clear
- [ ] In time-space 80, no Smog Cloud waits in the rooms

### Powerless Dust King time-spaces

`timespace-519`, `-520` and `-521` are the three time-spaces of the level 36 Soulstone quests
(2008, 2010 and 2012). Nothing places their stone yet, so add a test stone as described under
time-space entrances with `Script` set to the one to test, and use a level 36+ character.
Rooms below are named by their minimap position from the first room, x to the east and y
negative going north.

- [ ] 519: killing the Morningstar Boing in (-1,-3) opens the door from (0,-2) to (-1,-2)
- [ ] 519: the door from (0,-6) to (0,-7) stays shut until (-1,-2) and (1,-5) are cleared and
      the lever in (-1,-5) is pulled, in any order
- [ ] 519, two players: one pulls the lever in (-1,-5) twice and stays, the other clears (-1,-2) and (1,-5): the
      door from (0,-6) to (0,-7) opens all the same
- [ ] 519: killing the Imp in (0,-7) wins the run even with other monsters alive
- [ ] 520: the door from (0,-3) to (0,-4) opens once the sculpture in (-2,-1) is moved and the
      120 s in (2,-1) is survived, in either order
- [ ] 520: (-1,-5) is empty until the Strong Devil Vampie in (-1,-6) dies, then fills with
      monsters; clearing them opens its door back to (-1,-4)
- [ ] 520: the door from (0,-4) to (0,-5) opens after the sculpture in (1,-6) is moved; killing
      the Large Imp in (0,-5) wins the run
- [ ] 521: killing the Powerless Dust King in (1,-8) wins the run
- [ ] Not verifiable yet: entering from the quest's own stone, which nothing places yet

### Pyjama time-space

`timespace-518` ("What Adventure Awaits?", level 27, quest 2006) is the Yellow Soulstone's
time-space, on the same 21 rooms as `timespace-34`. Nothing places its stone yet, so add a test
stone with `Script` set to `timespace-518` and use a level 27+ character. Its level minimum is
25, not the quest's 27: both captured clears give 75 experience a kill (3 × 25) and a level 27
character loses 4% of the points. The texts below are
the French ones of the log, and rooms are named by their minimap position from the first room,
x to the east and y positive going south.

- [ ] Once the start is confirmed and the second room entered, the clock shows ten minutes
- [ ] (2,-1) and (5,-1) say "Le portail s'ouvrira une fois que tu auras éliminé tous les
      monstres." and open every door when cleared, with "La sortie est ouverte."
- [ ] (4,0) shows a red two-minute clock; clearing it within the two minutes opens its north and
      south doors only and adds three minutes with "Tu as gagné 3 minutes de temps bonus."
- [ ] (5,2) says "Élimine tous les ennemis !"; clearing it opens only its north door, adds two
      minutes and shows the Quick Mission line. Its west door never opens
- [ ] (4,2) holds the exit, open from the start: walking onto it wins with Mission Clear without
      going through the dark trap or the lever room
- [ ] The dark trap (3,2) shows "Le piège des ténèbres ! Tu es piégé pendant 1 minute." and a red
      one-minute clock; killing the Dark Gargs opens nothing, and when the clock ends its three
      doors open with "Le portail s'est ouvert."
- [ ] The lever room (1,2), "Vois-tu le levier au centre ?", opens both its doors when the lever
      is pulled
- [ ] Clear it killing N monsters: Mission Clear shows 60 × N gold (4620 for all 77), and the win
      pays that gold and 50 reputation, whatever the character's level
- [ ] A level 27 character's clear shows "4% of points reduced because of level penalty" before
      the score
- [ ] Not verifiable yet: entering from the Yellow Soulstone (NPC 932), and the mission window's
      one heart and exit goal, since `minfo` freezes this client

### Dark Avenger time-spaces (SP4 stones)

`timespace-404` to `timespace-407` ("Unlimited Hatred", "Hermit", "Black Flame", "Echekaruel
Mysticaron", level 65 to 99) are the time-spaces of the stones 1357 to 1360, handed out by quests
2104, 2111, 2118 and 2132 and cleared for quests 2105, 2112, 2119 and 2133. Use the stone from the
inventory on map 2112 (the Grey Soulstone's room, reached from the Mysterious Soulstone on map 46)
with a level 65+ character. Texts are the French ones of the trace; rooms are named by their place
on the mission map.

- [ ] Each one opens with the MissionStartWhenEnterFirstRoom line, the
      start question, three hearts (two for 407) and a 21 minute clock (25 for 405 to 407)
- [ ] 404 (5,11) and (5,9) say "Attaque des monstres" and keep both doors shut until every
      Sentinel is down; a third Sentinel comes on the second kill, wherever the first two stood
- [ ] 404 (7,9) opens the talk 7321, then Whitney (503) and an Ugly Spearman come with
      "Élimine le boss !"; killing Whitney takes the spearmen away and opens both doors
- [ ] 404 (7,7) opens its west door as it is entered, shows the talk 7322, and Whitney follows the
      player to the exit; the run is lost if she falls
- [ ] 404 (5,7): the lever opens the east and south doors and wakes three Young Moles; the north
      door opens once (5,8) is cleared, (5,6)'s north door once the lever at (3,6) is pulled, and
      (5,4)'s west door once (5,3) is cleared
- [ ] 405 (4,11), (5,11), (5,7), (5,6) and (4,7) hold their doors for three minutes with a
      wave and the EnemiesReinforcements line every 30 seconds, then open them and take the
      leftover monsters away; the first two say "Les monstres deviennent féroces."
- [ ] 405 (5,10): the first of Kupei Karustier and his Weak^Guardian (477) to fall brings another Weak^Guardian
- [ ] 405 (5,9): Kupei (515) follows the player after the talk 7326
- [ ] 406 (6,4) and (8,5) say "Attaque des monstres" and hold for two minutes; the end of (8,5)
      opens (5,5)'s west door and the end of (2,5) its north door
- [ ] 406 (6,3) opens the way north as it is entered and shows the talk 7332; in (5,2) Whitney
      follows the player and Justin (502) stays
- [ ] 407 (5,10): Whitney, Kupei and Justin all follow the player after the talk 7335
- [ ] 407 (5,9) to (5,5) say "Élimine l'ennemi !" and bring more monsters on their third and
      fifth kills; the angel rooms name their angel and the last room "Élimine Echekaruel
      Mysticaron."
- [ ] Reaching the exit shows the PleaseWait line and the closing talk (7324, 7329, 7334, 7338);
      Mission Clear only comes once it is closed
- [ ] The score pays 208 gold a kill and 1950 reputation, and a level 90 character loses 50% of
      the points to the level penalty

### Escorts in a time-space

A script marks an NPC as an escort with `new NpcSpawn(vnum, spot, IsEscort: true)`; Guards in
Danger (`timespace-20`) does it for the five guards (vnum 320) of its last room.

- [ ] An escort stands still until you walk within five cells of it; within about a second a
      sparkle plays on it and it joins you, even in the middle of a fight
- [ ] The NPC to keep alive in `timespace-10` (vnum 317), `timespace-12` (337) and `timespace-14` (332), and
      the second companion of `timespace-15` (337), join you this way and follow you to the last room
- [ ] Once joined, it walks behind you as your pet and partner do, and keeps following when
      you walk across the room
- [ ] A second player in the room sees the escort move with you
- [ ] An escort that joined somebody else does not follow you
- [ ] Take a portal with an escort following you: it leaves the room with you and appears beside
      you in the next room, with the HP it had (A New Companion, `timespace-22`, from room 11 on)
- [ ] Right-click a monster with the escort selected: it attacks that monster with its own skill
- [ ] Stand invisible at the door of the guards' room: the monsters fight back, and the guards'
      HP bars go down
- [ ] Let the monsters kill the companion of `timespace-22`: the time-space ends with "Failed to protect the
      NPC". Let them kill a guard of the last room of `timespace-20`: the time-space goes on
- [ ] The Defence of NosVille (`timespace-04`): in the second room walk up to the guard (vnum
      320); it joins you and follows you through every room to the exit
- [ ] Let the monsters kill that guard: the time-space ends with "Failed to protect the NPC"

Luinia of Restoration (`$CreateItem 2127 5`) gives 800 HP back to every NPC within six cells
of its user.

- [ ] In the last room of Guards in Danger, let the monsters hurt two guards, stand within six
      cells of both and use the item: a green 800 (or what each was missing) rises over each
      guard, their HP bars grow, and one item is gone
- [ ] A hurt guard seven cells or more away keeps its HP
- [ ] Your HP, your pet's and a hurt monster's beside you do not change
- [ ] With no hurt NPC within six cells, using it changes nothing and the item stays in the bag

### Talking and inviting inside a time-space

- [ ] Type `!hello` inside a time-space: "<your name>> hello" appears in light yellow, for you and for everyone else in
      the time-space, whatever room they are in. A player who blocked you does not see it
- [ ] Type `!hello` in NosVille: "You must be on a Time-Space mission to chat in a Time-Space." and nobody else sees the line
- [ ] Enter a time-space that is not solo and, before starting it, type `$Accompany B` (or the client language's alias)
      while B stands on an ordinary map: you read "Company was requested." and B is asked whether to accompany you.
      Yes pays the entry and puts B in the first room; No tells you B declined
- [ ] The same after the mission started: "Cannot request to accompany once a mission has started."; in a solo
      time-space: "You have to complete it by yourself."; outside a time-space: "Mission has disappeared and
      Accompany is not possible."
- [ ] As an Adventurer, ask an NPC that exchanges Draco's Claws or Glacerus' Manes for its Specialist card: "Adventurers
      cannot receive Specialist Cards." and nothing is taken

### A time-space companion joining as a partner

A Bold Warrior: Part 3 (`timespace-15`) on a character without partner 317.

- [ ] In the second room the companion (vnum 317) joins you as an escort and follows you through
      every room to the last one
- [ ] In the last room the talk opens; press the button to take the companion along: a yellow
      line says the companion joined, a sparkle plays on your character, and the companion
      disappears from the room
- [ ] The companion stands beside you at once, at level 24 and in your team, and follows you out of the time-space. With
      another partner already out it waits in the Miniland instead
- [ ] Take it along while riding a mount: it is in the party list but not on the map, and comes out with your pet when you
      get down
- [ ] Its page in the character window shows a partner bow and armour already worn: attack 124~156, hit rate 196, defences
      66/77/63 and dodge 140. Take both off: the attack becomes one number (60~60) without a critical chance
- [ ] Win a level with it: attack, hit rate, defences and dodge all go up (126~158 and hit rate 200 at level 25)
- [ ] The time-space clock runs again after the button, and walking out of the last room and back
      in does not open the talk again
- [ ] Finish the time-space, change map and log out and back in: the partner is still listed
- [ ] Run it again with the partner already owned: pressing the button shows "Already in your
      party." in yellow, and the companion stays in the room

### Inside a time-space

Run `timespace-sample`, the sample shipped in `instances/`. Its monsters are 58, 59 and 60;
dropping their `MaxHp` makes the run quick.

- [ ] On entry no clock is drawn in the first room until a player confirms the start
- [ ] Time-space 20, room with the sculpture at (17,15): move it, then click it again. The
      second click shows "That won't move any more!" and no bar
- [ ] Time-space 20: walk to the second place before the first sculpture is moved. Its north door is shut and stays
      shut when the room is cleared. Move the first sculpture and come back: the door is open and "A door has opened." shows
- [ ] Time-space 14, the mine: pull the lever, then pull it again. It turns back, the door it opened
      closes and a line says so; a third pull opens the door again
- [ ] In any time-space, clear a room with two locked doors: "A door has opened." shows once for each, only
      to the players in that room, and "Quick mission complete" is shown as a notification
- [ ] Time-space 520: move the sculpture and hold the survival room, then go to the room south of the
      crossroads. "A door has opened.", "Quick mission complete" and "New mission goal!" show on entering it
- [ ] Time-spaces 519, 520, 521, 624, 625, 626 and 668 pay gold for each kill, and with 628 reputation, on a win
- [ ] Time-space 626, second room: "Enemy reinforcements" shows with each of its seven waves, every 30 seconds
- [ ] Time-space 529, the crossing once the other fights are won: one monster comes on the first kill and two on the second, whichever of the two you kill first
- [ ] Time-space 668, the two attack rooms: the monsters stand on other cells in each run
- [ ] Time-spaces 32, 56, 630 and 631, the rooms with a clock: every wave stands on other cells, and on other cells again in the next run. In the battlefield of 24 the Strong Expy Miners and Chief Miners do so too, while the Nervous Chief Miners keep their place
- [ ] Walk onto an open exit: "Please wait." shows, then the score
- [ ] Time-space 521: after the last fight the score shows only once the talk is closed
- [ ] Enter the Time-Space Tutorial (time-space 0): the chat line "This is the lobby." shows
      as you arrive, before the waiting clock, and the mission window and the time-space window
      open before the "mission starts on entering the first room" message and the first talk
- [ ] On entry the mission window shows the time-space's lives as hearts: two for time-space 1,
      four for time-space 9. Time-space 1 also shows the exit as its goal; time-space 9 shows
      "0/1" against its boss and no exit
- [ ] Die with a life to spare: the window shows one heart fewer for the whole party
- [ ] In time-space 2 (3 lives), `$Kill` and answer the question: "Remaining HP" goes from 2/2 to
      1/2 and one heart greys out, never a negative count
- [ ] Kill time-space 9's boss: its counter reads "1/1"
- [ ] The minimap turns into the "Mission Map": every room of the time-space is drawn, the one
      you start in as cleared, with your marker on it. A room with monsters stays open until the last
      one dies, a room without any until you walk out of it; walking back only moves the marker
- [ ] A party member who enters after you sees the rooms you already cleared
- [ ] Walk into a room whose script sets a mission text (time-space 2, room 4): the text shows in a
      bar across the screen with the "WARNING!!!" banner, and under "Current Mission" in the window
- [ ] In time-space 26, walk into the second room and close its talk: the fight starts with the
      "WARNING!!!" banner and no text, and the window shows no "Current Mission" line
- [ ] Open time-space 624 with Gate 1 (1184) and accept the first room: the "WARNING!!!" banner shows with
      "Defeat all the enemies!". The hold-out rooms of time-spaces 68, 71, 72, 74, 405, 406 and 529 show the
      banner without a text as their clock starts
- [ ] On Mission Clear the window's mission target and high score lines empty at once, while the
      score shows
- [ ] Leaving a run by any way out closes the mission window before the open world loads
- [ ] Back on the open world, the minimap shows the ordinary map again
- [ ] With time-spaces 0 to 12 cleared, open Character Info (P), Act tab: "Act.1-1" has every
      crystal lit and "Act.1-2" has three of five lit. A new character sees only "Act.1-1",
      every crystal grey
- [ ] Clear a time-space of the current chapter for the first time: one more crystal lights up.
      Clearing the chapter's last one adds the next chapter's row; a time-space of another
      chapter, or one cleared before, changes nothing
- [ ] Not verifiable yet: act 2 and acts 6 onwards. Their chapters have no time-space ranges, so
      progress stops at the first chapter of act 2
- [ ] Three hostile monsters appear in the first room and are drawn as soon as the room is, and a padlocked portal stands at its
      east edge; walking onto the padlock does nothing
- [ ] No time-space stone is drawn inside the rooms
- [ ] No portal of Chicken Farm Path is drawn inside the rooms: the ring south of the start
      spot is gone, and walking onto its cell leaves you in the room with the clock unchanged
- [ ] Killing the third monster opens the padlock; walking onto it asks "Do you want to enter the
      first room?". Yes moves you to the second room, where a single Weak Devil Vampire waits, and
      the clock appears at ten minutes and starts counting down
- [ ] Killing it shows Mission Clear with the monsters killed, the rooms explored and
      the "Perfect" stamp on the monsters when every room was entered and none has monsters left (the full list is
      under "Time-space score")
- [ ] For a time-space with reputation and gold, the chat shows "Reputation increased: +N" in
      green, then "Reward for mission completion [N Gold]" in yellow, then any level-penalty line,
      just before Mission Clear; the gold and reputation are in the Character window before the
      chest is opened, and opening the chest shows only the reward window with its items
- [ ] At level 5 to 10, clear the Time-Space Stone of level 5: "Reputation increased: +50". Clear it again at
      level 5: "+10". Clear it again at a level that costs 68 points or more: no reputation line
- [ ] At the same moment the banner at the top reads "[1 Level ] Time-Space Stone complete",
      with the stone's minimum level and no raw placeholder
- [ ] Press Draw Item within two minutes: the items appear in the window and in the bag, and you stay in the room
- [ ] Two minutes after Mission Clear you are back on the cell you entered from, and the clock is gone. Win
      again without pressing Draw Item: the reward window shows its items as you are sent back, and they are in the bag
- [ ] Lose the last life: no question comes, you stand up with 1 HP after 30 seconds, and go back to
      where you entered from two minutes after the score
- [ ] In a party of two, fall with a life left and let the other win, or let the clock run out: 30 seconds after the
      score the fallen player stands up with 1 HP
- [ ] Lose with monsters still in the room: they stop moving and attacking at the score, so the player who stands
      up is left alone, and they can still be killed
- [ ] Let the clock run out instead: the score says "Failed because time ran out.", the chat
      says "Dignity reduced: -N" where N is your level up to 50, and you stay in the room for two minutes before being sent
      back to where you entered from
- [ ] Fail the same time-space a second time: the chat says "Mission failed 2 times and can
      be attempted in Loser Mode.", and its stone window now offers Loser Mode. Clear it once and
      the offer is gone. Log out and back in after two failures instead: the offer is gone too
- [ ] Fail it a third and a fourth time: the same line says 3, then 4, and the offer stays
- [ ] Take blows from the same kind of monster in a normal run, then in Loser Mode with the same gear and
      no other buffs: in Loser Mode each blow does about 70% of what it did (one of 7 or 8 does 4 or 5).
      The monsters' level and HP and your own damage stay the same, as does the damage of your traps and mines
- [ ] Not verifiable yet: whether a Loser Mode clear pays family experience (NosCore pays none), and what it
      gives for a time-space already cleared (NosCore gives nothing, as the special item comes once)
- [ ] Log out inside a room and log back in: you appear on the open-world map you entered
      from, not in a room, and the world log shows the run's rooms being removed and no
      failed disconnect step
- [ ] Copy `timespace-sample.csx` to a new script whose `OnFirstEnter` loops forever, and enter
      it: about thirty seconds later (`InstanceScriptTimeout`) the score shows a failure, the
      world log says the script did not return, and two minutes after that you are sent back
- [ ] Do the same with an `OnFirstEnter` that throws: the failure score comes at once and
      the world log shows the exception
- [ ] Monsters killed inside a run do not respawn
- [ ] Enter any time-space with more than one room and stand in the first room: no clock is
      drawn. Walk onto the way out: instead of moving, a box asks
      "Do you want to enter the first room?" with Yes and No
- [ ] Answer No: the box closes, you stay where you are and still no clock is drawn. Walk onto
      the way out again: the same question comes back
- [ ] Answer Yes: you go through to the next room, the first room stays marked as found on the
      Mission Map, and the clock appears at its full time and starts counting down. Walking back into the
      first room and out again asks nothing
- [ ] Time-space 6, last room: a talk about the room's danger opens on entering. Close it with End
      Dialogue and pull the lever: no talk opens, and the monster that comes in (vnum 33) can be attacked
- [ ] Same room, pull the lever without closing the talk first: clicking the monster only asks for the
      talk. Close the talk and click the monster again: the character attacks it
- [ ] Time-space 2, the room east of the lever: two monsters wait. Whichever falls first, a third comes at
      once; it comes no later when the one standing at (8,10) falls first
- [ ] Time-space 14, the mine with the lever: miners attack on entering and every 30 seconds after, nine
      times in all. The last two attacks bring one miner each and none comes after four minutes
- [ ] Same mine: the fifteen knights in its west half fight any miner that comes near without being hit first
- [ ] Same mine, waiting at the entrance: within three seconds about four in ten of the miners set off from the
      east side for one of the knights, and so do some of each wave; none of them picks you from that far
- [ ] Time-space 15, ninth floor: the boss comes on the fourth kill; as it falls the other miners leave
      and both doors open
- [ ] Time-space 45, any of the first five arenas: kill its Fernon Dryads (one, or two in the last two arenas) while Lanetans
      still stand. The Lanetans leave and both doors open
- [ ] Time-space 5, the last two rooms: kill the boss while another monster still stands. The others leave
      and the room is cleared
- [ ] Time-space 6, the lever room at (2,10): pull the lever while a monster swings at you. A blow that misses leaves
      the bar running and the lever turns; one that does damage breaks the bar.
- [ ] Time-space 16, first lever room: close the opening talk. The monsters appear on the server's next one-second
      tick, so anywhere from at once to a second later. Pull the lever: it turns and says so at once, and the door
      opens on the next tick.
- [ ] Time-space 16, any lever room: kill the strongest monster first. The others leave a moment later, but the
      door stays shut until the lever is pulled
- [ ] Inside a run, the client's exit button (`rxit`) sends you back to the cell you entered from, and a
      run you were alone in is gone (entering again starts a new one)
- [ ] An `escape` sent inside a run does the same as `rxit`: the player is back where
      they entered from, and other players standing there see them reappear. Inside a raid it leaves the
      raid team as `rxit` does; outside an instance it does nothing
- [ ] Not verifiable yet: the button that sends `escape`. It belongs to the time-space room
      map, which this client does not draw yet, so drive it from a second, headless player
- [ ] Disconnect inside a run you were alone in, then log back in: you are on the open world,
      not in a room

### Logged time-spaces

`instances/timespace-00.csx` to `timespace-23.csx` hold the time-spaces for levels 1 to 33, rebuilt
from a packet log of each run. `timespace-01` ("The Time-Space", level 5) is the shortest: point a
test stone at it and drop `MaxHp` of monsters 26, 30 and 31.

- [ ] The panel shows "The Time-Space", level 5, the two draw items (2015, 2023), the special
      item (202) and the bonus item (3)
- [ ] Entering shows "The mission starts as soon as you enter the first room." and a 300 second
      clock; walking east into the second room opens NPC talk 6000
- [ ] While that talk is open the time-space clock at the bottom left stands still, for up to 30 seconds; closing it
      with End Dialogue sets the clock counting down again from where it stopped
- [ ] With a party member in the room, both read the talk: the clock stands still until the last of the two closes
      it, and counts down again at that moment without jumping back later
- [ ] In the third room a single monster stands next to a NosVille soldier; killing it brings the
      next one, four in all, and the last kill opens the east portal with "A door has opened."
- [ ] Clearing the fourth room adds 100 seconds to the clock, and clearing the sixth adds 80
- [ ] In the last room the exit stays shut until the lever is pulled; pulling it shows "The lever
      has been pulled." and opens the exit, and walking onto it shows Mission Clear
- [ ] Letting the clock run out shows Mission Fail with "Failed because time ran out."
- [ ] In `timespace-03`, the two keys of the second room stand on different cells on each run,
      anywhere in the room away from its doors, never on a short set of spots. Taking
      one shows "A door has opened somewhere." and "Find a key!" without "The lever has been
      pulled.", makes the other key vanish, and opens the east portal for one key and the west
      portal for the other
- [ ] In the last room of `timespace-03`, the keys also stand on different cells each run. One key
      opens the exit; the other one leaves it shut and brings two monsters; once the second dies,
      three more come one after another, and killing the last of them opens the exit
- [ ] In `timespace-05`, the last room shows the guards and talk 6024 with no monster in sight;
      the monsters appear once the talk is closed with End Dialogue
- [ ] In `timespace-06`, pulling the lever in the room west of the exit room takes 60 seconds off
      the clock as it opens the east door
- [ ] Fail a time-space twice, open its stone again and press Loser Mode: the run starts with
      twice the usual time on the clock, and the lever above takes 120 seconds instead of 60
- [ ] Fail a time-space twice, clear a different one, then open the first stone again: Loser Mode
      is no longer offered
- [ ] In `timespace-06`, the exit room holds only its lever on entry and shows talk 6028; pulling the
      lever shows "The lever has been pulled." and "Look out, enemies!" and brings the monster in, and
      the exit stays shut until it is dead
- [ ] In every time-space, a room whose opening talk leads to a fight shows no monster, no objective
      and no red room clock while the talk is up; closing it with End Dialogue brings the monsters in,
      shows the room's objective and starts its clock when it has them (for example room 2 of
      `timespace-19`, the first after the start). How the room ends does not change: a door, a lever,
      a Small Imp, a clock running out or the end of the run, as described for that time-space. A
      monster that carries the talk itself stands there from the start
- [ ] In `timespace-10`, moving the sculpture in the room east of the first hub (map 4107) opens
      talk 6055 and brings its monsters in. Close the talk with End Dialogue and kill them: the door
      opens with "A door has opened." and the clock gains 100 seconds
- [ ] In each sculpture room of `timespace-10`, and in the two of `timespace-07`, leave the talk that opens with
      the monsters up: the monsters, the helper NPC and your pet neither move nor attack until you press End Dialogue
- [ ] A room whose last monster falls while its talk is still up stays shut until the talk is
      closed. The player cannot walk or attack while a talk is up, so let an ally do it: in a lab
      copy of `timespace-sample`, put `Npc(320).At(...).Ally()` beside the monster of a room that
      opens a talk on entry. The ally kills the monster under the talk and the padlock stays; End
      Dialogue then opens the door with "A door has opened."
- [ ] In `timespace-07`, killing either of the two monsters in room 3 brings in another of
      the same kind further east, and killing the second walker brings in one more hamster; the
      last two bring in nothing
- [ ] In any time-space, a room's doors open and its square on the map turns white about two seconds after
      its last monster falls, not at the same moment. Monsters that come by the number of kills still
      come at once
- [ ] In any time-space, go back and forth through its open doors about twenty times, waiting four seconds at each.
  Every press takes you through; none is left without an answer.
- [ ] In `timespace-45`, the last arena brings in one more monster on almost every kill until the 31st,
      three on the 30th and two on the 31st. Leave one of its ten 155s standing until then: the tenth ends the run
- [ ] In `timespace-81`, someone stands in the last room, behind the broken seal, when the closing talk opens
- [ ] In `timespace-80`, the monsters of the rooms that open with a talk come once it is closed, and another
      talk follows the fight in five rooms. The Traveller gives up at 70% of their HP; the others then
      leave and the doors open
- [ ] In `timespace-69`, the monster that carries the talk of Treekun's room stands there from the start
- [ ] In `timespace-76`, the last room brings its next monsters on the 3rd, 4th, 6th and 7th fall, whether a monster
      or one of the Koarens beside you fell
- [ ] In `timespace-08`, killing a room's Small Imp opens its door two seconds later and the other monsters
      leave, even when the guard soldier lands the kill; in the two rooms with two Imps (the second
      one appears when the first falls in the last room) only the last Imp does it
- [ ] In `timespace-11`, the third room shows a red five-minute clock and brings a wave of
      monsters every 30 seconds; when the clock runs out the monsters leave and both portals open
- [ ] In `timespace-09`, `timespace-13` and `timespace-29`, killing the last room's monsters opens a talk;
      closing it ends the run with Mission Clear, without an exit portal
- [ ] In the last room of `timespace-13`, the second kill brings two more monsters, the fourth and the fifth
      one more each, whichever monsters you kill first
- [ ] In `timespace-16`, using the seal in the last room starts a red one-minute clock with waves of
      monsters; when it runs out the monsters leave and the exit opens
- [ ] In `timespace-14`, the mine room shows a red ten-minute clock and "The enemies are getting
      reinforcements!" every 30 seconds, with bigger waves from the third one; the lever opens the
      east portal without stopping them, and no more come once nobody is left in the mine
- [ ] In `timespace-14`, the lever of the room east of the 4105 crossroads (map 4107) stands at
      (16,12), (19,15) or (22,23), and over a few runs it shows up in more than one of them
- [ ] Dying in a time-space (`$Kill` works) shows "You can be revived 2 more time(s)." in `timespace-14`
      and the question to continue the mission; answering it brings the character back; the third
      death fails the run
- [ ] In `timespace-21`, walking onto the exit before beating Tom shows "You still have an incomplete
      mission."; after beating him the same exit gives Mission Clear
- [ ] In `timespace-18`, the room with the locked exit shows a red one-minute clock and "The enemies are
      getting reinforcements!" with a wave of knights once its talk is closed and again 30 seconds later; when the
      minute ends the west door and the south door of the room before it open
- [ ] Walking onto a locked portal in a time-space shows "The gate is locked!" over the character and
      in the chat, and the character stays in the room
- [ ] In `timespace-01`, clearing the third and fourth rooms shows "You have defeated all the monsters!" across
      the top of the screen, and entering the room on map 4104 shows "The exit is near!"; with the account
      language set to French the same lines read "Tu as éliminé tous les monstres !" and "La sortie est proche !"
- [ ] In `timespace-01`, entering the third room shows "Look out, enemies!" in the time-space panel; the line
      goes blank once the room is cleared, and walking back into a room that still has monsters shows its
      line again. In French it reads "Attention, des ennemis !"
- [ ] Each of `timespace-14` to `timespace-32` can be finished with Mission Clear
- [ ] In `timespace-26`, the last room shows a red three-minute clock with a wave every 30 seconds,
      and "Reinforcements have arrived!" from the fifth wave on. Killing a wave leaves the objective up.
      When the clock ends the monsters vanish and the exit opens; killing them all before then does not
      open it
- [ ] In `timespace-29`, the first battle room works the same way, and when its clock ends the door to
      the next room opens and three minutes are added to the time-space clock
- [ ] In `timespace-32`, each hunting room shows its red clock and "The enemies are getting
      reinforcements!" every 30 seconds. Its other messages reach only the players in that room: a
      second character waiting in the hub sees none of them
- [ ] In `timespace-27`, the first hunting room (map 2101) is empty as you walk in, then shows a
      180 second red clock and "The enemies are getting reinforcements!" with a few monsters at once
      and every 30 seconds after, six waves in all on different cells each run. Staying inside
      until its clock ends shows "You have successfully completed the Quick Mission." and puts 300 seconds on the time-space
      clock; leaving before then adds nothing. The held room (map 2101, lower) also says
      "The enemies are getting reinforcements!" with each of its six waves
- [ ] In `timespace-23`, moving the sculpture of the room on map 4003 (west of the mines) shows
      "The object has been moved.", brings nine Koaren Warriors and "Defeat all the enemies!"; the south door
      only opens with "A door has opened." once they and the four that follow are dead
- [ ] In `timespace-17`, in the yard (map 4211) the Fire Vampie that comes when the third one falls
      brings a Tired Thornwalker when it dies, and that Thornwalker brings two more
- [ ] In `timespace-26`, the corner room (map 5207) holds two Rookie Kenko Swordsmen as you walk in,
      and each brings a Rookie Kenko Spearman as it falls
- [ ] In `timespace-10`, the room with the strange button (map 4109, east) is empty until the
      button is pressed; pressing it brings three monsters, "That button summoned enemies!"
      and "New mission goal!"
- [ ] In `timespace-19`, the second room's red clock, its objective and its monsters come as you
      walk in, before its talk is closed; every wave in the three rooms comes with "The enemies are
      getting reinforcements!"
- [ ] In `timespace-18`, the two rooms on map 4102 already hold their Knights as you walk in,
      before their talk is closed
- [ ] In `timespace-09`, the Weak Expy Miner of the gallery (map 4005, middle) brings another as it falls
- [ ] In `timespace-15`, the first and fourth strike floors (map 4012) already hold their miners and show
      "Defeat all the enemies!" as you walk in; on every floor the groups of two Happy Miners and a Weak
      Expy Miner come only when a Tired Chief Miner calls them, never all at once with the floor's talk
- [ ] In `timespace-15`, a Tired Chief Miner calls three miners once it fights: the floor's doors open only
      after the last of them has fallen as well
- [ ] In `timespace-16`, the last lever room (map 4212) already holds its two Fire Vampies and its Dark Gargs
      as you walk in; closing its talk says "Use the lever to escape!" again and "New mission goal!"
- [ ] A monster that carries its room's talk: the Weak Expy Miner at (8, 7) on the first strike floor
      and at (2, 9) on the fourth of `timespace-15` (talk 6190), the Fire Vampie at (9, 14) in the last
      lever room of `timespace-16` (6079), the Knight at (14, 12) and the one at (17, 15) in the two rooms
      on map 4102 of `timespace-18` (6098, 6099), and the Mufflon at (11, 9) in the second room of
      `timespace-19` (6102). Click it while the room's talk is up: the same talk opens again. Close the
      talk with End Dialogue and click it again: nothing opens. The other monsters of the room carry no talk
- [ ] In `timespace-16`, closing the talk of each of the other four button rooms brings its monsters and
      "New mission goal!"
- [ ] In `timespace-16`, using a room's button opens its door, adds time to the clock and shows "A door has
      opened." and "New mission goal!"; using it again turns it back into "Button (Before)", shuts the door
      with the locked-door line and "New mission goal!"; a third use opens the door again without adding time
- [ ] In `timespace-16`, the side room west of map 4211 holds two Old Boxes at (4, 14) and (4, 12)
- [ ] In `timespace-22`, closing each talk shows "New mission goal!"; walking into the last room opens its exit with
      "A door has opened.", talk 6118 and "New mission goal!"
- [ ] In `timespace-08`, walking into the lever room (map 4106, east) opens its way back with "A door has
      opened." before its talk
- [ ] With the client in English, the time-space lines of time-spaces 0 to 10 read as the game writes
      them, e.g. "You're under attack!", "Look out, enemies!", "The entrance to the maze..."
- [ ] In `timespace-06`, the key of the room on map 4100 (middle of the maze) lies on a different cell on
      each run, anywhere in the room away from its doors
- [ ] In `timespace-24`, the battlefield (map 2100) says "The enemies are getting reinforcements!" with
      each of its eight waves; the groups of two Miners and an Expy Miner, or of two Angry Miners and a
      Strong Expy Miner, only come between the waves, when a Chief Miner or a Nervous Chief Miner calls them
- [ ] In `timespace-00`, the red clock of the room with the timed fight starts as you walk in,
      not when its talk is closed
- [ ] Not verifiable yet: the mission objectives window (`minfo`), which this client does not draw
      (NosCoreIO/NosCore.ClientLab#34); the guards of `timespace-20` and the
      companion of `timespace-22` follow the player and take orders in the log, which NosCore does not do yet
- [ ] Not verifiable yet: a monster's hit and HP-threshold steps (`OnHit`, `OnHpBelow` in
      [instance-scripts.md](instance-scripts.md)), which no shipped script uses yet, nor that they run
      in the order the hits landed when several hits on one monster arrive together

### Time-spaces 33, 35, 38, 46 and 628

These five come from the 2026-11-20 log of full runs: "La rencontre" (33, level 43, Fernon Temple 1),
"L'enquête" (35, level 45), "Secret des Kenkos" (38, level 48), "Le peuple des Catsys" (46, level 56)
and "L'espion koaren" (628, level 44, the stone on map 63). Point a test stone at each and use a
character of its level; the texts below are the French ones the log shows.

- [ ] Each of the five can be finished with Mission Clear, and its panel shows the draw, special and
      bonus items of the log (33: 138, 145, 152 / 220 / 1027 x2, 1087; 35: 102, 115, 128 / 803 /
      2099 x2, 1087; 38: 1085 x2, 1010 x3 / 2040 x15 / 2127, 1087; 46: 715, 533 / 1033 x8 / 2099 x4,
      1087; 628: none) and takes 4, 4, 4, 5 and 1 time-space stones
- [ ] In `timespace-33`, the first crossing (map 4400) holds a lever; pulling it opens the north and
      south rooms. Its east door stays shut after clearing either one of them and opens, with "A door
      has opened." and the Quick Mission line, once both are cleared. The second crossing works the same
- [ ] In `timespace-33`, the hall after the second crossing (map 4411) is empty until its lever is
      pulled; the lever brings Kenkos and "Une attaque surprise !", and clearing them adds 30 seconds
- [ ] In `timespace-33`, the room on map 4411 with Korrkoaren shows "Rencontre entre Korrkoaren et
      Kenko" and talk 6211; closing it brings a Kenko Flailman and an Ugly Spearman, "Tu dois combattre
      le démon pendant 3 minutes." and a red three-minute clock. Three Ugly Spearmen come with "The
      enemies are getting reinforcements!" a minute in and every 30 seconds after, and none at the
      start; when the clock ends both doors open and talk 6212 shows
- [ ] In `timespace-35`, the crossroads (map 5301) opens its north door only once both side camps
      (map 5307) are cleared; clearing the west camp shows "Tu as éliminé tous les monstres !" and the
      east camp "Dégagé !"
- [ ] In `timespace-35`, the trap room (map 5303) shows "C'est un piège ! Tiens bon !" and a red
      30 second clock; killing everything early opens nothing, and when the clock ends both doors open
      and talk 6149 shows
- [ ] In `timespace-38`, every hall after the gate opens talk 6163 and brings its Kenkos when it is
      closed; clearing it opens the next hall only, the way back stays shut, and the first four add
      80 seconds each
- [ ] In `timespace-46`, the square (map 4812) holds a Kenel; closing talk 6234 brings the monsters
      with "Une attaque inattendue !", and clearing it opens both doors and shows talk 6235
- [ ] In `timespace-628`, the lever room (map 4416) brings Kenko Swordsmen when pulled; clearing them
      opens the west door of the room on map 4403, which leads to a room that holds out for a red
      200 second clock with Kenkos coming every 30 seconds; when it ends the east door of the room on
      map 4402 opens too
- [ ] Not verifiable yet: the regular and old boxes lying in some rooms of these logs (items 1042 and
      1001), the objective counters the mission window shows (an NPC to protect in 33, 46 and 628,
      six talks in 38), and the Kenko allies that fight beside the player in 33, none of which the
      scripts hold

### Time-space 37

"Le mystère des Kenkos" (37, level 47) comes from an older full-run log. Its stone stands on map 67
at (57,47); use a level 47 character holding 4 time-space stones.

- [ ] The panel shows draw items 157, 159 and 161, special 1021 x2 and bonus 2127 and 1087, and a
      4 minute clock; the run reaches Mission Clear at the exit in the room on map 4205 at the far
      south-west, which opens once that room is cleared
- [ ] The second room shows talk 6156. The lever in the room on map 4205 at the north opens its east
      door with "A door has opened."
- [ ] The two cells on map 4201 south of the crossroads show "Wrongly locked up?" and keep their door
      shut, cleared or not, until their lever is pulled
- [ ] Clearing the Kenko room at the north-east end adds 180 seconds and the one south of the middle
      path adds 150 seconds, each with the Quick Mission line
- [ ] The trap room on map 4201 below the Kenko hall runs a red 40 second clock; when it ends its
      door opens with "Trapped!" and "The exit is open."
- [ ] Not verifiable yet: the regular and old boxes in the trap room (items 1042 and 1001) and what
      the lever in the north-east Kenko room does; the log shows nothing open when it is pulled

### Time-space 56

"La contre-attaque" (56, level 61) comes from an older full-run log. Its stone stands on map 28 at
(95,110); use a level 61 character holding six time-space stones.

- [ ] The panel shows Special 228 and bonus 1031 and 1087, and a 10 minute clock
- [ ] Each of the six patrol rooms holds two Skeleton Warriors and calls one more monster for each of
      its first four kills, at the same four cells in every patrol room
- [ ] The cell block (first room on map 2100) talks first; its fight starts when the talk is closed,
      and clearing it opens both its doors and adds 100 seconds
- [ ] The second room on map 2100 runs a red 3 minute clock with a wave every 30 seconds and
      "Enemies are receiving reinforcements!"; its doors open when the clock runs out
- [ ] The two later rooms on map 2100 say "Quick mission complete" when cleared; only the first adds
      100 seconds
- [ ] The last room says "Korrkoaren has fallen..." and its exit at the bottom finishes the run
- [ ] Not verifiable yet: the regular and old boxes in the map 2100 rooms (items 1042 and 1001)

### Time-space 629

"Le premier chemin" (629, level 47) comes from an older full-run log. Its stone stands on map 64
at (57,9); use a level 47 character holding one time-space stone.

- [ ] The panel shows no draw, special or bonus items and a 5 minute clock, and the mission window
      asks to operate 2 objects
- [ ] The rooms west of and north-east of the crossroads each hold a sculpture (item 1182); moving it
      shows "New mission goal!", and the exits in those two rooms finish the run only once both are moved
- [ ] The room north of the crossroads is empty until its lever is pulled; the lever brings seven
      monsters with "New mission goal!", and clearing them opens its door

### Time-space 630

"Le deuxième chemin" (630, level 47) comes from an older full-run log. Its stone stands on map 65
at (77,57); use a level 47 character holding one time-space stone.

- [ ] The panel shows no item rewards and an 8:20 clock, and the mission window asks to operate 3 objects
- [ ] The rooms north of the first crossroads, at the far east, and west of the lower crossroads each
      hold a sculpture and an exit; the run finishes at an exit only once all three are moved
- [ ] The far east room runs a red 150 second clock with "The enemies are getting reinforcements!"
      and four or six Kenkos every 30 seconds; when it ends the monsters leave and its door opens
- [ ] The room east of the lower crossroads is empty until its lever is pulled; the lever brings 21
      monsters, and clearing them opens its door. The west room's door opens when its sculpture is moved

### Time-space 631

"Le troisième chemin" (631, level 47) comes from an older full-run log. Its stone stands on map 66
at (9,5); use a level 47 character holding one time-space stone.

- [ ] The panel shows no item rewards and a 10:00 clock, and the mission window asks to operate 3 objects
- [ ] The lower room, the west room and the north room each hold a sculpture and an exit; the run
      finishes at an exit only once all three are moved
- [ ] The lever room west of the lower crossroads has two levers: one opens the door back to the
      lower crossroads, the other the door to the west crossroads
- [ ] The room north of the west crossroads runs a red 140 second clock with "The enemies are getting
      reinforcements!" every 30 seconds; when it ends the monsters leave and both its doors open

### Time-spaces 34, 36 and 44

From the same log: "La salle du trésor" (34, level 44), "Alliance avec les Kovolts" (36, level 46)
and "Le cœur de Fernon" (44, level 54). Point a test stone at each and use a character of its level.

- [ ] Each can be finished with Mission Clear, and its panel shows the items of the log (34: 524,
      1014 x10 / 1011 x50 / 2127, 1087; 36: 713, 526 / 1016 x2 / 2127, 1087; 44: none / 1033 x8 /
      2003 x2, 1087) and takes 4, 4 and 5 time-space stones
- [ ] In `timespace-34`, the hall next to the start has four open doors; the rooms on map 4213 and 4209 that say "Le portail
      s'ouvrira une fois que tu auras éliminé tous les monstres." open every door when cleared, with
      "La sortie est ouverte."
- [ ] In `timespace-34`, the lever room (map 4207, "Vois-tu le levier au centre ?") opens both its
      doors when the lever is pulled, even with monsters still standing
- [ ] In `timespace-34`, the dark trap (map 4211, middle of the bottom row) shows "Le piège des
      ténèbres ! Tu es piégé pendant 1 minute." and a red one-minute clock; killing the Dark Gargs
      opens nothing, and when the clock ends its three doors open with "Le portail s'est ouvert."
      The Artifact (1059) lies on its floor, on another cell in each run: picking it up wins at once with Mission Clear
- [ ] In `timespace-34`, the Large Mimic room east of the centre shows a red two-minute clock;
      clearing it within the two minutes opens its north and south doors only and adds three minutes
      with "Tu as gagné 3 minutes de temps bonus."; clearing it after the clock has run out opens the
      same doors and adds nothing
- [ ] In `timespace-36`, each battle room opens talk 6151, and its Koaren fighters attack the Kenkos
      on their own while the Kenkos hit back at them; clearing it opens both doors, shows the Quick
      Mission line and raises the clock (150, 120, 120, 150 and 150 seconds)
- [ ] In `timespace-36`, letting the Elite Koaren Sword Fighter at the bottom right of the third
      battle room (map 4210) die brings a Kenko Raider in on the left
- [ ] In `timespace-36`, the last room (map 4206) opens talk 6154; closing it brings the Kenkos,
      Kenel and the Koaren warriors fight them, and clearing it opens the exit with talk 6155
- [ ] In `timespace-44`, the open rooms let the party walk through without killing anything, and
      the four battle rooms open both doors when cleared and add 180, 200, 150 and 180 seconds
- [ ] In `timespace-44`, the two rooms that say "Survis au combat contre les monstres pendant 2
      minutes." show a red two-minute clock with five (map 4306) or six (map 4305) Lanetans
      every 30 seconds; when the clock ends both doors open and the Lanetans still standing vanish
- [ ] In `timespace-44`, the last room opens talk 6173; closing it shows "Patrouille ici pendant 2
      minutes.", four Lanetans come in the first three waves and two Fernon Dryads in each of the
      four, and when the clock ends the exit opens, talk 6174 shows and the monsters left vanish
- [ ] Not verifiable yet: the mission window (`minfo`), which this client does not draw
      (NosCoreIO/NosCore.ClientLab#34): the Artifact (1059) of 34 at 0/1 with no exit and its move to 1/1
      on pick-up, and the NPC to protect of 36
- [ ] Not verifiable yet: whether the time room of 34 really adds the two minutes it announces (the
      log's clock did not move)

### Time-space 68

"Des incidents suspects" (68, level 70 to 99, the stone on map 112). Use a level 70+ character with
six Seeds of Power (1012).

- [ ] The stone's panel shows level 70-99, asks for 6 Seeds of Power, draws 1016 x1, 1012 x5 and
      1013 x3 and has 1313 x1 as its special reward; START takes the six seeds, the run starts with
      3 lives and its 2100 second clock starts as the second room is entered
- [ ] The mission window reads "Escape to Exit" and "Conversation 0/1" from the first room
- [ ] The holdout north of the second room (map 4630) shows a red 200 second clock; two 175s come
      every 30 seconds with "The enemies are getting reinforcements!", two 177s join from 60 seconds
      and a 476 from 120 seconds. When the clock ends its door opens with "A door has opened." and
      the Quick Mission line, the monsters still standing vanish and a new goal is announced
- [ ] The second holdout (map 4630, near the top) shows a red 270 second clock with two 177s every
      30 seconds, and ends the same way
- [ ] The battle room whose captain is a 467 opens both doors as soon as the 467 falls, with a 484
      and a 476 still standing, and those vanish
- [ ] Each of the three levers opens the way on, and the door back of the two later lever rooms
      stays shut
- [ ] The last room (map 4674) shows a red three second clock and then talk 7119; closing it moves
      the mission window to "Conversation 1/1", and only then does the exit portal end the run with
      Mission Clear

### Time-spaces 69 to 73

Time-spaces "Le combat contre Treekun" (69), "Un ver bizarre" (70), "Le chien noir" (71),
"Troupe d'Érikiel" (72) and "Recturus Poudrozieux" (73), numbered 71 to 75 in game and of level
71 to 75. Point a test stone at each and use a character of its level.

- [ ] Each asks for its seeds of power (7, 7, 8, 8 and 8) and shows its draws (1012 x5, 1013 x3 and
      2218 x3, 2224 x2, 2217 x2, 2231 x2 or 2226 x2) and its lives (2, 2, 2, 1, 2)
- [ ] In each battle room, the monsters that come in arrive on the room's second, third ... kill,
      whichever monster falls: kill them in another order and the same waves come at the same counts
- [ ] In `timespace-69`, the yak rooms end as the warrior yak (first) or the mage yak (second) falls,
      the yaks left walking off; Treekun comes on the third kill of its room, and its fall opens both
      doors, sends its yaks away and opens talk 7122. Closing talk 7120 moves the mission window's talk
      counter to 1/1, and the chest pays 241 gold a kill (16 656 for 69 kills)
- [ ] In `timespace-70`, the room that shows "Élimine tous les opposants." opens talk 7124 first and
      talk 7125 once cleared; the exit of the last room opens talk 7127 and the run is won only once it
      is closed
- [ ] In `timespace-71`, there is no exit: the run is won as the Great Hellhound (482) falls. The
      north holdout (150 s) and the south holdout (200 s) send 8 then 16 hellhounds every 30 seconds;
      the first opens the way to the second, and the second fills the south den, whose clear opens the
      lever room and the lair
- [ ] In `timespace-72`, the troupe (NPC 460) follows the party from its room and the run fails if it
      falls; the sealed key opens the key room's way on and the door to the last stand, which sends five
      waves in 150 seconds and then opens the exit with talk 7138
- [ ] In `timespace-73`, Recturus (NPC 464) follows the party, and the exit lets the party out only
      once ten Enkidus (483) have fallen
- [ ] The mission window shows an NPC to protect in 72 and 73 and none in 69 to 71
- [ ] Not verifiable yet: the four unknown rooms of 72

### Time-spaces 74 to 78

"Qui est l'ennemi ?" (74, TS 76, level 76), "L'explosion" (75, TS 77, level 77), "La destruction de
Chrysos" (76, TS 78, level 78), "Seli-Lusha" (77, TS 79, level 79) and "La résurrection du roi" (78,
TS 80, level 80). Point a test stone at each (74's is on map 116) and use a level 90 character with
30 Seeds of Power (1012); the texts below are the French ones the scripts use.

- [ ] Each stone's panel shows its level range up to 99, its seeds (9 for 74 to 76, 10 for 77 and
      78) and its draws (74 and 77: 1012 x5, 1013 x3, 2261 x2; 75: 1012 x5, 1013 x3, 2231 x2; 76:
      1012 x5, 1013 x3, 2226 x2; 78: none), and 76, 77 and 78 show 1312, 1314 and 1316 in the special
      slot. START takes exactly that many seeds and nothing else, and enters the first room
- [ ] The clock starts at 35:00, 30:00, 25:00, 20:00 and 20:00, and the run has 2, 3, 2, 2 and 3
      lives
- [ ] A clear pays 258.4, 261.8, 265.2, 268.6 and 288 gold per monster killed and 760, 770, 1170, 790 and
      2000 reputation; 76, 77 and 78 also give their special item on top of the drawn one
- [ ] In `timespace-74`, the four talk rooms (7143-7146) bring their monsters as the talk closes, and
      the three kill-all rooms are cleared as soon as they are entered
- [ ] In `timespace-74`, the 200-second holdout room sends two 473s every 30 seconds, adds a 473 from
      120 s and a 472 at 180 s; when its clock ends the door opens and the monsters left vanish
- [ ] In `timespace-74`, pulling the lever room's lever brings its fight; clearing it opens the way
      back and the door from the room at (4, 1) to the last room. In the last room, the end of the
      fight opens the exit and shows talk 7147
- [ ] In `timespace-75`, the room at (5, 9) talks (7148) a second after it is entered; each of the
      five fight rooms (7149-7153) brings its monsters as its talk closes while the 460 (and the 464
      in the last two) fight beside the party; the fifth fight shows "Élimine tous les opposants."
      and talk 7154, (5, 3) talks on entry (7155) and reaching the exit shows talk 7158
- [ ] In `timespace-76`, the last room (map 2105) holds four Koarens fighting beside the party; its
      talk (7159) brings the first monsters, then a 480/481/480 wave, the 445 and two 472s come on
      their own. Killing the 445 wins the run; letting the Koaren 314 die fails it at once
- [ ] In `timespace-77`, the three talk-and-fight rooms (7160-7162) bring their monsters as the talk
      closes, and the last fight (7163) opens the exit and shows talk 7164
- [ ] In `timespace-75`, `-77` and `-78` the same kind comes at two levels: click the monsters and read the level.
      Kind 477 is always 75. Kind 485 is 77, but 75 for the first two of 75, for the last waves of 75 and for some of
      77. Kind 486 is 78 or 80, set for each one in the script: the two that
      stand in the first battle room of 78 are 80
- [ ] In `timespace-78`, the camp talks (7165), each opponents room shows "Élimine tous les
      opposants.", opens both its doors once cleared and talks (7168, 7170-7174), the crossing talks
      on entry (7169), and the last room talks (7175), fights, opens the exit and talks again (7176)
- [ ] Not verifiable yet: the mission window (`minfo`), which this client does not draw
      (NosCoreIO/NosCore.ClientLab#34): the protect-an-NPC flag of 75 to 78, 76's single 445 goal
      and 78's talk counter

### Time-space 80

"Acte 5.2 : catacombes du Temple de Rashid" (80, level 81) comes from an older full-run log. Its
stone stands on Rashid Centre (map 196) at (52,172); use a level 81 character holding 20 time-space stones.

- [ ] The panel shows levels 81-99, 20 stones, the special reward (item 5913) and no clock; the
      mission window only asks to reach the exit
- [ ] The run is one line of fourteen rooms: ten catacomb rooms north from the entrance, the temple,
      then three rooms west to the exit
- [ ] Fallen Spirits stand in most rooms; the spirit hall, the silent hall, the temple, the
      traveller's room and the exit room each open with their dialog
- [ ] The traveller's room shows a second dialog when cleared, and the exit opens only once the
      last room is cleared

### Time-space reward chest

Copy `timespace-sample.csx` to `timespace-chest.csx`, point the row's `Script` at it, and add to its
definition `.WithGold(1000).WithReputation(50).WithReward(1012, 2).WithSpecialReward(2282, 1)
.WithDraw(1013, 3).WithDraw(1014, 1).WithFamilyExperience(200)`. Play it with a character in a family.

- [ ] The stone's panel lists the two draw items, the special item and the bonus item in their
      slots
- [ ] Win the run: the client opens the chest as the score window appears. It shows the bonus,
      special and drawn items; chat says 1000 gold and 50 reputation were earned, and the gold
      and reputation shown on the character go up by those amounts
- [ ] The bonus, special and one of the two draw items are in the inventory
- [ ] Confirming the score window gives nothing more
- [ ] The family window's history shows 200 family experience from the character
- [ ] With a full inventory, the items arrive in the parcel box instead
- [ ] Near the gold limit, the gold stops at the limit
- [ ] Let the clock run out: the score has no chest to open and nothing is given
- [ ] Win the run in a party of two and close one client the moment the score appears: signed in again, that
      player has the gold, the clear and, in a parcel if the chest was still closed, what the chest held

### Time-space levers

Copy `timespace-sample.csx` to `timespace-lever.csx` and point the row's `Script` at it. In
`OnFirstEnter`, drop the hall's monsters and add `run.PlaceButton(_hall, 1, new Spot(22, 31),
1000, 1045);`. Override `OnButtonUsed` to call `run.UnlockPortal(_hall, _lair)` and summon the
lair's boss.

- [ ] Inside the run a lever stands at (22, 31), labelled "Pull Lever (Before)", and the portal
      to the lair is locked
- [ ] Clicking the lever from a few cells away walks you to it and shows a two second "Pulling
      lever.." bar
- [ ] When the bar ends, the lever turns into "Pull Lever (After)", the whole room sees "The
      lever has been pulled." and the portal opens
- [ ] Clicking the pulled lever again starts no bar
- [ ] Clicking the lever again while its bar runs leaves the bar running and shows "This object
      is already in use."
- [ ] Walking away during the bar cancels it, the chat shows "Interaction cancelled as you
      moved." in red and the lever stays as it was
- [ ] Attacking during the bar lets the bar run to its end, then shows "This object has not been
      used yet." and the lever stays as it was
- [ ] In time-space 3, taking a key shows a two second bar; clicking the key again during the bar
      starts the bar over without a message, and walking away cancels it without a chat line
- [ ] With `toggles: true`, a second pull switches the lever back and runs `OnButtonUsed` again
- [ ] A second player who enters the room after the pull sees the lever already pulled

### Time-space lives

Copy `timespace-sample.csx` to `timespace-lives.csx`, point the row's `Script` at it, and add
`.WithLives(2)` to its definition. Leave the monsters' damage as it is and enter with a low HP
character so they kill you.

- [ ] The first death shows "You can be revived 1 more time(s).", your empty HP bar, and a question:
      at level 20 or lower "Mission will continue here. No penalty for level 10 or lower.", above
      it "Mission will be continued here. You will receive half your HP and MP."; you lie on the
      ground until you answer, however long you wait
- [ ] Either button stands you up where you fell, with half your HP and MP, still inside the run
- [ ] The second death ends the run: the score window says "Failed because all vitality was
      consumed." and you are sent back to where you entered from
- [ ] With `.WithLives(1)`, the first death ends the run the same way
- [ ] In `timespace-17` (Becoming a Warrior), die once: the run ends at the first death, with no
      revive question
- [ ] Let the clock run out instead: the score window says "Failed because time ran out."
- [ ] At level 20 or above with Seeds of Power in the bag, start the mission, press the exit button and answer Yes:
      the chat says "You have used 5x Seed of Power." and "Dignity reduced: -20", and you are back on the cell you
      entered from with your party, pet and partner. At level 19 or lower no seed is taken
- [ ] The same with fewer than 5 seeds: "You don't have enough Seeds of Power." in the middle of the screen, a window
      saying "I need 5 Seeds of Power.", and you are still inside with your dignity unchanged
- [ ] Give up a run in a party with one life left: the others read a failed score and are sent home two minutes later;
      with lives left they play on with one fewer
- [ ] Stand on another map, accept a friend's `$Accompany` invitation into their time-space and leave it: you are back
      on that other map, on the cell you stood on, not at the time-space's stone
- [ ] Slide with a charge skill (or let a monster push you) next to a time-space stone and enter without taking a
      step: leaving puts you back where the slide ended, not where it began
- [ ] Close the client in the middle of a started time-space and log back in: you are on the cell you entered from
      with your health, pet and partner as they were
- [ ] Enter a time-space that takes Seeds of Power and press the exit button in the first room
      before answering the start question: the exit question says you can cancel without Seeds of
      Power at the starting point, and after Yes the seeds are back in the bag and dignity is unchanged.
      With the bag and the parcel box (20 parcels) both full, the seeds come as one parcel more
- [ ] Enter the same time-space and close the client before answering the start question: after logging back
      in the seeds are in the parcel box. Close it once the mission has started and they are gone
- [ ] Not verifiable yet: the lives counter on the time-space HUD. The packet that draws it
      (`minfo`) freezes this client

### Time-space level penalty

Run `timespace-sample` (minimum level 1) with a level 10 character, killing a few monsters on
the way, then again with a level 60 character.

- [ ] At level 10, Mission Clear is preceded by the yellow chat line "18% of points reduced
      because of level penalty." and the points on the score window are the clear's points (see
      "Time-space running score") less 18% of them, the 18% rounded down
- [ ] At level 60 the line says 100% and the score window shows 0 points
- [ ] At level 1 no such line appears and the points are unchanged
- [ ] Let the clock run out with the level 10 character: no penalty line appears
- [ ] In a party of a level 1 and a level 10 character, only the level 10 one sees the line and
      the reduced points
- [ ] The points on the score window are the reduced ones, before the client adds its own bonuses

### Time-space score

Run `timespace-01` ("The Time-Space", level 5, seven rooms, two draw items, guards 320 in rooms 3
and 4) with a level 5 character that has never cleared it.

Before each clear whose `lev` is compared, set the level and the job level again with `$SetLevel` and
`$SetJobLevel`: both bars then start empty, so one clear's gain cannot reach the next level. Keep the
job level under its cap (20 for an Adventurer, 80 for the other classes), where job experience is
thrown away. A level-up or a capped job level leaves `lev` short of the gain and proves nothing.
Take off every experience bonus except Tart Hapendam's Martial Arts (buff 684): gear, medals and
other buffs.

- [ ] Clear it killing every monster, walking into all seven rooms and keeping both guards alive:
      Mission Clear shows the points, the monsters killed, 7 rooms, 2 NPCs left, and a "Perfect"
      stamp on monsters, rooms and NPCs. The reward draw offers two draws
- [ ] In time-space 24, let the second room's clock run out with monsters standing: they are taken away, the
      kills shown leave them out, and the monsters still get their "Perfect" stamp
- [ ] Leave one monster alive in a room you pass through: no stamp on the monsters
- [ ] The window draws no experience, job experience or gold. The `score` line carries them: 15
      experience per monster killed (3 × the minimum level 5), the kills × 21 / 4 rounded down as job
      experience, and 0 gold
- [ ] Right after the window opens, `lev` grows by six times the `score` line's experience and six
      times its job experience: three times for the low-level boost of a level 5 character, and twice
      for Tart Hapendam's Martial Arts (buff 684), which every character up to level 80 carries
- [ ] Clear it again at level 15: the `score` line has the same values for the same kills, and
      `lev` grows by four times both (twice for the level, twice for buff 684)
- [ ] Set level 81 and enter the run: entering takes buff 684 off, so check that its icon is gone
      before the first kill. Clear it: the window shows 0 points, and `lev` grows by exactly the
      `score` line's experience and job experience
- [ ] Let the clock run out: `lev` does not move
- [ ] Lure monsters onto a guard until it dies, then clear the run: the window shows 1 NPC left
      and no "Perfect" stamp on the NPCs. If the monsters never attack the guard, note that this
      check could not be run
- [ ] Leave a monster alive: the monsters have no "Perfect" stamp
- [ ] Every room of `timespace-01` lies on the way to its exit, so skip one elsewhere: run
      `timespace-02` ("The Trap", level 8, nine rooms) and enter every room except the dead end
      behind the east door of the third room (the room with the button; its south door leads on).
      Mission Clear shows 8 rooms and no "Perfect" stamp on rooms
- [ ] Clear it a second time and compare the window with the first clear's: the server now marks
      the run as cleared before, so note what the client shows differently
- [ ] Clear a time-space whose window lists a Sound Flower, such as `timespace-24`, and press Draw Item: the reward
      has none, and the quest window (`U`) says "Some Sound Flower are not opened!" under General quest. Click that
      line and confirm "Start quest ?": a hunt for your level takes its place and its talk opens
- [ ] With the first four places of the quest window taken, or in Loser Mode, the same clear adds no Sound Flower
- [ ] Leave a Sound Flower unopened and log in again: it is gone, while a quest started from one stays
- [ ] Finish a quest that came from a Sound Flower: a later clear can offer it again
- [ ] Press Draw Item on that second clear: the bonus and drawn items come, and the special slot, filled on
      the first clear, stays empty
- [ ] Fill the bag and the parcel box, then clear a time-space for the first time and press Draw Item: the
      special item is shown and posted all the same, and the other slots stay empty
- [ ] Fail a time-space never cleared twice and enter through the Loser Mode button. Kills raise neither the
      experience bars nor the running score and drop nothing; a cleared room still adds 50
- [ ] Clear it: the window is marked as a Loser Mode clear with 0 monsters and no draw, but keeps its points,
      rooms and stamps. Gold, reputation, experience and dignity do not move
- [ ] Press Draw Item: only the special item arrives. A quest that asks for the clear still completes
- [ ] In a party where only one member has cleared it before, each member's window reflects their
      own clear and their own level penalty
- [ ] Enter the same time-space alone, then with one and with two others who join before the start. The same blow
      takes a third less, then half as much, off a monster's bar as it does alone. It stays so once a member leaves. The
      helpers a monster calls with a skill (473 around a 472 in `timespace-76`) are not tougher
- [ ] In a party of two, have the member leave the time-space (the instance exit or a return
      scroll) as the leader walks onto the last exit, so the member changes map while Mission Clear
      is handed out. If the member sees the window, their `lev` still grows by their `score`
      line's experience and job experience, times their level's boost and buff 684 as above, their stone is gone and the stone shows as done on the map.
      The timing is hard to hit by hand; note when the member left before the window opened, since
      the check then proves nothing
- [ ] Let the clock run out: the failure window opens ("Failed because time ran out.") and the
      server sent `score 1`. Lose the last life instead: the failure window opens for that end too,
      from `score 3`
- [ ] Do the same in `timespace-sample`: running out of time sends `score 1`, not `score 2`
- [ ] Not verifiable yet: the last field of the score line. Every traced run of a level 76 or 98
      character carries 15 and every one of a level 6 to 20 character carries 1; NosCore sends 1 up
      to level 20 and 15 above. Where it changes between 21 and 75 is not known

### Time-space running score

Run `timespace-03` with a level 10 character. Its first room summons no monsters. In the second
room, use the key that opens the west door: the room behind it summons five monsters one at a time,
each flashing (the marked monster) while it is the one to kill. Kill nothing before that room.

- [ ] On entering the first room the running score at the top of the screen shows 0, and every
      later room shows the same score on entry
- [ ] Killing the west room's five monsters in order, the score reads 6, 17, 34, 56 and 84: five
      more for each marked monster in a row, plus 1 to 3 by how close the monster is to your level
- [ ] Clearing that room adds 50 at once (84 becomes 134)
- [ ] In another run, use the second room's other key, which opens the east door. In the room where
      three monsters stand at once, one of them flashing, kill the flashing one first and wait for
      another to start flashing. Then kill one that is not flashing: it adds only 1 to 4. The one now
      flashing then adds 6 to 9, not 11 to 14, so the run of marked kills started over
- [ ] In a party of two, let one player walk into a room with a red clock (the trap of `timespace-518`) and follow ten
      seconds later: the second player sees the same clock with the time left, under the goal and the "WARNING!!!" banner. Back in
      the room once the clock is over, neither the clock nor the goal of the room shows again
- [ ] Every room with monsters and no red clock has one of them flashing, also in a time-space such as `timespace-01`, and it
      is not always the same one from run to run
- [ ] In `timespace-11`, the room with the red clock: nothing flashes while the clock runs, emptying the
      room of a wave adds no 50, and the 50 comes once, as the clock runs out
- [ ] In `timespace-00`, kill both monsters of the room with the red clock before its two minutes are over: the clock
      goes, the door opens and the score rises by 50
- [ ] The Mission Clear window counts up to the clear's points: the running score shown when the
      run ended, plus 30% of it (rounded down) for the "Perfect" stamp on monsters, 10% for the one on
      rooms and 30% for the one on NPCs, plus 5 for each whole percent of the clock left when the run
      ended, less the level penalty. For example a running score of 134 with all three stamps and 61%
      of the clock left shows 134 + 40 + 13 + 40 + 305 = 532
- [ ] In a time-space whose last room ends the run as soon as its monsters are dead, the running
      score adds that room's 50 before the Mission Clear window opens, and the window counts up to
      the score including it
- [ ] Time added to the clock (a room that adds time when cleared) raises the total shown next to
      the clock only when the time left goes past it
- [ ] Not verifiable yet: a kill by a partner. NosCore scores it at the partner's own level, which
      the traces do not settle

### Monster levels in time-spaces

Enter `timespace-08` with a level 17 to 20 character.

- [ ] The Small Imps read level 18 when targeted, not the 27 they have on a map, and the one that
      comes in last reads level 20
- [ ] The imp of the first nest dies with about two thirds of its HP left, that of the second with
      over half, of the third with over a third and of the guard's room with about a quarter: it
      falls over at that hit, the other monsters leave and the door opens. The two imps of the next
      nest and those of the last room fight until their HP is gone
- [ ] In the second nest the first monster you kill brings a 55 and the second a 130, whichever they are
- [ ] A level 18 imp gives the same experience as any other level 18 monster
- [ ] The guard of the guard's room has 1430 HP, twice that of the same guard on a map. It fights the monsters around it. Once the room is won and you stand near
      it, it joins you, follows you into the next rooms and attacks what you attack

### Time-space deaths, protected NPCs and time-outs

Use two characters in a party. For deaths, run a time-space with three lives (`timespace-29`) with a
low HP character; for the protected NPC, `timespace-13` (Guard Bob, vnum 317, in the last room) and
any other time-space whose mission window shows the protect-an-NPC goal.

- [ ] Die in a room with the other party member: your HP and MP bars empty, your running score drops
      to 0, "You can be revived 2 more time(s)." shows, the death effect plays over the body, and the
      revival question opens about two to three seconds later, not at once
- [ ] The other member sees your score reset too, and their own next kill carries on from their
      score, not from 0
- [ ] The mission window is not sent again on the death; on the next room change it still shows the
      time-space's three lives
- [ ] Let the monsters kill Guard Bob in `timespace-13`: the run goes on for about two seconds, then
      "Failed to protect the NPC" shows and the failure window opens. In a time-space whose script
      does not announce the fall, the failure window opens after the same pause with no line first
- [ ] The same loss follows the fall of the guard of `timespace-00`, of Korrkoaren or
      Kenel in the last room of `timespace-31`, and of the Koaren Spy in the last room of `timespace-628`
- [ ] On entering `timespace-13`, `timespace-22` or `timespace-30`, the mission window shows the
      protect-an-NPC goal; on `timespace-01` it does not
- [ ] Let the clock run out: the failure window opens ("Failed because time ran out."), then the
      "Waiting Time for Mission" buff shows on every player of the run for about a second, then the
      chat says dignity was reduced by the character's level (at most 50)
- [ ] Fail the same time-space a second time, by time-out or by the protected NPC falling: between
      the waiting time and the dignity line the chat offers Loser Mode with the failure count
- [ ] A first failure of a time-space shows no Loser Mode offer
- [ ] In the party, let the other member kill monsters: your running score does not move. When they
      kill the last monster of the room you are both in, both scores grow by 50

### Time-space record score

Each stone keeps the best score any character has scored in it, and that character's name, on the
stone's panel. Use two characters of different accounts at level 5 and `timespace-01`.

- [ ] Before anyone has cleared it, the panel's high score shows 0 with no name
- [ ] Clear it with the first character: right after Mission Clear, "You broke the record score."
      shows, and the panel then shows the points of that window and that character's name
- [ ] Clear it with the second character scoring less: no record message, and the panel still shows
      the first character
- [ ] Clear it with the second character scoring more: the message shows and the panel switches to
      the second character's score and name
- [ ] Restart the world server: the panel still shows the record
- [ ] On `timespace-08` with a level 17 character holding at least 850 gold and the Seed of Power
      it needs, press the panel's record button: a question asks "850 Gold is required to challenge a
      record. Do you want to try it?"
- [ ] Answer yes: the gold drops by 850, the Seed of Power is used up and the first room opens as
      in a normal entry
- [ ] With 849 gold, answer yes: "You don't have enough Gold." shows, the gold stays and no run opens
- [ ] Press the record button on a stone other than `timespace-08`: nothing happens
- [ ] Not verifiable yet: the record cost of any stone but `timespace-08`, whether a record run
      differs from a normal one beyond its cost, and whether only record runs may set the record.
      NosCore lets any successful run, Loser Mode included, set it

### Raids

The parser gives each known raid gate (`Type` 1 in `ScriptedInstance`) its script from `instances/`.
The checks below use Mother Cuby, `raid-mother-cuby`. It is opened by item 1127, for levels
30 to 49 and teams of 5 to 15; the boss is 282 and its helpers 283, and dropping their `MaxHp`
makes the run quick. Use five characters at level 30 to 49, called A to E below, all on one map.
The raid's gate is the swirling portal its `ScriptedInstance` row places on a map (Mother Cuby's
stands at the top of Jelly Entrance, 2510 at 20,5). "A starts" means A steps on that gate and
confirms "Do you want to create the raid map?".

- [ ] A uses the seal: "You are the raid leader" appears in the middle of the screen and in yellow in the chat, the seal is gone from the inventory
- [ ] A uses a second seal: "Already Raid Leader." shows in green in the chat and the seal stays; a member of
      A's team who uses one reads "Already member of the team."
- [ ] A uses the Raid Seal of Hardcore Mother Cuby (13259) instead: "You are the raid leader" appears and
      the team is the Mother Cuby raid's. Winning it shows every player on the channel "A's team has
      completed the Mother Cuby hardcore raid." The run itself is the normal raid's for now
- [ ] B in a party with C uses a seal: "Cannot form a team as a party member." shows in green in the chat and the seal stays
- [ ] A invites B (the client sends `rd 1 <B>`): B is asked to join A's team; accepting puts B in it and
      A sees that B joined
- [ ] B answers an invitation A never sent (e.g. from an old dialog): nothing happens
- [ ] A, in the team, types `$Party F` for a player F outside it: A reads "Cannot form a party as a
      team member." and F is not asked. F types `$Party A`: F reads "The player is a member of a raid
      team." and A is not asked
- [ ] B blocks group requests (options) and A invites B: A reads that B blocks group invitations and
      B is not asked. B blacklists A instead: A reads the blacklist line and B is not asked
- [ ] B leaves before the start: B is told they are out and A reads "B has left the team." as a
      yellow chat line. A kicks C with the X beside C in the team
      panel: A is first asked whether to kick C, by name; C stays in the team
      until A says yes. Then C is told they were kicked and A reads "C kicked from the team." as a
      yellow chat line
- [ ] B joins again, then C joins: A and B read "C has joined the team." as a yellow chat line
- [ ] A disbands the team before starting: every member reads in red in the chat that the team was disbanded; if the
      team was on the raid board, A also gets "Removed from the raid list."
- [ ] A leaves while B and C stay: B becomes the leader and everyone is told
- [ ] With only A and B, A starts: "too few raid members" appears and nobody moves
- [ ] With D on another map, A starts: "all raid members should be on" appears
- [ ] With E at level 20, A starts: "level does not match" appears
- [ ] With E at level 91, A starts: the raid starts with E in it. E saw, in the chat, on joining
      (or A on using the seal, when A is the one above 49), that a raid box cannot be issued because
      the level does not match the raid's
- [ ] With E at level 91, the team wins: E gets the reputation but no Raid Box of Mother Cuby and no
      "Received raid box." line; the others get both
- [ ] With A to E on A's map, A starts: all five land in the field (2511) at 77,167 and a
      40-minute clock appears; eleven Cubies stand around the field, three levers at 79,107,
      41,70 and 26,162, and the portal at 154,11 is shut
- [ ] Pulling the lever at 79,107 brings 30 Piis around it, the one at 26,162 brings 20 Poisonous
      Hamsters north of it, the one at 41,70 brings nothing
- [ ] Pulling the lever at 86,15 moves whoever stands closer than 10 cells to it in a straight line, with their pets, to
      132,152; the one at 109,139 moves them to 82,22. Both switch back and forth, so a member left behind pulls it again
- [ ] Bringing the Cuby at 32,95 below half its HP calls 13 Wild Piis; the one at 108,6 calls
      Soft Pii Pods and Soft Piis. Killing either outright calls nothing
- [ ] A Cuby in a fight strikes a little more than once a second at most, and the player it hits can keep
      striking back
- [ ] Once the eleven Cubies are down and the three levers pulled (in any order), "A door has
      opened" appears and the portal at 154,11 leads to the square (2512) at 26,40, where Mother
      Cuby waits at 26,28. Its way back stays shut
- [ ] A steps on that portal while B to E stand elsewhere in the field: all of them arrive in the square with A. A member
      who is down at that moment comes along, still down, and stands up there 20 seconds after their fall. The door of
      every raid does this
- [ ] 30 seconds after the first player enters the square, and every 30 seconds after that, the room
      reads that the enemies receive reinforcements and 32 jellies come in around its corners; from the
      second wave on, nine Steel Hamsters come in a ring around Mother Cuby. A wave is skipped while the square already holds
      100 monsters; the next one after the count drops below 100 comes in as usual
- [ ] Killing Mother Cuby ends the raid: her loot (gold and items) is scattered around her, every
      member still inside gets one Raid Box of Mother Cuby (4684) and a red "Received raid box." chat
      line, the team
      is dissolved, and about thirty seconds later everyone is back where they stood on the
      map they started from
- [ ] A member with a full inventory gets "Not enough space" instead of the box, and the others
      still get theirs
- [ ] After that win, A uses another seal: right after the team window opens, A is asked "Do you
      want to invite the members of the last raid again?". Yes sends an invitation to every member of
      the team that just won, and each of them is asked to join A's new team as for a normal invite
- [ ] A freshly logged-in character, who has not won a raid since, uses a seal: no such question
- [ ] A member who knows the Collector's Guide (skill 136) sometimes gets a second Raid Box of
      Mother Cuby, with a second "received" line; a member without it never gets two
- [ ] A, B, C and D all hit Mother Cuby, D the least, and A lands the killing blow: after the reward
      lines the damage ranking window opens for every member still inside and lists A, B and C,
      highest damage first, each with their class, name, damage and share of the boss's HP. D is
      left out, and E, who never hit the boss, still sees the window
- [ ] Only Cubys are hit before Mother Cuby dies to a single player: the ranking lists that player
      alone; damage dealt to the Cubys counts for nothing
- [ ] A member holding 998 of a reward that comes two at a time: the reward tops that stack up to
      999 and the rest appears in a new slot, both at once and without a relog. The same holds for
      an Arena of Talents medal and a Glacernon raid reward
- [ ] B dies: every member, B too, sees "Teammate died: B" in the middle of the screen
- [ ] B dies: "You will be revived in 20 seconds. You can only be revived once." appears in an
      information box, B
      stays down for 20 seconds, then stands up with full HP and MP where they fell
- [ ] B dies a second time: the message now says the next death takes B out of the raid, and B
      stands up again 20 seconds later
- [ ] B dies a third time: B is back on the map they started from with 1 HP and out of the team, where
      "You have used all your lives." opens in an information box, and the raid goes on for the others
- [ ] Let the clock run out: the raid fails, nobody gets a box, the team is dissolved and
      everyone is sent back
- [ ] With a new seal, A opens a team with B to E and starts. B presses the exit button inside
      the raid: B is back on the map they started from and out of the team, the others see
      "B has left the team." in the middle of the screen, and the raid goes on for them
- [ ] During a raid the party panel on the left lists only your own pet and partner; the other members are in the
      raid window on the right
- [ ] The leader opens the raid by walking into the gate and leaves it: they are back on the gate itself. A member
      taken along comes back to where they stood
- [ ] C disconnects inside the raid: the others see that C left; when the last member
      disconnects, logging back in finds no raid room left
- [ ] D, not invited, cannot get into the team by any button while the raid runs
- [ ] A invites B, then A leaves and opens a new team with another seal; B accepts the old
      question: B stays out of A's new team
- [ ] With only A and B in the team, B disconnects before the start: A stays in the raid team
      and sees that B left
- [ ] With A to E, A starts: each member sees the raid's start banner once, on arrival, and the
      objective panel shows the team's lives as 5 of 5. Going through to Jelly Square does not show
      the banner again
- [ ] In Jelly Square, Mother Cuby's HP bar appears as she comes into view, and drops within about a
      second of each hit; a member arriving later sees it at once with her current HP
- [ ] B dies: every member's lives go to 4 of 5, and stay at 4 after B stands up again
- [ ] Members die until the panel shows 1 of 5 lives, then one more dies: instead of the usual line,
      that member reads "You will be revived in 20 seconds. If you die again, the raid will be
      cancelled." and the panel shows 0 of 5
- [ ] Any member dies once more: every member sees the raid's failure banner at once. About 3 seconds later the
      fallen one reads that they died and left the team, and is outside the raid's gate with 1 HP; the others
      follow a second later with the HP they had. Nobody gets a box
- [ ] With 0 lives left, a member closes the client instead: it ends the same way for the others. One who leaves with
      the exit button of the raid team panel costs no life, at 0 lives or before
- [ ] During a run, "Leave" in the team window is refused with a line in the middle of the screen; the raid's
      exit button still works, and the others read who left in the chat
- [ ] A member above the raid's level range joins: the others read "As <name>'s level does not
      correspond to that of the raid, the player will not be included in the lives or rewards
      received.", and once the raid starts the panel counts one life fewer than the team has members
- [ ] That member dies: the team's lives stay where they were
- [ ] Not verifiable yet: what a raid lost to its clock shows and how long it waits; NosCore shows no banner
- [ ] Killing Mother Cuby: her bar shows empty once and disappears, then the "boss defeated" banner
      shows for every member
- [ ] Loot thrown by a Glacernon raid boss flies out of the boss's cell and lands up to 10 cells
      away; each piece can be picked up where it lands
- [ ] With A to E inside Mother Cuby, every member's party panel shows each member's HP and MP
      bars, and they follow damage and healing within about a second, also after the win until
      everyone is sent back
- [ ] After the win, as each member is sent back to Jelly Entrance, their raid HUD (counters, boss
      bar, team window) is gone and they are no longer in a raid team
- [ ] In the Zenas raid, an Act 6 raid, the team window lists every member and each member's HP
      and MP bars follow damage and healing within about a second; as each member is sent back
      after the win, their team window and bars are gone
- [ ] On Jelly Entrance the gate shows at the top of the path; Chicken Farm Path shows its gate at
      19,3 and Castra's Gate its own at 24,3
- [ ] D, in no raid team, steps on the gate: "A team must first be created for the raid." shows in a bubble over D
- [ ] B steps on the gate: "Team leader must lead the raid." shows in a bubble over B. A team opened with another
      raid's seal gets "The raid does not match the seal."
- [ ] A uses the seal: the "Raid team" panel opens on the right with A alone, out of 15
- [ ] B joins, then C leaves: every member's panel adds B, then drops C, with A first
- [ ] Inside the raid, B dies once: B's line in every panel counts one death
- [ ] The raid board opens on the server's `rl`, and no menu that sends `rl 0` has been found yet,
      so the board checks below are run from a headless character's `rl` packets
- [ ] A registers the team (`rl 1`): A gets an information box saying the team is registered in the
      raid list
- [ ] A registers the team (`rl 1`): D, outside any team, gets a notification icon; opening it asks
      "Following player seeks members for the Mother Cuby Raid: A", and yes opens the raid board. B,
      in A's team, gets no icon
- [ ] A takes the team off the board and registers it again within ten seconds: D gets no second icon. Done again after
      ten seconds, D is asked again
- [ ] A registers the team (`rl 1`): D, outside any team, sends `rl 0` and gets A's team with A's
      name, level and class, the raid and the member count
- [ ] D clicks A's team on the board: the client asks the server who is in it (`rd 6 A`) and gets the raid, its
      levels and every member (`rdlstv`); no decoding error in the server log
- [ ] D asks to join from the board (`rl 3 A`): D joins without an invitation and every panel adds D
- [ ] A removes the team from the board: "Removed from the raid list." appears and D's board
      no longer shows it; B trying the same is told only the leader can
- [ ] A registers twice: "Already registered in the raid list." appears
- [ ] A starts the raid: the team is gone from everyone's board
- [ ] On a freshly parsed database, the Mother Cuby, Ginseng, Castra, Chicken King, Robber Gang, Glacerus, Lord Draco,
      Grenigas, Zenas and Erenia gates show without touching the `Script` column, even when the packet trace never
      went past the Castra or Chicken King gate
- [ ] In every raid the counters stand between the team's title and its members, never over them, and the boss's
      room counts one monster to hunt: 00/01 in the Glacerus, Grenigas and Zenas rooms as well
- [ ] Each Cuby in the field shows the raid-target mark the client draws over monsters the counter
      waits for; the Piis and hamsters do not
- [ ] Each Cuby killed and each counted lever pulled shows "New goal" to every member and takes one
      off the matching counter; no "lever has been pulled" line appears
- [ ] Killing Mother Cuby: every member still inside also gets 900 reputation, with the client's
      "reputation increased" line; a failed run gives none

#### Ginseng

Seal 1128, levels 40 to 59, gate at the top of Ginseng Entrance (2520 at 25,1). Raise A to E to
levels 40 to 59 first. Dropping `MaxHp` of the Ginseng (284) makes the end quick.

- [ ] A starts at the gate: the team lands in the south-west of the field (2521) with a two-hour
      clock, among the field's monsters, with nineteen levers spread over the map
- [ ] The portal at the top of the field (31,13) stays shut while levers are pulled and monsters
      fall
- [ ] Eight Giant Mandras carry the raid-target mark, at (86,181), (59,74), (32,31), (24,113),
      (160,38), (150,132), (149,178) and (122,123); the other Giant Mandras do not
- [ ] The raid window counts 8 monsters and 7 levers from the start; only the seven levers below
      take one off
- [ ] Pulling the levers at (113,145), (24,158), (83,113), (109,80), (126,14), (142,168) and
      (177,103) and killing the eight marked Giant Mandras opens it; the other twelve levers turn but
      open nothing, and killing unmarked monsters leaves the counter alone
- [ ] Whoever stands by the lever at (113,145) as it is pulled is sent to (24,172), by (142,168) to (158,117) and by
      (121,129) to (123,14)
- [ ] Through the portal the team lands at the bottom of the Ginseng Farm (2522) with the Ginseng
      at 31,37, thirteen Falling Rocks around it and pots along the top
- [ ] A minute after the seventh pot of the farm fell, and every 30 seconds after that, the room reads that
      the enemies receive reinforcements and 19 Ginseng Plantlets come in a ring around the Ginseng; from the
      second wave on, 13 Giant Mandras come with them. A wave is skipped while the farm already holds
      100 monsters. A team that kills him before that minute is up meets none of them
- [ ] Killing the Ginseng wins: its loot and thirty piles of gold scatter around it, every member
      still inside gets a Raid Box of Ginseng (4685) and 1200 reputation

#### Castra

Seal 1129, levels 50 to 69, gate on Castra's Gate (2500 at 24,3). Raise A to E to levels 50 to 69
first. Dropping `MaxHp` of Dark Castra (285) makes the end quick.

- [ ] A starts at the gate: the team lands in the south-west of the field (2501) at 15,172 with a
      two-hour clock, six levers spread over the map and the portal at 173,14 shut
- [ ] Twenty-two Dust Deaths carry the raid-target mark; the four around 25,50 do not
- [ ] Pulling the lever at 39,39 brings thirty Dust Deaths, the one at 167,155 fifty Weak Skulls and
      thirty Sad Dust Deaths, the one at 159,54 ten Dust Kings; the others bring nothing
- [ ] The lever at 15,119 sends whoever stands closer than 10 cells to it to 22,65, the one at 76,29 to 75,120
- [ ] With the twenty-two marked Dust Deaths down and the six levers pulled, "A door has opened"
      appears and the portal leads to the hall (2502) at 21,58
- [ ] Dark Castra waits at 21,12 with five Invisible Dust Kings and two Morning Stars
- [ ] Killing Dark Castra wins: its loot and thirty piles of gold scatter around it, every member
      still inside gets a Raid Box of Dark Castra (4686) and 1500 reputation

#### Chicken King

Seal 1195, levels 65 to 99, gate on Chicken Farm Path (2550 at 19,3). Raise A to E to levels 65 to
99 first. Dropping `MaxHp` of the Chicken King (388) makes the end quick.

- [ ] A starts at the gate: the team lands in the farm (2551) at 88,170 with a 40-minute clock,
      seven levers to pull and the portal at 84,90 shut
- [ ] Ten Gamecocks carry the raid-target mark; bringing one of those away from 91,131, 56,145 and
      142,116 below half its HP calls a pack within 10 cells of where it stands at that moment, also when it was
      led away from its place first. The one at 155,67 calls three Gamecocks, which carry no mark and do not
      count; the others call Chickies. The levers at 50,139 and 151,72 bring seven and six Jumpy Chickies within
      2 cells of the lever
- [ ] With skills that land one blow, a Jumpy or Dancing Chicky standing in the farm at the start, or
      brought by a lever, loses 45 HP a blow and dies on the 20th; a Gamecock loses 32 and dies on the
      100th. One called by a Gamecock loses 5 a blow and dies on the 32nd
- [ ] The lever at 76,145 moves whoever stands closer than 10 cells to it to 68,140; the teleport levers
      switch back and forth on each pull
- [ ] From the island of the lever at 31,114 that lever leads back to 43,146, and from the island of the Gamecock at
      118,35 the one at 149,42 leads on to 148,63
- [ ] With the ten Gamecocks down and the seven levers pulled, "A door has opened" appears and the
      portal leads to the grounds (2552) at 17,35, where the Chicken King waits at 19,20
- [ ] Once he fights, the Chicken King winds up each strike for two, four or six seconds, then lands with the
      blow around him on the cell his target stood on as the wind-up began; he never strikes twice at once and
      never jumps without a strike. Until he lands, no attack of a player, a NosMate or a miniature hurts him and
      the client shows the attack cancelled. Four, seven or ten Bird's Eggs appear within 11 cells of where he lands,
      each time on other cells, and lie there until he cries
- [ ] When the Chicken King cries (skill 463), every Bird's Egg still standing becomes an Eggy at
      once, on the cell where it lay; an egg killed before that hatches into nothing
- [ ] No miniatures (416) appear in his grounds unless a player casts Creation
- [ ] Three, five and seven minutes in, "Enemy reinforcements" appears and twelve Jumpy, twelve Dancing, then
      eight Grumbly Chickies come in from the edges; ten minutes in, five Gamecocks appear around the middle.
      Nothing comes in at nine minutes or after ten
- [ ] Killing the Chicken King wins: its loot and thirty piles of gold scatter around it, every
      member still inside gets a Raid Box of Chicken King (4689) and 1950 reputation; his loot is thrown
      around the cell he fell on, wherever his jumps took him
- [ ] Not verifiable yet: where the six teleport levers at 66,144, 92,35, 110,89, 148,146, 162,101 and 170,38 lead,
      which no trace shows; those six are not placed, so a team that leaves the island of the Gamecock at 128,11 for
      the east before killing it cannot go back

#### Robber Gang

Seal 1892, levels 80 to 99, gate on the Secret Path (2590 at 15,43). Raise A to E to levels 80 to 99
first. Dropping `MaxHp` of Ibrahim (1028) makes the end quick.

- [ ] A starts at the gate: the team lands in the hideout (2591) at 52,131 with a one-hour clock,
      eight levers and the door at 35,43 shut
- [ ] Neil (114,104) and Melki (74,43) carry the raid-target mark; the raid window counts the two of them
      and four levers
- [ ] As the hideout's 2nd, 3rd, 6th and 8th monster falls, Assassins appear at 122,111, then in
      three groups between 47 and 58 west to east and 164 to 174 north to south
- [ ] The levers at 109,142, 60,200 and 80,56 call Assassins, Bombers and Hunters and each moves the
      lever count, as does the one at 78,62, which calls nobody; the levers at 69,27, 72,56, 76,56 and
      49,207 never move the count, and the first two call five Hunters
- [ ] Each commander calls seven men around itself once its HP drops to half
- [ ] With both commanders down and the four counted levers pulled, "A door has opened" appears; the
      first member through brings the whole team into the pass (2592) at 30,117
- [ ] In the pass, Keru (87,213) and Garton (169,85) and the levers at 23,134, 87,209 and 202,209
      open the way on to 172,30 and the way back to the hideout
- [ ] The first member through brings the team into Ibrahim's room (2593) at 63,29; the way back
      never opens. Ibrahim waits at 63,59 with Shoran, Shay and two Hunters, and every 30 s the room reads
      that the enemies receive reinforcements and two each of Elite Samurai, Assassins, Hunters and Bombers
      join him until he falls
- [ ] Killing Ibrahim wins: three Raid Seals of Hardcore Ibrahim (13264), materials and thirty piles
      of about 19 500 gold scatter around the spot he fell on, every member still inside gets
      Ibrahim's Bag (1877) and 2400 reputation

#### Glacerus

Seal 5512, levels 80 to 99, gate on Water Grotto (2587 at 12,43). Raise A to E to levels 80
to 99 first.

- [ ] A starts at the gate: the team lands at the bottom of the grotto (2588) with a one-hour clock
- [ ] The portal at the top (13,7) stays shut until the lever at (13,21) is pulled
- [ ] Through it the team lands in Glacerus' den (2589), his HP bar shown at the top; killing him
      wins a Raid Box of Glacerus (4772)
- [ ] Opened with the Raid Seal of Hardcore Glacerus (13269) instead, the win is announced to every player
      on the channel
- [ ] 23 ghosts stand in the den: eight Ghosts of the Garrison (2100), five of the Bodyguard (2101) and ten
      Archers (2102). They go for Glacerus with the team, talk while they fight and cannot be attacked by the
      team; his blows land on them as well and some of them fall

#### Lord Draco

Seal 5500, levels 75 to 99, gate on Dragon Cavern Path (2567 at 16,1), which opens off Volcano Gate
(179 at 153,100). Raise A to E to levels 75 to 99 first. Lord Draco (2034) has ten million HP: drop
his `MaxHp` to see the end, keep it to see his leaps.

- [ ] On a freshly parsed database Volcano Gate has a portal at (153,100) that leads to Dragon Cavern
      Path at (16,37), drawn as Kertos' Cave with its music, and the portal there at (16,37) leads back
- [ ] A starts at the gate: the team lands at (16,38) of the cave (214) with a one-hour clock and as
      many lives as it has members
- [ ] The portal at the top (16,1) stays shut until the lever at (16,19) is pulled
- [ ] Through it the team lands at (21,41) of the lair (220), on a portal that never opens; Lord Draco
      waits at (22,13) with his HP bar shown
- [ ] He hits with Dragon's Breath (1223) and his basic attack (1227) from up to 20 and 6 cells away:
      each lands on everyone within 4 cells of the one he aimed at, the breath for 30% of maximum HP
- [ ] His breath is heard as its cast begins and again as it lands
- [ ] 25.5 seconds after the first player enters the lair, and every 25.3 seconds after that, he
      leaps: the cast of 1224 shows at the player he was fighting, everyone loses him as a target and
      no hit on him is accepted until he lands
- [ ] Two seconds into a leap twenty fireballs (2048) appear over the lair; each goes within 20 cells
      of a player, winds up 2.8 seconds, takes 20% of maximum HP from everyone within 4 cells of
      itself and is gone
- [ ] Four seconds into the first leap ten Draco's Flame Giants (2043) and ten Draco's Lava Spirits
      (2044) appear over the lair; a later leap brings them again only when none of them is left
- [ ] Seven seconds into a leap a mark shows on the cell the player he leapt at stands on then; 8.65
      seconds into it he lands there, everyone within 4 cells of the mark loses all their HP, and he
      can be hit again
- [ ] About two seconds after landing he casts 1226, which shows on him 8.2 seconds later and hurts
      nobody
- [ ] Killing him wins: his loot and eight piles of 20,000 gold scatter up to ten cells around the cell
      he fell on, and every member still inside gets a Raid Box of Lord Draco (9871), a Draco's Claw
      (2522) with the yellow "received" line, and 2250 reputation; the team is sent back to the gate 30
      seconds later
- [ ] A uses the seal and B joins: B reads, in the chat, a yellow line saying Lord Draco can be won 5 more
      times today
- [ ] On entering the cave every member reads that line;
      after the win it says 4. After a member's fifth win of the day, starting again from the gate is
      refused with the yellow line that the raid's daily limit is reached, and a second one that the
      Ticket of the Elemental Journey Through Time lets them take part again. That member's own seal
      is refused with the same lines and stays in the bag
- [ ] With a win of Lord Draco or Glacerus used today, double-click a Ticket of the Elemental Journey
      Through Time (5511): a yellow line per raid says its daily limit has been reset, the ticket is used up
      and the raid can be won five times again. With no win today the ticket stays
- [ ] Over two runs, the fireballs and the summons land on different cells each leap and each run
- [ ] Not verifiable yet, as one trace with two leaps is all there is: what sets a leap off (taken to
      be the clock above), whether the summons come at every leap or only while none is left, where
      the fireballs and the summons appear (drawn at random; the trace shows a quarter of the summons on
      one cell), what 1226 does beyond its animation, and whether he ever casts 1225, which his data
      lists and the trace never shows (he is kept from it)
- [ ] Not done: his loot comes as he falls, where the trace shows it six seconds later and the gold two
      seconds after that; a breath or basic attack already winding up when a leap begins still lands;
      the landing is shown as a blow on himself rather than on the marked cell

#### Grenigas

Seal 5922, levels 85 to 99, gate on Grenigas Square (2536 at 26,25). Raise A to E to levels 85
to 99 first. Dropping `MaxHp` of the Fiery Giant (1925) and of Grenigas (1058) makes it quick.

- [ ] A starts at the gate: the team lands in the south-east of the Lava Path (2537) with a
      two-hour clock
- [ ] The raid window counts 2 monsters and 2 levers in the Lava Path, and 3 and 3 in the next field
- [ ] The portal at (17,21) stays shut while one of the levers at (41,162) and (147,31) is up,
      and while either Fiery Giant lives; other monsters do not count
- [ ] With both levers pulled and both giants dead it opens onto Way of the Phoenix (2538)
- [ ] There the portal at (48,10) needs the levers at (34,75), (167,30) and (165,168) and the
      three Fiery Giants, and leads to Grenigas Temple (2539)
- [ ] Grenigas' HP bar shows at the top in the temple. Killing him wins: every member still inside
      gets a Raid Box of Grenigas (4698) and is sent back to Grenigas Square

#### Zenas

Seal 5883, levels 85 to 99, gate on map 232 at 103,125. Raise A to E to levels 85 to 99 first.
Dropping `MaxHp` of Archangel Lucifer (2553) and of Zenas (2504) makes it quick.

- [ ] A starts at the gate: A, C and E land at 90,103 and B and D at 245,102 of map 2602, with a
      one-hour clock and Zenas at 160,128 among her guards
- [ ] After ten seconds "Zenas' first test will start" shows, and twenty seconds later seven
      Guardian Knights, Commanders and Mages close in on each start cell; each Knight shouts
      "We have to stop them! Punish these evil forces!" in a bubble as it appears
- [ ] Killing the 21 guards of the west pack (around 90,103) opens a raid portal at 91,149 and
      shows "first test passed"; the east pack does not count
- [ ] One player stepping on it brings every member, with their partners, to 88,175
- [ ] Thirty seconds after the portal opened, Archangel Lucifer appears at 160,269
- [ ] Killing Lucifer takes every guard left off the map, drops its loot around 160,269 and shows
      "second test passed"; five seconds later a raid portal at 160,247 carries the team to 160,217
- [ ] Thirty seconds after Lucifer fell, Priestess Kelly, Priestess Molly, an Initiate and seven
      Crusaders of the Second Squad appear around 160,217, a one-minute red clock starts and a
      Knight, a Commander and a Mage come every eight seconds, each on one of the Crusaders' seven
      cells; over the seven waves the cells they take differ from one wave to the next and from one run
      to another
- [ ] Kelly says "I'm weakening Zenas' power. Please protect me until I've finished my prayer." in a bubble as she appears
- [ ] The Initiate and the Crusaders fight the guards; Kelly and Molly do not
- [ ] When the red clock ends it stops, "all tests passed" shows, and six seconds later a raid
      portal at 160,203 carries the team to 159,170, before Zenas
- [ ] Killing Zenas drops her loot and gold around where she fell and every member still inside gets a
      Simple Raid Box of Zenas (9844)
- [ ] Not verifiable yet: Zenas' talks to the team at the start and after the tests, the Second Squad moving before
      Zenas, and where the portal at 233,129 that opens when Lucifer falls leads

#### Erenia

Seal 5882, levels 85 to 99, gate on Hell's Gate 4 (236) at 130,117. Raise A to E to levels 85 to 99
first. Dropping `MaxHp` of the Broken Seals (2555), the Guardian Stone (2556), Overseer Amon (2552) and
Erenia (2514) makes it quick.

- [ ] A starts at the gate: the whole team lands at 81,107 of map 2605 with a one-hour clock and a
      twenty-minute red clock, Erenia at 160,129 among her guards, five Broken Seals and a Crusader
      Commander at 242,106. The team window is the ordinary one (rdlst, raid), not the Act 6 one
- [ ] After ten seconds "Erenia's first test will start shortly" shows, and twenty seconds later 24
      angels (Knights, Commanders and Mages) ambush the team around 90,103; each of the eight Knights
      says "It's an ambush! Sneeky angels!" in a bubble as it appears
- [ ] Killing all 24 shows "first test passed"; five seconds later a raid portal at 90,153 carries the
      team to 85,170
- [ ] Breaking the five Broken Seals shows message 2214; ten seconds later the Guardian Stone appears
      at 235,166
- [ ] Breaking the stone opens a raid portal at 236,169 (to 220,128) three seconds later, and Overseer
      Amon appears at 240,104 three seconds after that; a Knight, a Commander and a Mage join him
      six seconds later, and the Crusader Commander fights him
- [ ] Killing Amon takes every guard off the map, drops his loot around 241,105 and stops the red
      clock; six seconds later a raid portal at 247,101 carries the team to 159,167, before Erenia
- [ ] Two seconds after Erenia is first hit, and every 17 seconds after, two players standing are sent
      to 160,217 and Guardian Commanders appear at 159,227 and 169,216 (four from the third time on).
      They come back to 160,165 once both Commanders fall or 15 seconds later, and those Commanders go
- [ ] Each time, Erenia's bubble says "Hey, take this kiss of death. *Muah*" and each player sent says
      "The kiss of a goddess! Wow!" over their own head
- [ ] A member who disconnects inside costs the team one life, as a fall does; one who leaves with the exit
      button of the raid team panel costs none
- [ ] Killing Erenia clears the hall, drops her loot and gold around where she fell, and every member still
      inside gets a Simple Raid Box of Erenia (9845); about 30 s later they are back on Hell's Gate 4
- [ ] Not verifiable yet: what ends the run when the red clock runs out

#### Witch Laurena

Only the entrance is coded (#4204); the fight, the win and the chest are not.
Seal 5977, levels 70 to 99, teams of 20 to 40, gate in the Witch's House (2515) at 19,3. For a solo
check, set `ForTeams(1, 40)` in the build copy of `raid-witch-laurena.csx` only.

- [ ] Before this raid had a script, using the seal and stepping on the gate does nothing
- [ ] A starts at the gate: the team lands at 48,85 of Laurena's room (2514) with a one-hour clock,
      Witch Laurena (2326) at 53,59 with her boss bar, and the raid window counts one monster to hunt
- [ ] Killing Witch Laurena wins the raid and pays 2 100 reputation
- [ ] Not verifiable yet: the cheese and grass the room holds in a trace, every member needing a seal,
      and the raid's chest

### Instant Combat

Run `$Event InstantCombat` as a GM to skip the countdown, or wait for the next hour (the
countdown starts at :55). Use two characters on a base map.

- [ ] The countdown says "In 5 minute(s) Instant Combat will begin.", then 1 minute, 30 seconds
      and 10 seconds, in the chat and as a notice, in the client's language
- [ ] "An Instant Combat has started" shows as a notice only (not in the chat) and the join
      question appears as an icon; a second `$Event InstantCombat` answers that the event is
      already running
- [ ] Clicking the icon opens the question without a "Corrupted packet received: guri" line in
      the world log; closing it with No leaves the character out of the fight
- [ ] The character that has not answered sees "An Instant Combat has started" again 7, 14 and
      21 seconds after the start; the one that said yes does not
- [ ] A character inside a time-space at the start sees "An Instant Combat has started" once, and
      gets neither the question nor the reminders
- [ ] After 29 seconds whoever said yes is moved to the Instant Combat map, landing within five
      cells of 42,33; whoever did not has the question removed
- [ ] Characters of level 45 and 85 land in different rooms, each fighting its own bracket's
      monsters
- [ ] With only one or two characters in a room, 9 seconds after they arrive they are all sent back to where they
      signed up and then told "There are not enough players to play together."; no wave comes. With three the fight goes on. The other
      checks here need three characters (that two are too few was never seen, only that one is and three are not)
- [ ] About 10 and 3 seconds before the first wave "A horde of monsters is slowly approaching..."
      shows, and the first wave comes with "Woah! Monsters have appeared!" about 24 seconds after
      arriving
- [ ] Each later wave is announced by "The monsters will appear in 40 seconds." and by "A horde of
      monsters is slowly approaching..." 15 seconds before it lands, without "Monsters have
      appeared!"; the second wave lands 160 seconds after the first, the others 150 seconds
      apart, five in all, the last one with a boss
- [ ] 30 seconds before each of the four later waves, every character in the room receives the
      previous wave's prize straight in the bag: a yellow line naming the wave's reward, then a
      "You received ..." line per item; nothing is dropped on the map. At level 80 and above the
      prize also pays 20 000, 30 000, 40 000 then 50 000 gold with its own green line, and the
      items are 10 Huge Recovery Potions with 3 Attack Potions, then 3 Defence Potions, then
      3 Attack Potions and 3 Energy Potions, then 5 of item 1030 and 20 of item 2282. At
      level 70 to 79 the prizes are 5 Large
      Recovery Potions and an Attack Potion, 5 Large Recovery Potions and a Defence Potion,
      10 Large Recovery Potions with one of each, then 10 Huge Recovery Potions, a Half Moon
      Crystal and 3 Energy Potions
- [ ] At level 80 and above a prize now and then also brings a reward box, item 5722 (about 1 prize in 45) or item
      5723 (about 1 in 29), with its own "You received ..." line after the usual items
- [ ] A character that hits no monster between two prizes gets only the red "You cannot receive
      the reward because you don't have enough action points." line at the next prize, and
      nothing in the bag; one that hits once gets the prize
- [ ] At level 80 and above a prize needs the character's own damage to the wave's monsters since
      the last prize: about 25 000 for the first wave, 67 000, 110 000 and 165 000 for the next.
      A level 85 character that lands a few weak hits in the first wave gets the red line; one that
      deals more than 25 000 gets the prize, and its damage does not carry over to the next wave.
      Partner and pet damage does not count
- [ ] Not verifiable yet: what a prize needs below level 80; there one hit that hurts is enough
      until a trace settles it. Below level 80 prizes pay no gold, since no trace shows those
      brackets' amounts
- [ ] "The battle ends in 12 minutes" shows 3 minutes after the first wave, then 10, 5, 4, 3,
      2 and 1, and "Instant Combat will end in 30 seconds" half a minute
      before the end; no timer bar is shown
- [ ] Killed monsters do not come back, and leave neither items nor gold on the ground
- [ ] Dying sends the character back where they came from with 1 HP, without the revive question
- [ ] Clearing the last wave once it is out gives level x 1000 gold, level x 50 reputation and
      level x 100 SP points, each told on its own yellow line ("... Gold received as reward for
      victory." and so on), then a portal opens at 47,33 and "You have won the Instant Combat"
      shows; nothing says when the players will be sent back
- [ ] Stepping into that portal sends the character back where they came from at once
- [ ] Ten seconds after the win everyone still in the room is back where they came from
- [ ] Not clearing it within 15 minutes of the first wave sends everyone straight back to where
      they signed up, then shows "Instant Combat is over." with "Time limit exceeded!", and
      gives nothing more
- [ ] The fight's timing comes from `instances/instant-combat.csx`: changing a wave's time there
      and restarting the world server moves that wave
- [ ] Say yes, disconnect and come back before the sign-up closes: the character is still taken to the
      room
- [ ] Fall in the last two seconds: the character is back where they signed up, alive with 1 HP and 1 MP
- [ ] Leaving the room as its last player closes it; a new Instant Combat still starts afterwards

### Icebreaker

Run `$Event IceBreaker` as a GM to skip the countdown, or wait: the first one starts 40 minutes
15 seconds after the world server (its countdown 5 minutes before), and each next one 40 minutes
15 seconds after the previous one ended. The first run is for levels 1-25, then 20-40, 35-55,
50-70, 65-85 and 80-99. Use two characters in the bracket on a base map, each with at least 500
gold (20 000 for 80-99).

- [ ] The countdown says "In 5 minute(s) 1~25 Icebreaker will start for all levels.", then
      1 minute, 30 seconds and 10 seconds, as a notice only (not in the chat), in the client's
      language
- [ ] "Icebreaker has started" shows as a notice only; only characters in the bracket on a base
      map get the join question, which asks for 500 gold (20 000 gold for 80-99)
- [ ] Saying yes takes that gold and moves the character to the Icebreaker map at once; without
      it, it says "You don't have enough Gold"
- [ ] Saying yes after 9 seconds says "You cannot join Icebreaker once it has started!"
- [ ] When nobody says yes, "Icebreaker time has elapsed" shows as a notice 9 seconds after the
      start, and the next countdown begins 35 minutes 15 seconds after that
- [ ] With one character in the map, it ends at once: "Icebreaker is over" and the reward
- [ ] With two, "PvP will be available shortly..." shows three times, then "Begin attack!"; before
      that, nobody can hit anybody
- [ ] After "Begin attack!", players hit each other, but never members of their own group
- [ ] A character whose HP reaches zero is not offered a revive: "X is frozen." shows, they stand
      up with full HP, cannot move or attack, the ice effect plays on them, and nobody can hit them
- [ ] When one player (or one group) is left standing, "Icebreaker is over" shows and they get the
      bracket's gold (100 / 1 000 / 3 000 / 5 000 / 10 000 / 20 000), level x 10 reputation, and
      dignity raised to 100 if it was lower; frozen players get nothing
- [ ] With a GM, use `$BlockRep <player> 10` on a player at -100 dignity. Have that player win. Before anyone
      leaves the room, the winner sees full dignity with unchanged reputation and the other player sees
      the winner's reputation icon again
- [ ] "You will return to the starting position in 10 seconds." follows, then everyone is back
      where they came from and can move and attack again
- [ ] After 10 minutes without a winner, "Icebreaker will end in 30 seconds" then "Icebreaker time
      has elapsed" show and nobody is rewarded
- [ ] The warnings, the start of PvP and the ten-minute limit come from `instances/ice-breaker.csx`:
      changing a time there and restarting the world server changes it in game
- [ ] A frozen player who logs out does not stop the others' fight, and the last player leaving
      the map closes it

- [ ] Move `ice-breaker.csx` out of `instances/` and run `$Event IceBreaker`: no countdown or
      start notice appears and the world server logs no error. Instant Combat, Land of Death,
      the Arena of Talents and the Act 4 raids skip the same way without their script

### Rainbow Battle

Run `$Event RainbowBattle` as a GM to skip the countdown, or wait for an odd hour (the countdown
starts at :55). A battle needs 10 to 30 characters of level 70 or more; for a two-character test,
set `ForTeams(2, 30)` in `instances/rainbow-battle.csx` and restart the world server.

- [ ] The countdown says "In 5 minute(s) The Rainbow Battle is starting.", then 1 minute, 30 and
      10 seconds, in the chat and as a notice, to characters on a base map only
- [ ] On the hour "You can sign up for the Rainbow Battle now!" shows as a notice only, and each
      character of level 70 or more, even inside a time-space, gets "Do you want to take part in
      the Rainbow Battle?"; the "Rainbow Battle Registration" choice of its NPC signs up the same
      way during the 29 seconds the sign-up is open
- [ ] When the sign-up closes, a character that did not sign up has the question removed
- [ ] Signing up shows "You have signed up for the Rainbow Battle." and the battle search window
      with the time left; its Cancel button closes the window and takes the character off the list;
      a character under level 70 reads "Your level is too low. You can only enter from level 70."
- [ ] With too few characters, "The Rainbow Battle cannot start because there is no opponent
      available." shows and nobody moves
- [ ] The same when one of those signed up logs out in the last second: the others still read it, and the next battle can start
- [ ] Otherwise each character lands on their side's edge
      of map 2010 (red on the left, blue on the right) with full HP and MP, is told "You are in the
      Red Team." or "You are in the Blue Team.", and the team window lists their teammates
- [ ] "Battle started" shows with a 7-minute clock; seven Rainbow Crystals stand on the field (one
      large in the middle, four medium, one small near each base), all neutral
- [ ] Clicking a crystal not held by your side fills a 5-second bar; once full, the crystal takes
      your team's colour, the other side reads "Enemy has captured: <crystal>" (or "Our team's
      <crystal> has been captured." when it was theirs) and the crystal counts in the score window
- [ ] Every 10 seconds each side earns 1 point per small, 2 per medium and 3 per large crystal it
      holds, "the red/blue team has earned N points" shows, and the score window updates
- [ ] Players of the other team can be hit; teammates cannot
- [ ] A character whose HP reaches zero is frozen where they stand with full HP for 20 seconds
      ("Ice effect" message), stands up in the ice after the fall, cannot move, attack or be hit,
      and "X defeated N players." shows for the one who got them
- [ ] Clicking a frozen teammate fills a 3-second bar, then "X freed Y from the ice." shows and the
      teammate moves again; left alone, they thaw after 20 seconds back at their base
- [ ] The team window's leave button asks for confirmation; confirming sends the character back where
      they came from with the team window closed, and the battle goes on for the others, whose team
      window no longer lists them; a teammate who disconnects goes off the list the same way
- [ ] "The battle ends in 30 seconds." shows at 6:30; at 7:00 "Red Team won", "Blue Team won" or
      "Draw" shows, winners read "You won the Rainbow Battle!" and get 3 Rainbow Coins and 1,000
      reputation, the others read "You lost the Rainbow Battle." and get 1 and 500; 10 seconds later everyone is back where they
      came from with the team window closed
- [ ] Move `rainbow-battle.csx` out of `instances/` and run `$Event RainbowBattle`: no sign-up
      appears and the world server logs no error

### Sheep Farm

Run `$Event SheepFarm` as a GM to skip the countdown, or wait for 01:15, 04:15, 07:15 and so on, every third hour (the
countdown starts five minutes before; from then until the raid is over `$Event SheepFarm` answers
that the event is already running). Use at least two characters standing on a world map, one of
them on a specialist card. The map (2009) and the sheep (monster 9) come from a parse.

- [ ] At the slot the call to register for the Sheep Farm raid shows and the question "Do you want to join the Sheep
      Farm raid?" opens; a character inside a
      time-space is not asked
- [ ] Answering yes opens the wait window with about 29 seconds on it; its cancel button closes it,
      says the registration was withdrawn, and that character stays where it is
- [ ] Answer yes, then open a raid team before the wait is over: that character is not taken to the farm and reads "You
      cannot register while you are in a raid team." The same goes for Dodge Meteor and the Bushi King. Signing up for a
      second mini-game while waiting for one says "You are already registered for another mini-game."
- [ ] Answer yes, then enter a time-space or a Miniland before the wait is over: that character stays there and reads "You
      cannot enter now." The same goes for Dodge Meteor, the Bushi King, Instant Combat and the Rainbow Battle
- [ ] When the wait is over every character that said yes stands on the farm on a cell of its own,
      looking like a sheep to itself and to the others, off its specialist card and with no buff left;
      the ranking window is open and empty
- [ ] "In 30 second(s) The Sheep Farm raid starts soon" shows in yellow in the chat, then 10, 5, 3, 2
      and 1; 40 seconds after the arrival the line shows in red and in the middle of the screen
- [ ] A few sheep walk about during the wait and four more appear every five seconds once the
      catching is open; they wander and never attack
- [ ] A click on a sheep selects it, as on any monster, instead of walking the character there
- [ ] When the catching opens a catch button (key Y) shows beside the character; it goes for the ten
      seconds after a catch and comes back
- [ ] With a sheep selected within two cells, the catch button (key Y) catches it
- [ ] A skill used on a sheep or on a player does nothing and says "Can't be used here"
- [ ] On the farm every character walks at the same slow pace (speed 5), whatever its class, set and shoes; the
      Dodge Meteor gives everyone 11, the Bushi King Defence a swordsman 12 and an archer 13
- [ ] In all three raids the specialist key does nothing, a potion or a mount says "You cannot use this item while
      you are transformed.", and a pet or partner stays out of the raid and is back beside its owner afterwards
- [ ] Clicking a sheep from three cells or more says it is too far away; from two cells or less the
      character plays its catch, the sheep falls and the ranking shows 5 points and one sheep more
- [ ] For ten seconds after a catch nothing more can be caught, then the cursor works again
- [ ] Clicking another player within two cells fells them: they lose 20 points (the score can go
      below zero), the striker gains 20 and one kill and reads "The enemy is already
      defeated.", and both lines of the ranking change for everyone
- [ ] A member of a raid team who answers yes reads "You cannot register while you are in a raid team." and is
      not taken in; the same holds for the Bushi King Defence and the Dodge Meteor
- [ ] Answer yes, close the client and log back in before the 29 seconds are over: the character is taken to the
      raid with the others; the same holds for the Bushi King Defence and the Dodge Meteor
- [ ] The fallen character reads that it revives in 20 seconds, cannot be struck again meanwhile, and
      20 seconds later stands on another cell with full HP, still a sheep, under Odin's Blessing
- [ ] Four minutes after the catching opened "1 minute until the game ends." shows in the middle of the screen
- [ ] Five minutes after the catching opened the final ranking shows; closing it (Escape) sends the
      character back where it came from in its own look, and one that does nothing is sent back
      11 seconds later
- [ ] With the final ranking everyone above 0 points gets Wolf in Sheep's Clothing Gift Boxes and Acorns, each
      with a yellow line in the chat: 3 and 15 for the first, 2 and 10 for the second, 1 and 10 for the third,
      1 and 7 for the others. Of two players with the same score the one who reached it first ranks higher.
      A player on 0 points or below gets nothing, whatever the rank
- [ ] In all three raids a prize that finds no room in the bag is still named in the chat and arrives as a parcel
- [ ] Stop the world server, move `sheep-farm.csx` out of `instances/`, start it again and run
      `$Event SheepFarm`: no question appears and the world server logs no error
- [ ] Not verifiable yet: how many players a farm takes before a second one opens and whether too few call it off, whether members of one group can strike
      each other

### Bushi King Defence

Run `$Event BushiKingDefence` as a GM to skip the countdown, or wait for 00:15, 03:15, 06:15 and so
on, every third hour. Use at least two characters standing on a world map, one of them on a specialist card; with two, one
lands on each side. The map (9307), the kings (monster 839), the soldiers (2200 to 2208), their drops
(items 5952 to 5956) and card 386 come from a parse.

- [ ] At the slot "You can now register for the Bushi King Defence raid" shows and the question
      "Do you want to join the Bushi King Defence raid?" opens; a character inside a time-space is
      not asked
- [ ] Answering yes opens the wait window with about 29 seconds on it; its cancel button closes it
- [ ] With one character only, the wait ends with "Not enough players registered" and nobody moves
- [ ] With two or more, each stands at (35,13) or (38,59) of the field, off its specialist card
- [ ] "In 30 second(s) The Bushi King Defence raid starts soon" shows in yellow in the chat five
      seconds after the arrival, then 10, 5, 3, 2 and 1
- [ ] 35 seconds after the arrival a king stands at each end of the field with its HP bar on screen,
      and two buttons (attack and skill) show beside the character
- [ ] A second later, then every three seconds, one or two soldiers leave each end and walk straight
      to the other end; each is marked with its side's colour
- [ ] A soldier that reaches the king strikes it once and falls, and the king's bar goes down
- [ ] A normal skill does nothing and says "Can't be used here"
- [ ] The attack button on a soldier of the other side within six cells strikes it: a common
      soldier falls to the second strike; on a soldier of the character's own side or on a king it
      does nothing, and from further away "Too far away" shows with the number 6
- [ ] With each strike that lands the attack button greys out and comes back about half a second
      later
- [ ] The strike that fells a soldier shows the character's action points in yellow in the chat, ten
      more each time
- [ ] Now and then a fallen soldier leaves an item beside the lane, on the side of the character
      that felled it; walking over it and picking it up puts nothing in the bag and sends one more
      soldier from the character's own end
- [ ] The skill button on a player of the other side within eight cells takes a fifth of their
      HP and leaves them under a two-second effect; it works again 12 seconds later
- [ ] The skill on a player with less than a fifth of their HP left beats them: their HP bar shows full, they
      stand frozen for ten seconds, then fall and read "You have been defeated."; ten seconds later they stand
      up at their own end with full HP and five action points less (a yellow line shows the new number)
- [ ] When a king's HP reaches 0 everything on the field disappears and "Red team won" or "Blue team
      won" shows; a character that felled no soldier reads "Not enough action points"
- [ ] A character that felled a soldier receives ten of item 5947 and two of item 5957 on the side
      that won, and five of item 5947 on the other
- [ ] 19 seconds later "Time's up" shows, and a second after that every character is back where it
      came from with the two buttons gone
- [ ] Move `bushi-king-defence.csx` out of `instances/` and run `$Event BushiKingDefence`: no
      question appears and the world server logs no error
- [ ] Not verifiable yet: what happens after five minutes with both kings
      standing (here the king with more HP left wins), what the skill button does with nothing
      selected, and how a client tells the two sides' players apart

### Dodge Meteor

Run `$Event DodgeMeteor` as a GM to skip the countdown, or wait for 02:15, 05:15, 08:15 and so on,
every third hour. Use at least two characters standing on a world map, one of them on a specialist
card. The map (2004), the meteors (monsters 2116 and 2117), their skills (1264 and 1265), card 635 and
item 5947 come from a parse.

- [ ] At the slot "You can now register for the Dodge Meteor raid" shows and the question "Do you
      want to join the Dodge Meteor raid?" opens; a character inside a time-space is not asked
- [ ] Answering yes opens the wait window with about 29 seconds on it; its cancel button closes it,
      says the registration was withdrawn, and that character stays where it is
- [ ] With one character only, the wait ends with "Not enough players registered" and nobody moves
- [ ] With two or more, each stands on a cell of its own on the raid's map, off its specialist card,
      in the raid's look to itself and to the others
- [ ] "In 30 second(s) The Dodge Meteor raid starts soon" shows in yellow in the chat five seconds
      after the arrival, then 10, 5, 3, 2 and 1
- [ ] 37 seconds after the arrival the first meteors appear all over the map, and more every two
      seconds: 12 of one kind and 4 of the other in the first round
- [ ] Each meteor plays its cast 0.3 to 1.6 seconds after it appears, not all of a wave together; the
      heavy kind goes off 1.3 seconds after its cast and the other 2.85 seconds after, and both are gone
      at once
- [ ] A character within four cells of a meteor going off loses half of its full HP to the common
      kind and four fifths to the heavy kind; one five cells away loses nothing
- [ ] A normal skill does nothing and says "Can't be used here"
- [ ] A character with no HP left lies in its own look; three seconds later it reads "The Dodge
      Meteor raid was not completed", receives ten of item 5947 and stands where it came from with
      full HP, while the raid goes on for the others
- [ ] A minute into the round the meteors stop and "The meteor comes again 10 seconds later" shows
      in the chat and in the middle of the screen; ten seconds later they fall again, 4 more of the
      common kind and 2 more of the heavy kind in each wave
- [ ] A second after the second round is called over 15 of item 5947 lie on the floor, and 20 after
      the third; walking over one and picking it up puts it in the bag
- [ ] Move `dodge-meteor.csx` out of `instances/` and run `$Event DodgeMeteor`: no question appears
      and the world server logs no error
- [ ] Not verifiable yet: what a character still standing at the end receives and when the raid ends
      for them (here after four rounds, with "successfully completed" and the same ten of item 5947),
      how few players call the raid off, and whether the reward grows with the time survived

### Land of Death

Run `$Event LandOfDeath` as a GM, or wait for 14:00 or 19:00 server time. It lasts an hour. Use a
level 55+ character in a family, standing next to the gatekeeper on map 98 (5,37), with a Saver
(item 1211) or two.

- [ ] Without a family, talking to the gatekeeper says "Only family members can enter the Land of Death."
- [ ] Before the event, or after the first Flying Fire Devil has gone, it says "You are not authorised to
      enter this place."
- [ ] Under level 55 it says "Your level is too low. You can only enter from level 55."
- [ ] Otherwise it asks "Would you like to move to the Land of Death?"; yes moves the character to
      (153,145) of a Land of Death only their family shares, with the clock counting down from the
      time left, and the land is full of its usual monsters
- [ ] A second member of the same family lands in the same copy; a member of another family lands in
      another one
- [ ] Monsters drop no gold, and anyone can pick up an item; "X has received an item" shows to everyone
- [ ] With 30 minutes left "The hunt for the Flying Fire Devil has begun." shows and the devil appears
      on the last player who came in and attacks them; experience and drops are tripled
- [ ] A minute later "The Flying Fire Devil has vanished." shows, the devil disappears and the rates
      go back to normal; it comes back every 4 minutes until the end
- [ ] Falling asks whether to use a Saver: yes spends one and revives on the spot at full HP; no,
      no Saver, or no answer within 30 seconds says "You will be returned to the entrance of the Land
      of Death." and puts the character back next to the gatekeeper with 1 HP
- [ ] With 5 minutes left "The Land of Death will be closed soon." shows
- [ ] At the end, everyone is back on map 98 about 10 seconds later and "You are now out of the Land of
      Death" shows
- [ ] The portal at (172,171) leads back to map 98 at any time
- [ ] However the character leaves, the clock disappears from the bottom left
- [ ] Once the last member of a family has left, their land closes; the next member to go in finds
      a fresh land, with the clock and the devil still on the event's time (entering during a hunt
      brings the devil out at once)
- [ ] The hunts, the rates and the closing warning come from `instances/land-of-death.csx`: changing
      a time there and restarting the world server changes it in game

### Arena of Talents

Run `$Event TalentArena` as a GM, or wait for 18:00; it stays open four hours. Six level-80
characters (levels within five of each other) stand in the Individual Arena (map 2006, marked as an
arena) next to Tei Ken, the left NPC on the steps. Learned skills are needed to hit anybody.

- [ ] Opening it shows "The Arena of Talents is opening now on channel 1." to every player on the
      channel, wherever they stand
- [ ] Tei Ken offers "Register for Arena of Talents"; before the event Tei Ken answers in a speech
      bubble "The Arena of Talents is open from 18:00-22:00.", outside the arena it says to register at
      the arena, and a character in a party reads "You cannot register if you are in a group."
- [ ] Ask Tei Ken to register again while registered: "Already registered." shows and the search goes on
- [ ] Registering writes "May participate in the Arena of Talents 5 more times." in the chat; the number goes down by one
      with each match entered (cancelling a search costs nothing) and is back to 5 the next day
- [ ] With no entry left, Tei Ken answers "You can only register 5 times a day."; using an Arena of Talents Ticket
      (`$CreateItem 5933`) says "The number of entries to the Arena of Talents has been increased by 1. (Remaining: 1)"
      and registering works again
- [ ] Register, then `$Kill` yourself in the arena and leave the revival question open until the match
      starts: you enter the ring on your feet with full HP and MP, and can fight when called
- [ ] While registered, use a raid seal: "You cannot create groups during registration." shows, no raid team opens and the
      seal stays. A raid leader without members is refused by Tei Ken, and so is a raid team of three by the Arena of Masters
- [ ] Registering opens the Arena of Talents window with "Search for registered team" and a 5:00
      clock; three characters within five levels become a team ("Found registered team")
- [ ] Cancel alone closes the window; Cancel with teammates asks whether to leave first, and the
      teammates are told who left and go back to searching
- [ ] Two full teams whose average levels lie within five are matched: both go through the "Team
      Arena" loading screen into their own copy of map 2015, on their team's bench
- [ ] A fighter who cast a buff (or wore a debuff) before the match comes in with no buff icon left;
      an item blessing such as a Guardian Angel's Blessing keeps its icon
- [ ] A team of three different classes carries the Strong Combination card for the whole match, a team of three of
      the same class the Weak Combination card, and any other team neither; the Arena of Masters does the same
- [ ] A fighter who disconnects or leaves the match is announced to their teammates only: "X has left the team arena."
- [ ] After the match a fighter buffed during it is back where they registered with no buff icon
      left, while a spectator keeps the buffs they had
- [ ] The HUD shows "Arena of Talents" with Zenas 0 vs 0 Erenia, both teams' fighters (own team on
      top) and "Zenas" or "Erenia" in the chat
- [ ] The clock starts at 1:00, "Another 1 minutes until the start of the battle. Good luck!" and
      "Choose the sequence of the fighting participants, otherwise it will be set randomly." show, and
      three green tiles marked I, II and III light up on each team's bench
- [ ] Standing on a tile turns it red and puts the fighter first, second or third in their own team's
      list; the other team's list keeps its question marks. Stepping off turns the tile green again and
      empties the place, and a teammate standing on a taken tile gets nothing
- [ ] The tiles of the other team give no place
- [ ] After a minute the tiles disappear, whoever stood on none gets one of the free places at random,
      and both teams' lists show in fighting order. The first fighter of each team is put in the ring, a
      countdown and "START!!" play, the clock shows 5:00 and the current fighters' names turn gold
- [ ] While registered, inviting somebody to a party says "You cannot create groups during
      registration.", and inviting somebody who is registered or fighting says "Player cannot join the
      party."; during a match an invitation says "Cannot form a party while in a battle."
- [ ] Before the countdown ends, and from the bench at any time, nobody can be hit; once it ends
      the two ring fighters hit each other and the HP bars in the HUD follow
- [ ] A fighter whose HP reaches zero: "X has defeated Y." shows, they stand up with full HP on
      their bench, their heart turns grey, the score goes up and the next fighter of their team
      comes in; a fighter who disconnects loses the round the same way
- [ ] A round that runs out sends both fighters out with no point to either team
- [ ] A fighter's normal chat line shows only to their own team, those waiting on the bench included;
      the other team and the spectators see nothing. A spectator's line shows to everybody
- [ ] Every fighter gets a small window at the bottom left with two call buttons (II, III) and a
      camera button; only the fighter in the ring has the call buttons lit, and the window is gone
      after the match
- [ ] The fighter in the ring double-clicks a teammate's call button: the caller flashes,
      their team's coins in the HUD lose one (grey), and the teammate is told for three seconds that they
      will be called, then stands next to the caller for 30 seconds. While called they can hit
      the opponent and be hit; afterwards, or once they fall, they go back to the bench
- [ ] A team gets five calls a match; a teammate who has fallen, is already called, or a
      fighter on the bench pressing the button calls nobody
- [ ] With a match running, Tei Ken's "Enter as Spectator (Normal)" takes a player to the stands
      above the ring, with the score, both teams' fighters, the round clock still counting and a
      camera button at the bottom left; double-clicking it shows the fighter in the ring
- [ ] "Enter as Spectator (Selection)" opens "Take part as spectator"; a name nobody is fighting
      under says "The opponent is not currently in combat.", a fighter's name goes to that match
- [ ] With no match running, "Enter as Spectator (Normal)" says there is no battle at the moment;
      a player waiting for a match is told they cannot watch while registered
- [ ] When a fighter falls the spectator's camera moves to the next one, and at the end of the
      match the spectator sees the result window from Zenas' side, then is back beside Tei Ken with the arena
      windows closed
- [ ] When a team has nobody left the result window shows WIN/LOSE with won rounds and lives;
      winners get 1 Gold Medal and 200 reputation, losers 3 Silver Medals and 20, each with a chat line
- [ ] Afterwards, right-clicking a fighter's HP bar at the top of the screen shows the match under
      "Highscore: Arena of Talents" (one more won or lost); a draw changes neither, and a fighter
      who left the match map or disconnected during the match counts one more surrendered
- [ ] As a GM fighting in the Arena of Talents on channel 2, use `$ChangeChannel 1` before your
      fighter is knocked out. On channel 1, check that the surrender count went up by one
- [ ] Disconnect during a match, come back at once and register again: the second match plays out normally
      when the first one ends meanwhile
- [ ] Ten seconds later (or after Close) everyone is back where they registered, the HUD is gone,
      and players can be hit only where they could before
- [ ] The match runs from `instances/talent-arena.csx`: setting its preparation to 30 seconds and
      restarting the world server makes the first fighters wait 30 seconds, with the HUD clock to match
      and no line about the minutes left

### Arena of Masters

Run `$Event MasterArena` as a GM, or wait for 15:00 on a Saturday or Sunday; it stays open seven
hours. Six level-80 characters of the four classes stand in the Individual Arena (map 2006) next to
Victoria, the right NPC on the steps, in two parties of three. Learned skills are needed to hit
anybody.

- [ ] Opening it shows "The Arena of Masters is opening now on channel 1." to every player on the
      channel; a second `$Event MasterArena` while it is open shows nothing
- [ ] Using an Arena of Masters Ticket (made by Steve Stuff from a Gold Medal, or `$CreateItem
      5934`) takes it from the inventory and says "The number of entries for the Arena of Masters
      has been increased by 1."
- [ ] Victoria's "Register for Arena of Masters": before the event it says the Arena of Masters is
      over, outside the arena it says to register at the arena, without a party of three it asks
      for three members, with a member on another map it asks everyone to stay on the map, and
      with a member who has no entry it says one participant's entries are too low
- [ ] A full party registers together: every member gets the search window titled "Arena of
      Masters" with "Search for opposing team"; Cancel by any member closes it for all of them
      and tells the others
- [ ] Two registered parties are matched; each member loses one entry, and the match HUD reads
      "Arena of Masters"
- [ ] The match plays out as in the Arena of Talents; at the end the winners see "Points earned 1"
      and nobody gets medals
- [ ] "View Arena of Masters Rankings" opens "Record in the Arena of Masters" with the three
      characters with the most points of each class (online players included) and the time; a
      class with fewer than three scorers shows "?" in the rest
- [ ] A fighter's info window (right-click the HP bar) shows their master points

---

## Quests

### Script target steps

The opening story script marks places on the minimap ("target" steps). The client acknowledges
such a step as soon as it shows the marker, and the script used to stop there.

- [ ] Put a character on script 1 step 365 (the target after Rookie Training quest 1508) and
      enter the world: the quest window opens with Rookie Training, "Conversation with Mimi
      Mentor" (quest 1999)
- [ ] The minimap shows the marker the step points at

### Talk, pay, inspect and hand-in objectives

Quests of these types used to be accepted and then never advance. A new character with the
opening scene follows the main story script, which hands most of them out.

- [ ] **Talk to an NPC** (Dialog1) — Rookie Training quest 1503, "Go to Calvin Coach to
      improve your skills!": talk to Calvin Coach. "Quest complete" shows, the quest window
      marks it done and the story moves on to its next step
- [ ] Talking to any other NPC while 1503 is open changes nothing in the quest window
- [ ] **Pay an NPC** (TransmitGold) — Whirl of War quest 1659, "Accept Teodor Topp's offer!",
      asks for 10 000 gold. With less than that, talk to Teodor Topp: "not enough gold" shows
      in chat, the gold is untouched and the quest stays open
- [ ] With at least 10 000 gold, talk to him again: exactly 10 000 gold leaves the purse, the
      gold display updates and the quest completes
- [ ] Talk to him once more: no further gold is taken
- [ ] The other paid quests take the amount their text names, for example Glacerus the Ice
      Cold quest 5986, "Pay Serena 100000 Gold"

### Capture objectives

Capture is skill 209; weaken the monster to under half health and stay at or above its level.

- [ ] **Capture** — Rookie Training quest 1501, "Capture a Chicken using your skill!", comes
      right after hunting Baby Danders. Capture a Chicken: "capture successful" shows, the
      Chicken becomes a pet as usual, "Quest complete" shows and the quest window marks it done
- [ ] Before capturing the Chicken, capture some other monster: it becomes a pet and the quest
      window still reads 0/1
- [ ] The next quest, 1502, asks you to hunt with your NosMate, so the Chicken must still be
      in the pet window
- [ ] **Capture without getting the monster** — Suspicious Guard quest 1608, "Capture the
      animals Teodor Topp requires!", needs two each of Angry Hamster, Angry Wooly and Fox
      (the Fox is level 15, the other two level 21 and 22). Capture a Fox: "Capture
      successful! (Quest)" shows, the monster disappears, no pet is added and the quest
      window reads 1/2 on that line
- [ ] Capture a third Fox once that line reads 2/2: this one becomes a pet
- [ ] Capturing the last animal the quest needs completes it

### Collectable map objects

Gathering objects in the NPC data (race Object, subtype 7 or 8), such as the Ice Flowers on Mount
Krem. Stand next to one before each check.

- [ ] Click the Ice Flower: a five second bar runs over the character
- [ ] Let the bar finish: the flower's item lands in the inventory, "received" shows in chat
      and the flower disappears for everyone on the map
- [ ] Walk away or get hit during the bar: it stops and no item is given
- [ ] Click where the flower stood before it is back: nothing happens
- [ ] Wait out the respawn time from the NPC data: the flower reappears in the same spot and
      can be collected again
- [ ] Change map and come back while the flower is gone: it is still absent until it respawns
- [ ] With a full main inventory, finish the bar: "not enough space" shows and the flower stays
- [ ] NosVille, the Score Board at (90, 45): double-clicking it opens its dialog, no bar runs
      and the board stays on the map
- [ ] A Tombstone, a Wanted List or a Tree Stump: clicking it runs no gathering bar and the
      object stays on the map
- [ ] **Collect a map object** (CollectMapEntity) — with a quest of that type open that names
      the flower, each collect advances the quest window and the last one completes the quest;
      opening the flower without finishing the bar does not count

### Reward chat lines

- [ ] Complete Rookie Training quest 1508 or another quest that pays gold and items: as each
      reward lands the chat shows "Quest reward [2500 Gold]", then one "Quest reward [item x
      amount]" line per item, all in yellow, before the reward window opens
- [ ] The gold reward adds no separate "gold updated" line
- [ ] Complete a hunt quest that pays experience and reputation: "Quest reward [Experience
      points]" and "Quest reward [Reputation 30]" show
- [ ] Complete a story quest that raises the level: "Quest Reward [Level Up]" shows

### SP4 card quest line (2100-2134)

Give a level 65+ character quest 2101 (`2100` is the soulstone's start talk), with another main quest in slot 0.

- [ ] Finish 2101 while slot 0 has been freed: 2102 opens in slot 0, not in 2101's slot
- [ ] Hunting quest 2108: each kill says "Hunting 446 n/40" and updates the window; the 40th kill
      says "40/40", then "Quest complete", and the window marks the quest done once
- [ ] Quest 2104 at the soulstone with item 1340: the item leaves the bag, the chat says the
      soulstone was talked to, then "Quest complete"
- [ ] Quest 2123: talking to the NPC takes 750 000 gold, says the NPC was talked to and completes the
      quest; its window line shows no amount before or after
- [ ] Time-space quests 2105, 2112, 2119, 2133 read 0/1 in the window, and clearing the time-space
      says "1/1" before "Quest complete"
- [ ] Claiming a quest from its window sends the reward window, then the window without it, then
      the next quest; the window is not sent twice
- [ ] Claiming 2134 puts the fourth specialist card of the character's class (Berserker 910 for a
      swordsman, Wild Keeper 912 for an archer, Dark Gunner 914 for a mage) in the specialist bag
      with the "received a specialist card" line
- [ ] Claiming 2095, the last Guardian of Light quest, gives the third card the same way: Crusader 909,
      Destroyer 911 or Blue Magician 913

### Collect quest drops

Collect quests name a monster, the item it drops and a chance per 1 000. Put a character on
Chicken Farm Path with quest 1600 open (item 1152 from monster 2, chance 250) and a monster 2
next to them.

- [ ] Kill monster 2 often enough: item 1152 falls where it died
- [ ] Another player cannot pick that item up; the quest holder can: the chat says "collected: 1/1",
      the quest window moves to 1/1 and nothing reaches the bag
- [ ] Once the quest is done, monster 2 no longer drops it
- [ ] A player without the quest never sees item 1152 drop
- [ ] Quest 1532 asks for items monsters 27 and 33 already drop for everyone: with the quest open
      every kill drops one, never two, and picking it up does not put it in the bag
- [ ] In a party, only one member holding quest 1532: another member's kill of monster 33 drops one Seedle
      Leaf marked "Quest Item", not a second ordinary one beside it
- [ ] With quest 1532 open, let a pet or partner kill monster 27 alone: a Dander Seed marked "Quest Item"
      falls, for its owner's quest or that of a party member on the map
- [ ] In quest 1532, two of the first item collected and none of the second: the first still falls,
      and picking up a third makes it vanish with no chat line and nothing in the bag
- [ ] Quest 1523 asks for item 2006 from monsters 36 and 37: one pickup moves both its lines
- [ ] **Collect in a time-space** (quest type 13) — the quest names a time-space instead of a
      monster. Open quest 1520 with its objective pointed at time-space 1 (`QuestObjective`
      FirstData 1, FourthData 1 000 so every kill drops) and run the time-space 1 stone on
      Chicken Farm Path: each kill drops Red Fruit (2099), picking it up says "collected from
      Time-Space Stone: 1/2" and moves the quest window, and the second one completes the quest
- [ ] The same monsters killed outside the time-space drop no Red Fruit
- [ ] Not verifiable yet: two events finishing the same quest at the same instant (an area skill
      killing the last two monsters together) giving the reward once; the client can't time two
      kills that closely, so a unit test covers it

### Main story chapters 17 and 18 (quests 3229–3252)

A level 70+ character on chapter 17 of the main story (`script 17`).

- [ ] Quest 3238 (go to map 46, 172,60): walking onto the spot shows "Quest complete", clears the
      map marker and empties the quest slot, then the next talk (step 900) opens; the client's
      `qt 1 3238` that follows does not skip that talk
- [ ] Quest 3248 (go to map 46, 170,169) behaves the same and the chapter moves on to step 140
- [ ] Quest 3241 (collect the object on map 112, 109,62): the map marker is cleared with "Quest
      complete"
- [ ] Quest 3250 (bring item 1257 to NPC 456): talking without the item says the items to deliver
      are insufficient and opens the NPC's dialog; with it the item leaves the bag, the chat says
      "Talked to" the NPC and the quest completes without a dialog
- [ ] Quest 6117 (bring item 2452 to Kerzena, NPC 2581): one click on her takes the item and hands out
      quest 6118, which asks to talk to her too; 6118 stays open and only a second click ends it
- [ ] With a full bag, claiming 3249's reward from the quest window still pays item 1257: it
      arrives as a parcel ("A new parcel has arrived") and the window lists it
- [ ] After step 1110 the quest NPC button points at NPC 300 in NosVille (level 70); its "Get
      quest" list offers chapter 18, which starts at step 10 with quest 3245

### Main story chapters 18 to 21 (quests 3253–3331)

A level 90 character on chapter 18 of the main story (`script 18`).

- [ ] Every story quest shows in the story slot of the quest window (slot 5), and the Rewards button
      of a finished one claims it; a side quest taken meanwhile (for example 6060) shows in slot 6
- [ ] Quest 3257 (hunt 5 of monster 470): each kill says "Hunting 470 n/5"; the fifth goes straight
      to "Quest complete" without a 4/5-style window refresh first
- [ ] Quest 3260 (time-space 70): the quest window shows 0/1; clearing the time-space says time-space
      72 is completed (1/1) before "Quest complete" and the window shows 1/1. Quest 3252 (time-space
      69) says "Time-Space Stone completed 1/1" instead
- [ ] Quest 6159 (win the Chicken King raid): the quest window shows 0/1, and 1/1 after the raid is won. "Quest complete"
      comes only when you then talk to Teodor Topp (NPC 328), the NPC who asked for the raid. Every quest that asks for a won raid ends this way
- [ ] Quest 3271 (collect 5 of item 1258 from monster 177): the drops show the quest marker;
      picking one up says "Collected 1258 n/5" and the item never appears in the bag
- [ ] Quest 3281 (item 1295 in time-space 71): picking it up says it was collected from the
      time-space and completes the quest, without the item in the bag
- [ ] Quest 3280 (pay 100 000 gold to NPC 328): the gold goes, the chat says "Talked to" the NPC, no
      gold chat line, and the quest window shows 0/0 before and after
- [ ] Quest 3315 (harvest object 941 seven times): some harvests fail with "Attempt failed"; each
      success says "Collected 1265 n/7", the window counts n/7 and item 1265 stays out of the bag
- [ ] Quest 3317 (produce item 1244 at NPC 3092): producing it says "Produced 1244 1/1", completes
      the quest, takes the materials and gives no item
- [ ] Chapter 19, 20 and 21 offers: after the last step of a chapter the quest NPC button points at
      NPC 455 (map 108), 463 (map 47) and 459 (map 107); their "Get quest" lists open dialogs 55, 56
      and 57

### Quests offered in NPC dialogs

Many NPC dialogs have a button that hands out a quest (`n_run 3006 <quest>`). Put a level 90
character next to NPC 2541 with dialog 9771, whose first page offers daily quest 7516.

- [ ] Talk to the NPC and press "Calm down!": the quest's start dialog shows and "Chill Out! (Daily)"
      appears in the quest window
- [ ] Press the button again while holding the quest: a yellow line says "Already completing same quest
      type." and no quest is added
- [ ] A dialog quest that follows another one (its quest.dat VNUM names the earlier quest) is not
      handed out until the earlier one is done
- [ ] A character below the quest's level gets the level-too-low message

### Daily quests

The quests whose title ends in "(Daily)" can be taken again from the next server day, which
starts at midnight on the clock the client shows. Use the "Quests offered in NPC dialogs" scene with daily quest 7516 already completed.

- [ ] Done yesterday, even ten minutes ago across midnight: pressing "Calm down!" hands the quest out again
- [ ] Done earlier today: "The quest can only be completed once per day." shows and no quest is added
- [ ] Stay logged in across midnight with the daily quest done: within a minute the dialog offers it again without a relog
- [ ] A story quest done before (for example the rookie training quests 100 to 113) is never handed
      out a second time

### Sound Flowers

Re-run the parser first: it gives both flowers their effect. A Wild Sound Flower (1086) is a rare
monster drop; to get one on the ground at will, `$CreateItem 1086` (or 1087) and drag it
out of the bag onto the ground.

- [ ] At level 20 or above, pick the flower up: the quest "Sound Flower Energy" appears in the
      quest window, the flower is gone from the ground (for another player nearby too) and
      nothing is added to the bag
- [ ] The Sound Flower (1087) does the same
- [ ] Below level 20: "level too low" shows and the flower stays on the ground. This is assumed;
      nothing shows what the game does here
- [ ] Pick up a second flower while the quest is held: no quest is added and the flower stays on
      the ground, without a message
- [ ] A flower still in a bag (from `$CreateItem`, never dropped) starts the quest when used and
      is used up; below level 20 it stays in the bag
- [ ] With the quest held, kill monsters of any kind: the quest window counts 1/5, 2/5, ... and
      no "Hunting" line names the monster
- [ ] The fifth kill completes it: "Quest complete", the quest leaves the window and one card shows
      in the buff bar, either Sound Flower's Blessing for 10 minutes or Sound Flower's Fever for 1
      minute. Repeat a few times to see both
- [ ] After completing it, pick up another flower: the quest is handed out again
- [ ] Give the quest up, then pick up another flower: the quest is handed out again

### Story chapters from "Get Quest"

After the tutorial, each story chapter is handed out by an NPC's "Get Quest" list rather than
starting on its own. Put a level 60 character on the last step of chapter 11 next to Sandra Brake
(NPC 394, dialog 51).

- [ ] "Get Quest" opens her list of chapters 56, 57, 60 and 65, with "Level 56" highlighted
- [ ] Picking "Level 56" asks "You cannot abandon the main quest once started. Start anyway?" and
      nothing starts yet
- [ ] Answering No closes the question and nothing starts
- [ ] Answering Yes starts the chapter with her greeting dialogue
- [ ] Put the character back on an earlier step of chapter 11, pick "Level 56" and answer Yes:
      "Already completing a main quest." shows and the character stays on its step
- [ ] Still on chapter 11, picking "Level 57" asks nothing and shows "You must first complete the previous
      quest."
- [ ] Partway through the "Level 56" chapter, picking "Level 57" asks the question, and Yes shows
      "Already completing a main quest." and starts nothing
- [ ] At level 50, picking "Level 56" asks nothing and the chat shows "Your level is too low to
      continue."
- [ ] Once "Level 56" is taken, picking it again shows "Already completing a main quest." without asking
- [ ] Finishing a chapter's last step does not start the next chapter until it is taken from its NPC

### The next chapter's NPC

Ending a chapter whose next one an NPC hands out sends `qnpc` with that NPC, its map and the
chapter's level. Put a level 20 character in Nosville (map 1) on script 1 step 2145 (`target 59 86
1`, the last step of the opening story) and enter the world.

- [ ] Once the target shows, "Click the button at the bottom to search for new quests!" crosses
      the screen and appears once in the chat, and the new-quest button (a scroll) shows at the
      bottom right, left of the Shop button
- [ ] Clicking the button writes in the chat that the quest is received at level 19 from NPC 331
      (the one standing at 59, 86) in Nosville
- [ ] Take chapter 2 ("Level 19") from that NPC's "Get Quest" list and answer Yes to the question:
      the chapter starts, and the button no longer names an NPC
- [ ] On master nothing appears at the bottom once the last step is acknowledged
- [ ] Not verifiable yet: whether the button should come back after relogging or changing map before
      the chapter is taken. The traces only show `qnpc` when a chapter ends and when the next is
      taken, and NosCore sends it only then

### Tutorial teleport questions

Three run steps of the opening story (`run 200`, `run 201` and `run 202`) ask whether to teleport to
map 1 (Nosville), map 2 or map 3. Put a character on script 1 step 474 (the `run 200` after
Rookie Training quest 1512) outside Nosville, for example on map 2, and enter the world.

- [ ] A window asks "Teleport now?" with Yes and No
- [ ] Answering Yes takes the character to Nosville at 81, 33, and the story carries on with the
      next step
- [ ] Back on step 474, answering No leaves the character where they stand; the story still carries on
- [ ] Script 1 step 1030 (also `run 200`) asks the same; the steps with `run 201` and `run 202`
      take the character to map 2 at 72, 15 and to map 3 at 173, 186
- [ ] Leave the question open, enter a time-space or a raid, then answer Yes: the chat shows "That cannot be used
      here." and the character stays. Leaving asks "Teleport now?" again, and Yes teleports
- [ ] Reach a run step while dead: no question. Reviving opens it, without logging in again, and Yes teleports
- [ ] Two run steps in the same login each teleport, for example step 474 and the Miniland step 544
- [ ] Not verifiable yet: `run 203` and `run 204`. No trace shows where they lead, so NosCore asks
      nothing on them

### Replaying an act's scene

The Story tab of the Character Info window has an "Act.N" button for each act the player has
reached; the server reports act 1 to everyone for now, so only "Act.1" shows.

- [ ] Open Character Info, Story tab: there is one button, "Act.1"
- [ ] Press "Act.1": the act 1 opening scene plays, the one a new character sees on first entering
      the world
- [ ] Not verifiable yet: "Act.2" to "Act.5". The client shows them only once the server reports a
      later act, and nothing reports one yet

### Quests the client knows are done

The client only hides a finished quest's offer, and only shows a hand-in button that needs a
finished quest, once the server has told it which quests are done. Put a level 90 character with
quest 6818 done and quest 6819 open next to the fishing NPC (dialog 467), and open "Fishing Side
Quest".

- [ ] The list shows "Catch the Biggest Fish" with the hand-in tick, not the blue offer mark
- [ ] Pressing it completes 6819: "Quest complete", and it leaves the quest window
- [ ] After a relog the list still treats 6818 and 6819 as done
- [ ] A daily quest done the day before is offered again after a relog

### Time-space and raid wins

Give a character quest 1509 (win time-space 1) and walk into time-space 1's stone.

- [ ] Finishing the time-space with a success completes 1509 with "Quest complete" and its reward
- [ ] Leaving or failing the time-space keeps 1509 open
- [ ] With quest 6160 open, winning the Mother Cuby raid completes it for every member still in the raid
- [ ] With daily quest 7500 ("Defeat 5 enemies in the Time-Space") open, every monster killed inside a
  time-space moves its counter (x/5) and the fifth completes it; kills on an ordinary map do not count
- [ ] With Act 4 daily quest 7525 ("Punishing Evil", defeat 5 enemies in Glacernon) open on an angel, each demon
  player defeated in Glacernon moves its counter (x/5) next to "X has defeated Y."; a kill between two angels
  does not count

### Quest window

A level 80 character has quests 2100 and 2101 done, and both 2102 (main line 2100) and 5006 (secondary) open.

- [ ] After entering the game the quest window lists both "Attack on the Harbour" and "Dark Revenger"
- [ ] Progress on one quest updates its own row and leaves the other one alone
- [ ] With 2102 open, Harbour Guard Tom still hands out "Level 80 - Attack on the Harbour" (a main quest no
  longer blocks other quests; only five open main or five open secondary quests do)
- [ ] Give up "Attack on the Harbour" (5006) from the quest window: "Quest cancelled." shows in the
  centre of the screen and the window and the quest panel list only "Dark Revenger" (2102)

### Main story steps wait for the client

A new character on chapter 3 of the main story ("Suspicious Guard", quests 1597–1610, Captain Lance on
Sunny Meadows). Watch the packet log.

- [ ] Finishing 1599's objective sends "Quest complete" and the quest window, and no `script` yet; the
      client's own `script 0 3 510` is answered with `script 3 520`, and the chain carries on to 530,
      where the client accepts 1600 itself (`script 4 1600 3 530`)
- [ ] A quest whose reward waits in the quest window ("Mission complete. Click on Rewards"): the Rewards
      button (`qt 4 5`) pays it (`qr …`, `lev`, the quest window) without a `script`; the client's
      `script 0 3 545` that follows is answered with `script 3 550`
- [ ] Logging out between a quest completing and the next step, then back in: the story resumes on the
      quest's step and moves on when the client confirms it, without the quest being handed out or paid
      twice
- [ ] Quest 3238 (go to map 46, 172,60): reaching the spot completes it, and the talk at step 900 opens
      only after the client's `script 0 17 880`, not skipped

### Raid collect quests

A level 80 character has quest 2001 ("Give Pyjama a pillow!": 50 Chicken Feathers from Angry Chickens) open,
with an Angry Chicken (vnum 340) nearby.

- [ ] The quest window reads 0/50 after entering the game
- [ ] About one kill in ten drops a Chicken Feathers on the ground; picking it up removes it from the ground,
  the quest window reads 1/50 and the bag does not hold a feather
- [ ] After 50 feathers no more drop and the quest is ready to hand in to the Pyjama Fairy
- [ ] The count survives a relog
- [ ] Each pickup also says "Chicken Feathers collected: n/50" in red in the chat
- [ ] Quests 6783, 7698 and 7700 (level 88 and up, ordinary items on the open map): an item that fell for the quest
  counts when picked up, for everyone in the party on that map who collects it, and does not go into the bag

### Quest progress shared in a party

Two characters in a party on map 2110 (Angry Chicken 340, Small Red Jelly 280). The member has
quest 2001 open and does not attack; the other character does the killing and picking up.

- [ ] The other character kills an Angry Chicken the member never hit: a Chicken Feathers can
      fall even when only the member collects it
- [ ] The other character picks that feather up: the member's chat says "Chicken Feathers
      collected: n/50" and their quest window moves by one, and the feather reaches nobody's bag
- [ ] Both characters have quest 2001 open: about one kill in five drops a feather, now and then
      two, and picking one up moves both quest windows
- [ ] The member's counter is already full: a feather the other picks up leaves it at 50/50
- [ ] The member hands quest 2001 in: the other's pickups no longer touch the member
- [ ] The member walks to another map: the other's kills and pickups no longer count for them
- [ ] A hunt quest: the member has one for a monster the other kills; the member's quest window
      and "Hunting" chat line move although the member did not hit it
- [ ] Two quests on the same monster with different amounts (one asks 50, the other 20): both
      move on the same kill
- [ ] The same goes for collect quests such as 1600: whoever picks the item up, it counts for every
      member on the map with the quest open
- [ ] A member without the quest picks one up: it counts for the others and does not reach the bag

### Quests that only hand out their hand-in

A level 80 character with quests 5000-5005 done talks to Harbour Guard Tom (NPC 1062, dialog 100).

- [ ] Get Quest lists "Level 80 - Attack on the Harbour"; taking it shows "Quest complete!" and the quest
  window moves straight on to "Conversation with Hamid" (quest 5006), instead of a 0/0 quest that never ends
- [ ] The button is gone when the dialog is opened again, and talking to Hamid (NPC 1085) hands 5006 in

### Map objects with several items

- [ ] With quest 6709 open, harvest a weapon crate on Olorun Farm (object 3063) until each kind has come out:
  a Broken Orc Weapon counts for the quest and stays out of the bag, an Intact Orc Weapon goes to the bag and
  counts nothing. A harvest can give both, one, or "Attempt failed"
- [ ] With quest 6710 open (deliver 20 Broken Orc Weapons), the broken ones go to the bag

### Quests with nothing to do

- [ ] A level 90 character with quest 6707 open talks to its NPC (3087): "Quest complete!" shows and the
  next quest, 6708 (0/0), is ticked in the quest window at once. Its quest button asks "Do you want to
  collect your reward?" and Confirm pays both prizes
- [ ] A level 90 Swordsman with quest 4852 open talks to Doctor Dimensio (1654): "Quest complete!" shows and the
  opening talk of quest 4853 opens ("Dr Dimensio, I'm so sorry"), though that quest is already ticked in the quest window
- [ ] Finishing quest 6333 hands out 6336: 6334 and 6335, which have no goal and no reward, end by
  themselves on the way
- [ ] Quest 6166 ("Talk to Ragnar.") ends on talking to NPC 2603
- [ ] Quest 6866 stays open until the button naming it in its NPC's dialog is pressed

### Rewards

Put a level 26, job level 16 character with 1 000 gold on Chicken Farm Path with quest 1595 open
and an NPC of vnum 300 next to them. Its prizes: 15 000 gold, 37% of
the level 26 bar and 30% of the job level 16 bar.

- [ ] Talk to the NPC: "Quest complete" shows, then the Quest Clear window with a job
      experience, an experience and a gold icon, and "15000 Gold" under them
- [ ] The gold display goes up by 15 000 and both experience bars move
- [ ] A quest whose prize is items (for example 1575: 20 x item 1003) puts them in the bag and
      the window shows the item with its count
- [ ] A quest that pays through its script (`q_pay`) shows the same window when the script
      reaches that step, and nothing is paid twice
- [ ] With a full bag, a `q_pay` quest with an item prize says "not enough space" and stays open
- [ ] A level prize (17/18) raises a lower level and leaves a higher one alone
- [ ] A hunt quest whose prize is "gold worth N monsters" (for example 100: 5 of monster 25) pays
      between 6 and 12 gold per monster level for each of the N monsters, and the window shows that sum
- [ ] A hunt quest with an "experience as many as killed" prize (for example 31) moves the bar by
      the killed monsters' experience

---

## Login and sessions

Run the WebApi, the master, the login server and two world servers (two channels).

### Launcher login and channel change

- [ ] Log in through the launcher, pick channel 1 from the list: the character list loads
- [ ] Wait more than ten minutes on the channel list before picking a channel: a window says "Please log into the
      server again." and the client closes about ten seconds later
- [ ] "Select Server" on the character screen goes back to the server list, and a channel can be picked again
- [ ] With `ConnectedAccountLimit: 1` and one player on channel 1, log in with a User account: channel 1 is listed in
      red as "Full". Pick it: a window says "Sorry, this server is closed. Please choose a different one!", stays about
      ten seconds, then the client says the connection was lost
- [ ] With `EnforceNewAuth: true` in `login.yml`, sign in with a client started without a launcher: it says
      the version does not match instead of waiting for an answer
- [ ] Log out to the login screen and log in again through the launcher: it works, with a
      fresh code from the launcher
- [ ] In game, `$ChangeChannel 2`: the character arrives on the second channel of the list without
      a second login prompt, also when the login server was started before the channels
- [ ] On an account with MFA set, log in through the launcher: the launcher asks for the
      code, the game does not ask again, and changing channel does not ask either
- [ ] Not verifiable yet: that nobody else on the map stands still while one player changes channel, claims a parcel or
      opens the family ranking. The wait is only as long as the database takes, a few milliseconds on a healthy one, so
      the end-to-end scenarios check it instead

### Entering the game

- [ ] Enter the game: the notice board shows the lines of `NoticeBoard` in `world.yml`, with
      their spaces, and the chat shows no NosCore banner lines
- [ ] Empty `NoticeBoard`, restart the world server and enter again: no notice board line
      appears and nothing else is missing
- [ ] A second client already on the map sees the character appear once, without it
      disappearing first

### The hair picked for a new character

- [ ] Create a character with each of the two hairstyles and with the first and the last of the ten colours: all are
      created with the hair that was picked

### A character creation that fails

Needs a world server whose starter pack names an item that does not exist: copy
`configuration/`, change one `VNum` under `BasicEquipments: Adventurer` to an unused number
and start the world server with `--config <copy>`.

- [ ] Create a character: the client says "Creation failed. Please try again." and stays on
      the creation screen
- [ ] Log in again: the slot is still empty and the name can still be used

### Where a new character starts

A new character starts around the Act 1 default respawn point (`RespawnMapType` row 1, map 1 at
80, 116), within 3 cells either way.

- [ ] Create a character and enter the game: it stands in NosVille by the starting spot
- [ ] Its `MapId` is 1 and its `MapX` / `MapY` are within 77-83 / 113-119 in the `Character` table
- [ ] Change that row's `MapId`, `DefaultX` and `DefaultY` to another map and cell, restart the world
      server and create another character: it starts on that map, within 3 cells of the cell

### Timed bans

A ban is a row in `PenaltyLog` for the account (`Penalty` 1, `DateEnd` in the future). A game
master or moderator gives one with `$Ban <character> <days> [reason]`, where 0 days bans for good,
and lifts it with `$Unban <character>`.

- [ ] With the GM, `$Ban <second character> 1 cheating` while that character is in the world on any
      channel: its client is disconnected at once

- [ ] Log in with the account: the client shows its "banned" message instead of the server list
      and closes
- [ ] Set `DateEnd` to the past: the login works again, and the row is still there
- [ ] Ban again with 0 days, then `$Unban <second character>`: the login works again
- [ ] With a moderator account, `$Ban` or `$Mute` the GM, or the moderator's own character: a red
      line says it cannot punish that account, and nothing is written

### Experience blocks

`$BlockExp <character> <minutes> [reason]` stops the account's characters earning experience from
kills, and `$BlockFExp <character> <minutes> [reason]` stops them earning experience for their
family, and `$BlockRep <character> <minutes> [reason]` stops them earning reputation. Each is a
`PenaltyLog` row (`Penalty` 2, 3 and 4) that ends on its own; a block stops only what it names, so
reputation from kills is still given under `$BlockExp`. A channel reads an account's penalties at
most every ten seconds, so a row written by hand or by another channel takes up to that long to
count.

- [ ] With the GM, `$BlockExp <second character> 5`: the GM sees "<name> has been punished for 5
      minutes."
- [ ] With the second character, kill a monster: neither the level nor the job bar moves, and a
      partner out with it earns nothing either
- [ ] Wait the five minutes and kill another: both bars move again
- [ ] With the second character in a family at level 29, `$BlockFExp <second character> 5`, then
      kill monsters until it reaches level 30: the family's bar does not move and its history gets
      the level-up line but no experience line
- [ ] `$BlockExp Nobody 5`: the client's "unknown character" window, and nothing is written
- [ ] With the GM, `$BlockRep <second character> 5`. With the second character, kill a monster of
      level 3 or above on a normal map: the experience bars move but the reputation in the
      character window does not
- [ ] Under the same block, finish a quest that rewards reputation, open a time-space chest, win an
      Instant Combat or Ice Breaker round, and let the miniland's daily points come in: none of them
      raises the reputation
- [ ] Under the same block, kill a player with 50 000 reputation or more in PvP: that player still
      loses reputation, the second character gains none
- [ ] Wait the five minutes and kill another monster: the reputation rises again
- [ ] With a moderator account, `$BlockRep` the GM or the moderator's own character: a red line says
      it cannot punish that account, and nothing is written

### One session per account

- [ ] Log in on channel 1, then log the same account in from a second client and pick
      channel 2: the first client loses its connection and the second one plays
- [ ] Close the first client, wait for its character to leave, then log in again: it works
- [ ] Pick up an item and close the client right away (kill the process). Log back in
      immediately: the item is in the inventory

### MFA, authority and maintenance

- [ ] On an account with MFA, log in without the launcher: the game asks for the code before
      the character list, and nothing on the character screen (select, create, delete)
      works until a correct code is entered
- [ ] Enter three wrong codes: the client is disconnected after the third
- [ ] While that account plays, start a second client with its password: the first keeps playing until the second
      one gives a correct code
- [ ] Sign in as `admin` with the password the parser gave it, from the server's computer or its local network: it
      works. Not verifiable yet from one computer: the same sign-in from an internet address is refused
- [ ] Set an account's authority to Banned in the database and try to enter the world with
      it: a window says "Playing is not allowed." and the client closes about ten seconds later
- [ ] On a User account, `$SetMaintenance` and the other GM commands do nothing; on a GM
      account they work
- [ ] `$SetMaintenance 0 1` on a GM account (this channel only), then log a User account in
      with a second channel running: the list shows only the other channel, under the number it always has; a GM
      account sees both and gets in
- [ ] Set it while a User account is already looking at the list, then pick that channel: a window says the server is
      undergoing maintenance

### Scheduled maintenance

Two clients on the same channel: a GM account and a User account.

- [ ] On the GM, `$SetMaintenance 0 1 360`: nothing shows for the first minute
- [ ] One minute later (five minutes left) both clients show "The servers will be shut down in
      5 minute(s) for maintenance." as a shout across the screen, in the account's language
- [ ] Thirty seconds before the end, both clients show "The server will be disconnected in 30
      seconds.", then 25, 20, 15 and 10 seconds, five seconds apart
- [ ] Five seconds before the end, both show "Thank you for participating."
- [ ] At the end the User client is disconnected and cannot enter that channel again; the GM
      stays in the game
- [ ] `$SetMaintenance 0 0` on the GM: the User account can enter the channel again
- [ ] `$SetMaintenance 0 1 120`: the warning comes at once and says 2 minute(s)
- [ ] `$SetMaintenance 0 1 360`, then `$SetMaintenance 0 0` before the end: no countdown follows
      and nobody is disconnected
- [ ] With two channels, `$SetMaintenance 1 1 60` on one of them: players on both channels see
      the warning and the countdown and are disconnected at the same time

---

## Regression sweep

Quick pass after any combat or stat change:

- [ ] Log in, walk, attack a monster, take damage, die, respawn
- [ ] HP and MP bars track the real values through all of it
- [ ] Pick up an item, equip it, unequip it
- [ ] Change map, then change back
- [ ] Log out and back in — nothing that was learned, worn or spent has reverted

---

## Quests

### Item objectives

DATA columns read per type: Collect is monster, item, amount; Brings is item, NPC, amount;
Required is NPC, item, amount; Wear is NPC, item; Use, Needed and
Product read the item from the first column and Needed and Product the amount from the
second. Use, Wear, Collect, Brings and Required are checked against parsed rows; Needed and
Product are not yet, so check one row of each before testing them and record a mismatch as a
finding.

Quests to try: Use 5978 (Summoning Horn 2420), Wear 1546 (Kovolt Mask 206) and 5928 (Pumpkin
Hat 4169), Collect 1523, Brings 309 and 1598, Required 1518. For Needed and Product:

```sql
SELECT DISTINCT ON (q."QuestType") q."QuestId", q."QuestType", q."LevelMin",
       o."FirstData", o."SecondData", o."ThirdData", o."FourthData"
FROM "Quest" q JOIN "QuestObjective" o ON o."QuestId" = q."QuestId"
WHERE q."QuestType" IN (8, 16)
ORDER BY q."QuestType", q."LevelMin", q."QuestId";
```

Give yourself the quest through its script, or by walking the quest line that leads to it.

- [ ] **Collect (17)**: drop part of the item with `$CreateItem`, then pick it up: the quest
      window counter moves to what you carry, out of the amount in the third column. Pick up
      the rest: "Quest complete" appears and the items stay in the bag. Picking up another item
      leaves the counter alone
- [ ] **Needed (16)**: picking up fewer than asked leaves the quest open; picking up the last
      one completes it and nothing is taken
- [ ] **Brings (4)**: with the items in the bag the counter stays at 0 and the quest stays
      open. Talk to the NPC from the data: the items leave the bag, the counter fills and the
      quest completes. With one item short, talking to the NPC takes nothing. Talking to
      another NPC takes nothing
- [ ] **Required (14)**: same checks as Brings
- [ ] **Product (8)**: produce the item at an NPC or with a scroll: the counter rises by the
      amount made and the quest completes once it is reached. Items of that kind picked up or
      bought do not count
- [ ] **Use (21)**: using the listed item completes the quest; using any other item does not
- [ ] **Wear (15)**: with the Kovolt Mask on, clicking a Mumbling Miner completes 1541 and 1546,
      also when the mask was on before the quest came. Putting the mask on alone does not, nor does
      clicking the miner with the mask in the bag
- [ ] For a quest with a `q_pay` step, the reward is only given once the objectives above are
      met, and for Brings and Required only after the hand-in
- [ ] With a story quest and two ordinary quests open, the story quest is at the top of the quest
      window; relog and it is still at the top
- [ ] With quest 1608 (hamsters, woolies and foxes) and no fox captured yet, capture one: the count goes up on
      the "Capture Fox" line of the quest window, as the chat line says
- [ ] Relog halfway through a Collect or Product quest: the counter comes back where it was
- [ ] Give up a later quest of a chain: with Pyjama card quest 2000 done and 2001 held, give 2001 up in
      the quest window, then touch the Mysterious Soulstone in map 4 and read the talk inside to its end.
      2001 is back in the quest window. With the whole chain done, the talk hands out nothing
- [ ] Give up a quest that follows an answer: after Gambling Debts (2) (6145), answer Ragnar and give up the
      quest he hands out, then ask him for Barni's Soul again: Gambling Debts (2) opens its talk once more and
      either answer can be picked. Give up a later quest of that line instead and he hands that one out.
- [ ] With High Scores quest 900 done and 930 held, give 930 up and press "Level 1 - 10 Score Quest" again:
      930 is back in the quest window. With the whole line done, the button says the quest is already done.
- [ ] Log in again in the middle of Ragnar's line, give his quest up and take it again: it comes back among
      the side quests, not among the main ones.
- [ ] **Collect from a map object (20)**: harvest what the quest names (quest 3218); each one counts and
      the last one completes the quest
- [ ] **Inspect (24), several objects**: hold The Stolen Trade Goods quest 5064 in Keru's Camp: its four lines
      read 0/1. Inspect the First Trade Goods: that line alone turns to 1/1, also after logging in again
- [ ] **Inspect (24) and Dialog2**: Lost Trade Goods quest 5044 completes on inspecting the Abandoned
      Amakur Merchant Chest in the Port Surroundings, then 5045 on Harbour Guard Tom's report button. The
      same button at another NPC does nothing, and opening Tom without pressing it leaves 5045 open.
      Quest 5064 names four chests and stays open until all four are inspected
- [ ] With the Celestial Spire quest 7648 done, talk to Litatiz in Olorun Village and choose "The Convention
      (Main Quest Act 7.2)": quest 6741 is in the quest window. Without 7648 the quest is refused
- [ ] Do the first quest of a line a talk's button hands out, give the next one up and press the button again:
      the quest given up is back. With the whole line done, the button hands out nothing
- [ ] Create a martial artist and enter the game: the quest window holds "Mastering Martial Arts" and the story
      starts at the Glacernon chapter, not at the beginner tutorial. Any other new character starts at the tutorial
- [ ] **Special collect (2)**: hold quest 2014 "Collect Lilies!" and kill monsters within nine levels of yours:
      about three in ten drop a Lily of Purity marked "Quest Item". Picking one up raises the counter by one
      and nothing goes in the bag. A monster far below your level drops none
- [ ] At level 90 or more, finish quest 4555 at the end of the Western Mine: "Advancing to the Mine" (4556) follows with
      five Mullan Soldiers to hunt, and no "Your level is too high to continue." is shown

## Miniland minigames

- [ ] With 0 production points and some durability, open a minigame (e.g. Basic Quarry) and press
      Start Game: "You cannot be rewarded because you don't have enough production points. Start
      game anyway?" appears
- [ ] Confirm: the minigame that was opened starts; Cancel: nothing happens
- [ ] Basic, good and great production objects need level 30, 40 and 50 and 5 001, 25 001 and 85 001
      reputation. Below that the object can still be placed and opened, but Start Game answers with a red
      chat line naming the level or the reputation needed, and no game starts
- [ ] A visitor standing next to a placed minigame in someone else's miniland sees the blue arrow;
      clicking it and Open opens the minigame window, as it does for the owner
- [ ] Play a game to the end: the reward level matches the score, and choosing a reward gives one
      item; a second choice for the same game gives nothing
- [ ] Quit a game within its first ten seconds with a score: no reward level is offered
- [ ] With a second player watching in the miniland: they see the player take the busy pose when
      the game starts, and stand normally again after Stop or after the reward level is shown
- [ ] Management window: restoring durability takes 100 gold per point; a restore past the
      object's maximum durability, or costing more gold than you hold, changes nothing
- [ ] Yield opens the gifts window with each level's box count; opening a box batch there gives
      the items, the chat line names each item with its real amount, and that level's count
      drops to 0
- [ ] With 200 level-1 boxes on the object (set its Level1BoxAmount), opening that batch gives
      every item drawn: the totals in the gifts window and the chat lines add up past 255
- [ ] A visitor can play and earn rewards but cannot open the management or gifts window of the
      owner's object
- [ ] Choosing a reward takes durability from the object: 10, 15, 20, 25 or 30 for reward
      levels 1 to 5 of a Basic object, the Typewriter and the Memory Table, 5, 5, 5, 7 or 10 for a Good
      object and 7, 7, 7, 10 or 15 for a Great one (check the Durability window before and after). A reward refused for lack of
      production points takes none. At 0 durability, Start Game says the object needs repairing
- [ ] A chosen reward appears in its inventory slot at once, with the "received" chat line, without
      relogging. With that pocket full, the reward arrives in the parcel box instead. Items from
      an opened box batch behave the same way
- [ ] With the bag and the parcel box both full (20 parcels), opening a box batch and choosing a reward
      each say once that there is no space: the box count stays, no points or durability are taken, and both
      work after making room
- [ ] With 255 boxes of one level, the most an object keeps, its window says "Yield extraction is required"

## Miniland points

Use a character that has never logged in before, or one whose points were spent yesterday.

- [ ] After logging in, the minigame window shows 2000 production points
- [ ] Each reward chosen after a minigame takes 100 points from the player who chose it, in
      their own miniland or as a visitor
- [ ] With fewer than 100 points, starting a game asks whether to play without production
      points, and choosing a reward afterwards gives nothing and leaves the points unchanged
- [ ] Wearing armour whose shell has "Reduced production point consumption: 20%", each reward
      takes 80 points instead of 100, and 80 points are enough to start a game without the
      "no production points" question
- [ ] Wearing armour whose shell has "Receive 50% more minigame rewards", a reward of 2 gives 3 and a reward of 1
      still gives 1; the box a visitor earns for the owner is unchanged
- [ ] Spend some points, wait past midnight while still logged in: within a minute the
      points are back to 2000 and the daily visit count is 0
- [ ] Spend some points, log out and back in the same day: the points are unchanged; log in
      after midnight: they are back to 2000
- [ ] Visits to the miniland do not change its points
- [ ] Have a second player visit the miniland a few times, then wait past midnight while the
      owner is logged in: within a minute the owner gets 2 reputation per visit of the day, with
      the "reputation increased" chat line, and the day's visit count goes back to 0. An owner who
      was offline at midnight gets the same reputation, silently, at their next login

## Not verifiable yet

Recorded so nobody spends time hunting for them:

- **The story chapter in the character list** (`clist`) — the character screen draws the level, champion
  level and name only, so the act and part sent with them show in the tests and a packet log.
- **Upgrading or rerolling a ring, necklace or fairy as gear** — the client never puts one into the Item
  Upgrade window, so the server's refusal of such an `up_gr` only shows in the unit tests.
- **Blacklisting or unfriending someone who is not there** — the client only offers Blacklist
  on a visible character and Delete on a listed friend, so a `blins` for an offline character
  or an `fdel` for someone who is no friend only shows in the unit tests and a packet log.
- **Upgrading during a trade** — the client closes the upgrade window when a trade opens and does
  not let the player talk to an NPC while trading, so the server's refusal of an `up_gr` sent
  during a trade only shows in the unit tests.
- **A specialist skin in the card's info window** — no packet trace shows a card wearing a skin, so
  the card window (`slinfo`) and the item tooltip say nothing about it; whether the client expects
  them to is unknown.

- **A dead monster on arrival** — a monster waiting to respawn is no longer sent to a player
  who enters the map, but the client never drew one it received at 0 HP, so the screen is the
  same either way. The end-to-end scenario checks the packet.
- **Bleeding on a monster, by playing** — no skill of a low-level character inflicts a bleeding
  card, so the monster check was run with a database row that makes the adventurer's basic
  attack inflict Heavy Bleeding (card 42): a level 40 character's hit makes a Big Wild Pii Pod
  lose 160 every 2 seconds until 1 HP is left.
- **Poisons and regeneration on monsters, by playing** — no skill a player can learn inflicts
  one of the cards that take or give a share of HP on a timer (427, 431, 455, 1437), so the
  section above needs a database row that makes a skill inflict one (a skill BCard of type 25,
  subtype 11, 100 % chance, the card as second value). With card 455 on the adventurer's basic
  attack, a Big Wild Pii Pod (level 32, 1 210 HP, 382 MP) shows a red 96 over its head 4, 8 and
  12 seconds after one hit, and its bars lose 96 HP and 22 MP each time.
- **Resurrection Side Effects by playing** — nothing gives a character card 44 yet, so the
  check under "Debuffs that grow with the level" needs a `StaticBuff` row for the character
  (`CardId` 44, any `RemainingTime`) and a new login.
- **Sending rules while a private shop is open** — no code sets the shop flag yet, so the
  refusals that apply in a shop never fire; a character with an open private shop is treated
  like any other until it is wired.
- **A parcel that could not be stored** — the client cannot make the database refuse a write, so a
  reward or a returned item that would go to a full bag's parcel box while the database is down
  only shows in the unit tests and the world server log (`ParcelPostServiceTests`). When it
  happens, the log shows `PARCEL_NOT_STORED` with the item and its options, then, within a minute
  of the database answering again, `PARCEL_RECOVERED`, and the parcel box holds the item. A world
  server stopped in between loses the held parcel; the `PARCEL_NOT_STORED` line still names it.
- **Bank gold in a trade** — the trade window's bank field accepts no input, so the client never
  offers bank gold and the bank-cap check of a trade ("You cannot deposit any more.") cannot be
  reached. Once the field opens, offer bank gold that would push the other player's custody past
  the cap, from both sides of the trade: that player sees the message in their own language and no
  gold moves. Then check that the field counts in thousands like the bank window (offering 5 moves
  5 000 gold), that an offer above the custody is refused, and that spending the custody before
  both confirm makes the trade fail with nothing moved.
- **Both sides confirming a trade at the same moment** — two people cannot click within the same
  instant reliably; an automated test sends both confirmations concurrently and checks the trade
  settles once.
- **Casting range of skills with a range of 0** — the skill data does not say how far they
  reach, so they are not gated and there is nothing to observe.
- **NPC services sent without the NPC** — an unmodified client only sends a dialog choice, a
  purchase or a bank, NosBazaar or upgrade request from a window it was shown, so the refusals for a
  dialog that was never opened, a player named as the NPC or a request from another map cannot be
  produced from the client. The client also keeps the character still while a shop window is open,
  so buying or selling from a shop left behind cannot be produced either; the unit tests cover it.
- **BCard subtype names and additions** — data-only. Observable only once a skill or card
  using a given subtype is wired to behaviour.
- **The `st` percentage guard** — guards a zero maximum, which is not a state the game
  reaches. It cannot be triggered from the client by design.
- **A family changed from two channels at the same moment** — two channels saving the same
  family within the same instant cannot be produced by hand. Every family write is made by the
  master server one at a time; unit tests cover joining two families at once, a full family
  and a founder who already has a family.
- **A family name with a space** — the client's name prompt refuses a space itself ("Can not use
  Space in name") and sends nothing, so the server's refusal ("Contains an invalid character.
  Choose another name.") cannot be produced from an unmodified client; the unit tests cover it.
- **Monthly family rankings** — nothing records experience or reputation per month, so the
  two monthly tabs of the family ranking stay empty on purpose.
- **Reading the family history without permission** — the server sends nothing, but an
  unmodified client may grey the tab out first, in which case the refusal cannot be reached.
- **Family experience from content** — time-spaces, raids and Instant Combat grant none yet;
  only member level-ups and achievement rewards move the bar.
- **Warehouse packets sent with no warehouse open** — the server ignores a deposit, withdrawal
  or move until the player has opened that warehouse, and forgets it on a map change or when the
  character leaves the family whose warehouse was open. The client only sends them with the
  window open, so only a modified client could reach the refusal. The automated tests cover a
  deposit with nothing open, a deposit after closing the window, the family warehouse closed,
  and the windows closing on a map change; withdrawals and moves share the same check.
- **A shell or cellon result that cannot be stored** — the shell, the cellon and the gold are kept
  when the database refuses the new options. Only a failing database can show it.
- **Skipped delay bars** — the server ignores a bar's follow-up that arrives early or without
  the bar. The client always waits for its own bar, so only a modified client could send one.
- **Interface lock** — check that the setting survives a relog. The client handles moving
  and locking its windows.
- **HP display, buff display, quick get-up and mouse aim lock** — the client applies these
  itself; the server only stores them and sends them back on login, so the relog check is
  all there is to see.
- **Family commands on a non-English client** — each client language types its own word
  for the family commands (`%Invitationdefamille`, `%Familieneinladung`, `%Caccia` and so
  on). The cloud client is English only, so only the unit tests cover the other words.
- **Food and snacks in a miniland** — minilands are created after start-up and never get a
  life loop, so nothing that ticks per map (regeneration, digestion) runs there yet.
- **What shell options do** — the options are rolled, shown and kept on the equipment, but no
  combat, experience or gold formula reads them yet, so there is nothing to observe beyond the
  item window.
- **What a filled card holder contains** — the item window has no description of a holder yet,
  so its card is only visible once taken out.
- **Partner specialist agility and skills** — the card's agility is always sent as 0 and the
  partner keeps its own skills while transformed, since neither is stored or wired yet.
- **Inspect quests and the item they name** — inspecting completes the objective at once.
  The trade goods themselves come from the chest's own drop, which needs the map-object
  collection flow (`guri 400`) that is not wired yet.
- **Reputation target quests** (TargetReput) — no quest in the current client data uses this
  type, so there is nothing to implement or to check.
- **A passive monster summoned by a script** — no script in `instances/` summons a monster with
  `IsHostile: false`, so this is only reachable from a script written for it. Copy
  `timespace-sample.csx` and give one of the first room's monsters `IsHostile: false`
  (`new MonsterSpawn(58, new Spot(24, 31), IsHostile: false)`): that monster lets you walk up to it
  while the other two come for you, and fights back once you hit it.

## Mount activation

- [ ] Double-click a vehicle in the Mount inventory: the three-second bar appears,
      then the character mounts and moves at the vehicle's speed.
- [ ] Use the vehicle again while mounted: dismount, with normal walking speed restored.
- [ ] Repeat mounting and dismounting from Main inventory or an existing shortcut.
- [ ] Ride mounts from different years and check each shows its own look and speed, for example
      Magic Jaguar (5834), Turtlecopter (9149), Royal Rabbit Carriage (9443), Chi Tu (13752),
      12th Anniversary Speedy Alpaca (5807). The `cond` speed is the one in the mount's
      description.
- [ ] The limited jeeps (9090 to 9094) show the colour of their name and the limited Black
      Unicorn (9085) is a unicorn.
- [ ] A female character on the same mounts shows the female rider.
- [ ] Ride a mount whose description says "You receive the buff ...": Power Loader (1618,
      Stealth Field), 12th Anniversary Speedy Alpaca (5807, Shaggy Fur), Dasher (13468,
      Operation Christmas), Chi Tu (13752, Best Horse Ever). The buff's icon appears in the
      buff bar on mounting and goes on dismounting. A mount without such a line gives none.
- [ ] Relog and repeat: the vehicle remains usable and is not consumed.

Early or missing delay completion is covered by automated tests; a stock client
waits for its bar before sending the completion.

## Individual faction eggs

- [ ] Outside a family, use Angel's Egg (Individual), item 1624: a confirmation asks
      about changing protection and resetting points. Cancel: faction, points and egg stay.
- [ ] Confirm: protection changes to Angel and exactly one egg disappears. The faction
      display updates; in Glacernon, another character on the map sees the new faction.
- [ ] In Glacernon the faction bar at the top changes to the new side at once, and your pet carries
      the new side's emblem for the others. On map 134 with a raid open, the gate of the old side
      disappears and the new side's gate appears if its raid is open too.
- [ ] Use another Angel egg: the already-Angel message appears and the egg stays.
- [ ] Repeat with Demon's Egg (Individual), item 1625, from neutral and Angel protection;
      also switch from Demon to Angel. Contribution points reset only on a successful change.
- [ ] Relog after each successful change: the faction and remaining egg count persist.
- [ ] After a successful change, the player's info card shows 0 Act 4 kills, deaths and points.
- [ ] Join a family and try either individual egg: the client explains that the family egg
      is required, with no consumption or faction change.
- [ ] With the matching protection, try the faction ship's Corona crossing; the faction
      requirement accepts the character. Check the opposite faction's route remains refused.

## Family faction eggs

The head of a family with a second, offline member of another faction.

- [ ] A member who is not the head uses Angel's Egg (Family), item 1626: "Only the family head can
      change the Power of Protection." appears and the egg stays. Without a family the message
      says only the individual egg can be used.
- [ ] The head uses it: the same confirmation as the individual egg appears. Confirm: one egg
      disappears, "Changed into the Power of Protection which your family belongs to!" appears and
      the level badge shows the angel wings. Every online member of another faction, on any
      channel, gets the same message and faction, with their contribution points reset; a member
      already on that side gets no message and keeps their points.
- [ ] The offline member logs in on the family's side, with contribution points at 0.
- [ ] The head uses another Angel family egg: the already-Angel message appears and the egg stays.
      Repeat with Demon's Egg (Family), item 1627.
- [ ] A character of either faction joins a family with a faction and takes it with the same
      message; joining a family without one shows "You have lost the Power of Protection because
      you have joined a neutral family." and leaves the character neutral.
- [ ] Members of a family without a faction who already had one keep it on login.

## Act 4 faction war

Two characters, an angel and a demon (faction eggs 1624/1625), with `$Teleport` into Glacernon,
for example map 134. The war is stored every second, so a stopped or killed Act 4 server takes it up again.

- [ ] On a new database, entering any Glacernon map sends `fc` with both bars at 0% and the minutes left until
      the monthly reset
- [ ] In Glacernon each player sees the other with the angel or demon emblem; on a normal map
      neither shows one
- [ ] The angel attacks the demon in Glacernon and the hit lands; two angels cannot target each
      other, nor can a neutral character hit either side
- [ ] On a normal map the angel cannot hit the demon
- [ ] The angel kills the demon: every angel in Glacernon reads "<angel> has defeated a Demon Guardian."
      in green and every demon "<demon>'s power has been stolen by an Angel Guardian." in red. Neither
      side learns the enemy's name. The angel bar of the HUD moves to 1%
- [ ] The demon kills the angel: the same two lines with the sides swapped
- [ ] The demon loses no dignity for that death and is asked nothing. Two seconds later they get up with
      half their HP and MP, look like a seal to everyone, and read "The enemy stole your Power of
      Protection!"
- [ ] The seal can walk, but not attack, use items or take a portal, does not recover HP or MP, and
      neither players nor monsters can hit it
- [ ] As the seal, attack the enemy beside you: nothing happens, and the seal still walks on
- [ ] Fifteen seconds later the demon is back in the demon citadel (map 131) in their own look, still with
      half their HP and MP; an angel who falls goes to map 130
- [ ] Log out as a seal and back in: the character is in its citadel with 1 HP
- [ ] A fall to a monster in Glacernon still asks whether to continue for 10 Seeds of Power
- [ ] Right-click the angel: the info card shows one Act 4 kill and 100 contribution points; the demon's
      card shows one death and one point less. A victim more than ten levels away gives no points
- [ ] Two champions: a victim of the same champion level or lower gives 100 points, up to 5 levels higher
      150, up to 10 levels 200, up to 20 levels 250, and more than 20 levels apart nothing. A champion and
      a character without champion levels give each other nothing
- [ ] Each monster killed in Bitoren Tundra (map 134) gives 30 contribution points and in the Unknown Land
      (map 153) 75; monsters of the other Glacernon maps give none
- [ ] A fall in Glacernon to a monster costs dignity as anywhere else
- [ ] Entering Glacernon opens the faction HUD at the top of the screen with both bars; it
      stays open while moving between Glacernon maps
- [ ] Each monster an angel (or the angel's pet) kills on a Glacernon map adds a twentieth of a
      percent to the angel bar, so twenty kills move the HUD to 1%; a neutral character's kills
      move nothing, nor do kills inside a Glacernon raid

### Idle players

An angel on a Glacernon map, with the world clock moved forward (or an hour to spare).

- [ ] After 30, 50, 55 and 59 minutes without earning contribution points: "If you don't earn any contribution
      points within 30 (10, 5, 1) minutes, you will be kicked out of Glacernon."
- [ ] After 60 minutes: "You will be kicked out of Glacernon as you have not earned any contribution points for
      60 minutes.", and five seconds later the angel is in Port Alveus (map 145) on an ordinary channel
- [ ] Killing a monster in Bitoren Tundra gives a full hour again; so does coming out of a Glacernon raid

### Glacernon loot

Two characters on a Glacernon hunting map such as 132, both hitting the same monster.

- [ ] When the monster dies nothing falls to the ground: each of the two gets every drop in their
      bag with "You have received" in chat, and the same gold amount
- [ ] A character who missed every hit gets nothing
- [ ] With a full bag the drop arrives by parcel instead
- [ ] The same monster on a normal map still drops its items and gold on the ground

### Base camps

An angel with an Angel Base Flag (1446) and Base Flag Teleport Scrolls (2311), a demon with a
Demon Base Flag (1447), both in Glacernon.

- [ ] Outside Glacernon the flag says "Can only be used Glacernon." and stays in the bag
- [ ] The angel using the demon flag: "Only you can use your camp's flag."
- [ ] The angel uses the angel flag: the Angel Base Camp appears on the angel's cell, the flag
      is used up and everyone in Glacernon reads "A new Angel Base Camp has been built!"
- [ ] The angel cannot attack the camp; the demon can, and once it falls the angel's scroll says
      "There is no base camp present."
- [ ] A second angel flag asks "The base camp has already been built. Will you rebuild it after
      removing the previous one?"; Yes removes the old camp and builds the new one
- [ ] Before the camp has stood 30 minutes the scroll says "There is no base camp present.";
      afterwards it shows the five-second bar, uses up one scroll and puts the angel beside the camp

### Glacernon over a restart

Kill the Act 4 world server, start it again and log back in after each of these.

- [ ] A few kills on each side: both bars show what they showed before
- [ ] A base camp standing: it stands on the same cell with full HP, and its scroll works 30 minutes
      after the flag was used, not after the restart. A camp torn down before stays gone
- [ ] Lord Mukraju out: he is back in the same camp for a full five minutes, and killing him opens the raid
- [ ] A raid open: the same raid is open for a full hour. A family that was inside enters again;
      one that had already won reads "The portal has closed." and keeps its points

### Sealed Vessel

A character with a few Sealed Vessels (1945) in the Main bag.

- [ ] Double-clicking one in NosVille releases one sealed monster (Sealed Pink Jelly to Sealed
      Slade Golem, level 70) on the character's cell, and the stack drops by one
- [ ] The released monster does not come back once killed
- [ ] In Glacernon the vessel is refused with "That cannot be used here." and the stack is kept
- [ ] Wear an item with 90/21 or 90/41, or the title of item 9341 (101/21), and hit the released monster: the numbers grow by the card's
      first value. Hitting an ordinary monster of the same kind (a Pink Jelly) shows the usual numbers

### Phantom's Amulet

On map 67, whose corridors are guarded by Standing Goggloics (363).

- [ ] Wear the amulet (332, paid by quest 1726) and walk past every guard to the time-space stone at (57,47): none of them strikes
- [ ] Hit one while wearing it: it strikes back
- [ ] Take the amulet off beside a guard: it strikes at once

### Suction Funnel

A character with two Suction Funnels (1173) in the Main bag, on a map with Kenko Swordsmen (146).

- [ ] Select a Kenko Swordsman at full HP and use a funnel: "Can only be used if the target's HP
      is less than 20%." and both funnels are kept
- [ ] Hit the same Kenko until its bar is under a fifth and use a funnel: the Kenko collapses,
      a Kenko Bead (1174) is in the bag with "You received", one funnel is gone, and the kill
      gives its experience and counts for a hunt quest on Kenko Swordsmen
- [ ] The Kenko comes back after its usual respawn time
- [ ] Selecting a monster other than a Kenko soldier, or nothing, and using a funnel does nothing
      and keeps it
- [ ] With quest 1724 taken, bringing the bead to the quest NPC completes it

### Lord Mukraju and the Glacernon raids

A side needs 100 kills to fill its bar. Both characters need a family and level 60 or more.

- [ ] The angels' 100th kill: everyone in Glacernon reads "Lord Mukraju has appeared in the
      Angel Camp", the angel bar goes back to 0% and `fc` shows the angel side in mode 1 with
      300 seconds; Lord Mukraju (556) stands in the angel camp (map 132, 114/92)
- [ ] Kills made while Mukraju is out do not move the angel bar
- [ ] Left alone for five minutes, Mukraju disappears and the angel side is back in mode 0
- [ ] Killing Mukraju: `fc` shows the angel side in mode 3 with 3600 seconds and one raid flag
      set; on map 134 an angel sees a raid gate at 139/99, a demon does not
- [ ] An angel without a family pressing the gate reads "Only players who are members of a
      family can enter the raid dungeon."; one below level 60 is told the entry level
- [ ] With fewer than 500 contribution points the gate says there are not enough of them. With 500 or more it
      asks "Requires 500 contribution points. Do you want to enter?"; No changes nothing, Yes takes 500
- [ ] Entering puts the angel in the raid's first map with `dg <raid> 1 <seconds> 0`; a second
      family member arrives in the same run, a member of another family in a run of their own
- [ ] With one member inside, the member leaves at the same moment as another presses Yes at the gate, several
      times over: the second always gets in for their 500 points, into the same raid or a new one, and is never
      disconnected
- [ ] Half an hour after Mukraju died, a portal to the boss room opens on the first map; from
      then on "The enemies are getting reinforcements!" comes with six more guards every 90 s
- [ ] A portal stands on the raid's start cell from the moment the family enters; stepping on it
      and pressing up sends the player back to map 134
- [ ] Stand still for 20 seconds after answering Yes at the gate: the player stays in the raid, and only leaves by
      stepping off the portal and back onto it
- [ ] In Calvina and Berios, the boss room portal lands the player on a different cell from one
      raid to the next, and each wave of guards appears on cells scattered over the room
- [ ] A player who falls in the raid is asked whether to revive for 1000 contribution points. Yes takes them and
      stands the player up on the spot with full HP and MP; Yes without enough points, No, or no answer for
      30 seconds sends the player back beside the gate
- [ ] Killing the boss: "Congratulations! You defeated the boss!", gold, chicken, cellon and
      potions are thrown around the boss, and everyone inside gets 10000 reputation and the
      raid's box (882, 185, 942 or 999), then is sent back to map 134 at 139/100 30 seconds later
- [ ] In those 30 seconds the thrown gold and items can be picked up: each gold pile adds 20 000
- [ ] A player who is down when the boss falls stands up 20 seconds after their fall, in this raid and
      in one opened with a seal, and can still pick up loot
- [ ] The family cannot go back in until the next raid opens
- [ ] The family history (Family tab > Update) gains "Raid  Mastered family raid: [Shadow]" for
      Hatus ([Fire] Morcos, [Water] Calvinas, [Light] Berios), once per win however many members
      were inside
- [ ] The first Hatus win shows "Family <name> unlocked achievement: Defeat Lord Hatus" and the
      family bar grows by 5 000 ("[Daily] Defeat 1x Family Raid Boss") + 10 000 (the achievement),
      plus 1 000 when the boss fell within ten minutes of the family's first entry and 1 000 when
      no member fell inside; "Defeat 10 Family Raid Bosses in Glacernon" and "Defeat Lord Hatus
      10 Times" stand at 1
- [ ] After the hour the gate goes grey, players still inside are sent back, and the angel
      side is back in mode 0

- [ ] The raid box arrives with a rarity between -2 and 6; opened, it gives one of its listed items
      (Hatus 185: a shell, Magic Eraser, 5 Rainbow Pearls, Hatus' Dark Lance, Abyss Bow, Infernal
      Staff, Small Obsidian of Completion, Turik's Essence, the spell gun or the Shadowheart card),
      and a weapon or armour from it carries the box's rarity

## Act 4 channel and the ship to Glacernon

Start a second world as the Act 4 channel (`ACT4_CHANNEL=true WORLD_PORT=1338`) next to the
ordinary one. Use an angel with at least 50 000 gold in Port Alveus (map 145), beside Leika
Passage (48,41). Boarding opens at :05 and :35, closes at :25 and :55, and the ship sails at :00
and :30; `$Event Act4Ship` opens boarding at once.

- [ ] The login channel list shows only the ordinary channel
- [ ] Outside the boarding window, "Board Ship" > "Yes": "The ship hasn't returned yet."
- [ ] Boarding just before :25 or :55 puts the player aboard; just after, "The ship hasn't returned
      yet."
- [ ] A neutral character: "Only those who have the Power of Protection can enter Glacernon."
- [ ] Less than 50 000 gold: "You don't have enough gold" in chat, and the player stays ashore
- [ ] During boarding: the angel is put on the ship (map 149) with Leika Passage and Fabian Frost
      aboard; a demon boarding at the same time is on a deck of their own
- [ ] Leika Passage aboard > "Leave Ship": back in Port Alveus where the player boarded
- [ ] Four minutes before sailing, then one minute, 30 and 10 seconds: "The ship will leave in ..."
      in the middle of the screen; at departure "Okay, we're setting off! Raise the anchor!"
- [ ] Ten seconds later 50 000 gold are taken, the client shows the crossing and reconnects to
      the Act 4 channel in the angel citadel (map 130); a demon lands in map 131
- [ ] A passenger who spent their gold while waiting is put back in Port Alveus instead
- [ ] Sail across and return five times in a row: the client reconnects every time, and neither
      world logs the account as already connected
- [ ] A friend on the ordinary channel sees the passenger online throughout the crossing, never
      offline once they have landed
- [ ] On the Act 4 channel, the Leika Passage in the citadel > "Return to Port Alveus": the
      client reconnects to the ordinary channel in Port Alveus
- [ ] As a GM in the citadel on the Act 4 channel, use `$ChangeChannel 1`. The client says
      "Cannot be used in Glacernon." and stays connected to the Act 4 channel
- [ ] Log out in Glacernon and log in on the ordinary channel: the client moves straight to the
      Act 4 channel, on the map the character left
- [ ] Fall in Glacernon (map 134) and close the client before reviving, then log in on the
      ordinary channel: the client moves to the Act 4 channel and the character stands in its
      own citadel (130 for an angel, 131 for a demon) with 1 HP and 1 MP, not in NosVille
- [ ] Without an Act 4 channel running, the ship lands in the citadel on the same channel
- [ ] Without an Act 4 channel running, the citadel's Leika Passage > "Return to Port Alveus":
      the client reconnects to the same channel, and the faction bar at the bottom of the screen
      is gone in Port Alveus
- [ ] With one player in Glacernon and one in Port Alveus, a whisper from Glacernon ends with
      "<Channel: 51>" and one from Port Alveus ends with "<Channel: 1>"; neither is "is not playing"
- [ ] When the save before a channel move fails (for example a `BEFORE UPDATE` trigger on
      "Character" that raises for `MapId` 130), `$Teleport 130 10 36` from Port Alveus sends no
      `mz` and the player arrives in the citadel on the same channel, instead of reconnecting to
      the Act 4 channel and being sent straight back to Port Alveus
- [ ] In the citadel (map 130), Hemil Melius > Use Shop shows Price 150.0 and the Bell of Sweet Home at 600 gold (400 elsewhere);
      buying one takes 600 gold. A Dreadful, Unqualified or Useless dignity raises the shop to 160, 170 or 200

## Family Rainbow Battle and hardcore raid missions

Run the parser's quest import first so the Rainbow Battle quests (9004, 9005, 9042-9051) and
"[Daily/Hardcore] Complete a hardcore raid of your choice without suffering any losses" (9114)
get their objective. Two members of the same family, one on each team, take part in a Rainbow Battle.

- [ ] When the battle ends, "[Daily] Complete 10x Rainbow Battle" and "Complete 10x Rainbow Battle"
      each move by 2, one for each member
- [ ] "[Daily] Win 5x Rainbow Battle" and "Win 5x Rainbow Battle" move by 1, for the member on the
      winning team only; a draw moves neither
- [ ] A player who left the battle before its end counts for nothing
- [ ] Winning a raid opened with a hardcore seal with nobody of the team falling completes 9114 for the family; a second
      such win on the same day does not complete it again
- [ ] A hardcore raid won after a member fell, or an ordinary raid won without a fall, leaves 9114 untouched
- [ ] Felling a hardcore raid's boss within five minutes of first stepping into its room completes
      "[Daily/Hardcore] Complete a hardcore raid of your choice within 5 minutes of entering the boss room."
      (9113); a boss that takes longer, or an ordinary raid, leaves it untouched
- [ ] A winner above the Mother Cuby, Ginseng or Dark Castra raid's level range, with at least three
      winners inside it, receives "You have received: 1x Raid Certificate" and "[Daily] 10x Raid Helper"
      (9077) moves by 1; with only two winners in range, neither happens
- [ ] The same helper winning the same raid again that day gets no second certificate and no
      second mission step; another of the three raids still counts

## Fish log at login

- [ ] Log in and open the fish log (the Angler side job's encyclopedia of fish): it opens with no
      fish caught yet
- [ ] With a title shown and another title's effect on, log in again: the fish log still opens and
      the title above the character is unchanged

## Daily specialist points

- [ ] Spend some basic SP points, then log in after midnight: the SP bar under the portrait is full
      again, and the additional points are what they were
- [ ] Stay logged in across midnight: within a minute the SP bar fills up without relogging
- [ ] Spend points, relog the same day: the bar keeps what was left
- [ ] Fight while transformed: the SP bar moves every 5 seconds rather than every second, and once the
      fight ends it shows what the last seconds used

## Requests refused with a reason

- [ ] Without a family, type `%Notice hello`: a window says only players who joined a family can use it. `%Title`, `%Gender` and
      `:hello` do the same
- [ ] As a family member who is not the head, type `%Gender` with either gender: a window says you are not authorised
- [ ] Get a family invitation, have the inviter log out, then press Yes: a window says you can no longer accept
- [ ] Look into a player's private shop, have them close it, then buy: the window says the item has already been sold
- [ ] In a Rainbow Battle, attack a crystal your team already holds, then walk: the character moves on at once

## Group invitations

- [ ] In a party of three, invite a fourth player: the inviter reads "Your party is already full." and the fourth is asked nothing
- [ ] Invite someone and have them press Yes at once: both are in the party and the joiner reads "Joined a party."
- [ ] Leave the invitation open for five and a half minutes, then press Yes. Both players see the party form.
- [ ] Invite someone while alone, then join a party of two. Have one of the original members leave.
      When the player you invited presses Yes on the old invitation, they stay alone and the party still has two members.
- [ ] Invite someone while both of you are alone. Have them form a party with one other player before pressing Yes.
      You stay alone. After five seconds, send a fresh invitation and have them accept it. You take the third place.
- [ ] Repeat with the recipient leaving that party before answering. Only a fresh invitation forms a party.
- [ ] Start with A, B and C alone. A invites B, waits at least five seconds and invites C. C accepts first.
      B accepts the original question. All three see the party with A as leader.
- [ ] Repeat, but after C joins, A invites B again. B sees a second question over the first.
      Answer Yes on the newer question, then No on the older one. A sees B's refusal and B stays in the party.
- [ ] Repeat with No on the newer question and Yes on the older one. A sees B's refusal. Only A and C are in the party.
- [ ] Blacklist the other player before answering an invitation. Accepting it leaves both players alone.
- [ ] Leave another invitation open for several minutes, then press No. The inviter sees the refusal once.
- [ ] Invite the same player twice within 5 seconds: the second try shows the wait line with the seconds left

## Refusals read in the middle of the screen and in the chat

- [ ] Double-click a weapon of your own class onto a partner: "Your partner cannot use that equipment" shows in the middle
      of the screen and again in red in the chat; gear above the partner's level does the same
- [ ] Call the partner's specialist up again while it cools down: the seconds left show in both places too
- [ ] Learn a partner skill below full agility: the refusal opens a small window with an OK button; a learned skill does too
- [ ] With 5 Seeds of Power and the automatic revival on, let the pet fall: the chat says in yellow that 5 seeds were used.
      When a partner falls, the middle of the screen says it comes back in three minutes as well
- [ ] Buy from the NosBazaar with a full bag: a window with an OK button says there is not enough space, and the chat
      repeats it in yellow
- [ ] Sign up alone for Bushi King Defence or Dodge Meteor: "Not enough players registered" is also in the chat in red
- [ ] Produce with a full bag: the chat says so in yellow and the production window closes. (Missing materials are
      refused by the client itself.)
- [ ] Use a speaker, then a second one within a minute: the second is kept and the chat says in green how many seconds
      are left

## Attacks that reach further

- [ ] As a Ranger (archer specialist), use Hawk Eye, wait for the chat to say its side effect has started and attack a
      monster from far away: the character stops one cell earlier than without the card. When the card ends it walks up
      to the usual distance again

## Raid team lines

- [ ] Accept a raid invitation: the chat says in yellow whose team you joined; the leader alone reads that you joined
- [ ] A member leaves before or during the raid: only the leader reads it, in yellow
- [ ] The leader leaves: everyone left reads it in the middle of the screen and in red in the chat, followed by the name
      of the new leader in both places
- [ ] A member loses the connection: everyone left reads it in the middle of the screen
- [ ] While the team gathers, a mark plays over its leader and another over each member every five seconds; a player
      outside the team sees a different pair over them. Inside the raid only the leader keeps theirs

## Clicking a private shop

- [ ] Click another player's shop: a dialog opens first, and its "Use the shop!" shows the goods
