# NosCore

A NosTale server reimplementation. .NET 11, EF Core + Npgsql + NodaTime, Autofac,
Arch.Core ECS, Wolverine for messaging, source generators, `TreatWarningsAsErrors`.

---

## Code conventions

**Comments are the exception.** Write one only when the *why* cannot be inferred from names
and types, and keep it to a line or two. Do not restate what the code says, narrate how a
bug was found, or record where a value came from. Do not describe what changed — that is
the commit message's job.

**English only** — code, comments, commit messages, PR bodies, test names.

**No UTF-8 BOM on `.cs` files.** Some editors add one on save. Check before pushing:

```bash
for f in $(git diff --name-only origin/master...HEAD | grep '\.cs$'); do
  [ "$(head -c 3 "$f" | xxd -p)" = "efbbbf" ] && echo "BOM: $f"
done
```

**No `ConfigureAwait`.** Every host here is a generic-host console app, so there is no
synchronization context to come back to and `ConfigureAwait(false)` does nothing but add
noise to the line. Do not add it; the calls still in the tree are not a precedent.

**Keep semantic types.** Do not flatten a `bool` or an enum to a number because the wire
value happens to be `0` or `1`; the serializer handles the conversion.

**The serializer owns the wire format.** Never massage a value to fit it: no
`Replace(' ', '^')` before assigning a field, no manual padding, no hand-built separator. A
field that needs escaping says so on the packet property - `EscapeSpaces` for the one that
ends the line - so the fix belongs in `NosCore.Packets` and ships as a version bump. A
`Replace` here to make a packet come out right is a defect, including as a stopgap while
the package catches up.

**Ship only what is wired.** No placeholder enums, handlers or UI for behaviour that does
not exist yet. A data file listing a field is not a reason to expose it.

---

## Where things belong

NosCore is a main repo plus independently versioned NuGet packages, each in its own repo
under `NosCoreIO`. **A fact belongs in exactly one place.** Choosing the convenient place
over the correct one is the most common reason a change is sent back.

### Sibling packages

| Package | Owns |
|---|---|
| `NosCore.Packets` | Every packet class and the serializer — all wire-format knowledge |
| `NosCore.Algorithm` | Every stat and progression formula or table |
| `NosCore.Shared` | I18N, logging, cross-cutting enums, config primitives |
| `NosCore.Dao` | Data-access abstraction (`IDao<,>`) |
| `NosCore.Networking` | Session and socket plumbing |
| `NosCore.PathFinder` | Brushfire, flow field, jump point search |
| `NosCore.Analyzers` | Roslyn analyzers |

`NosCore.Algorithm` holds one service per curve — experience, HP/MP, damage, defence,
dodge, hit rate, reputation and so on. **Any number that scales with a level or a stat
belongs there**, as `I<Thing>Service` + `<Thing>Service`, with the ceiling in `Constants.cs`
and an approval table in its `DocumentationTest`. Do not hand-roll a lookup table inside
`NosCore.GameObject`.

### Projects in this repo

| Project | Owns | Must not contain |
|---|---|---|
| `NosCore.Data` | DTOs, enumerations, translation files (`Resource/Translations/*.json`) | game logic |
| `NosCore.Database` | EF entities and migrations | game logic |
| `NosCore.GameObject` | ECS bundles/components, game services, event handlers | wire formats, stat curves |
| `NosCore.PacketHandlers` | One handler per client packet | rules that belong in a service |
| `NosCore.Parser` | `.dat` ingestion and documentation generation | — |
| `NosCore.Core` | Shared infrastructure | — |

`NosCore.Data` being data-only and `NosCore.GameObject` holding the logic is deliberate.

### ECS layering

The entity model is Arch components underneath, generated bundles on top — this split is
the decided design, not a migration in flight:

- **Components** (`Ecs/Components/`) own ALL entity state. A new piece of per-entity
  state goes into a component (or a new component), never into a bundle body, a service
  dictionary keyed by entity, or a static.
- **Bundles** (`[ComponentBundle]` partial structs) are the generated facade the rest of
  the code reads and writes. Hand-written bundle members are computed views only —
  no backing fields.
- **Extension methods** (`Ecs/Extensions/`) are the per-entity behaviour layer; they act
  on one entity through its bundle.
- **Systems** (`Ecs/Systems/`) are for iteration-heavy queries over many entities.
  Prefer a system over LINQ across a bundle list when the call site runs per tick.
- **Hot paths do not materialise bundle lists.** Anything called from the map life loop goes
  through `MapInstance.EnumerateMonsters()`/`EnumerateNpcs()` or a system query, never a
  `ToList()` of bundles.

### One action, one save

What a character holds or owns changes in memory and reaches the database in its next save. An action
that also stores something elsewhere goes through `IBagTransferService`, or a server that stops in
between keeps half of it: `TakeOutAsync`/`PutInAsync` when this server stores the other side,
`PayThenAsync` when another server does or when it cannot be taken back. A trade is
`ITransferService`, a payout to several players `PayBeforeTheyLeaveAsync`. `ActionsSavedInStepsTests`
and `OwnedDataWritesTests` fail on code that goes around them.

### Waiting while others stand on the map

A packet holds its player's map while it is handled, and nobody there moves until it lets go. Wrap a whole database read or
write in `MapExecutor.StepAwayAsync`; what the handler read before may have changed when it comes back, so check it again.
Take a lock that other packets wait for inside that same step, never around it. `HeldMapGuard` logs a database command sent while a
map is held, and `HeldMapCheck` fails the end-to-end scenario that sets it off; `MasterBus` steps away by itself.
A map's own step and a reward paid on a player's map cannot let go: publish a message (`FamilyMemberLevelledUpEvent`) for what has to wait there.

### Showing a player or a mate again

A player's `in` goes out only through `Look.Introduce`, to whoever starts seeing them, or `Look.ShowAgainAsync`, to those who already do,
and a mate's through `Introduce` or `ShowAsync`: a plain `in` plays the summon circle and leaves out what a newcomer needs with it.
Something new that others see on a player joins `PlayerLook.OnceVisible`. `SeenAlikeCheck` fails an end-to-end scenario in which two
players on one map were told different things about a third.

### Answering every request

Whatever a player's client sends ends with a word to someone: what changed, or the line that says why not. A handler whose client
shows it by itself overrides `OwesAnAnswer`; a single request rightly met with silence calls `RequestInProgress.Settle()`. Any other
silence is counted (`noscore.packets.unanswered`), and `AnsweredCheck` fails the end-to-end scenario that sent it unless it carries a
`SilentRequest` with the reason. A handler whose request holds the client still until it is answered implements `IClientWaits`, which
lets the client go when nothing else did. What only a family's members ask for is a `FamilyRequestHandler`.

### Serving several players

A player can leave while the ones before them are served, and `session.Character` then throws. Go over players with
`ForEachPlayerAsync` and pick them with `WherePlayer` or `Characters()`: whoever left is passed over and the others still
get their turn. `PlayersServedInTurnTests` fails on a loop or a query that does it by hand.

### Starting something while busy

Whatever a player starts or is taken into (a party, a raid team, an arena, an event, a time-space, a ship, a trade, a shop)
is an `Undertaking`, which answers for each `Engagement` they can be busy with. Ask `IEngagementService` before starting it
and again after any wait, never with a check of your own. A new `Engagement` does not compile until every undertaking answers
for it, `EngagementServiceTests` fails on code that puts a player in a group, an event, a time-space, a trade or a shop
without asking, and `documentation/engagements.verified.md` draws the table.

### Changing a piece of gear

Whatever is done to a piece (an upgrade, a bet, a shell, runes, a fairy's effects) is an `Improvement`, which answers for each
`GearCondition` the piece can be in: bound to someone else, a partner's, champion, damaged and so on. Ask its `RefusalFor` before
changing the piece, never with a check of your own; an `UpgradeOperation` names its improvement and is asked for. A new `GearCondition`
does not compile until every improvement answers for it, `ImprovementTests` fails on code that changes a piece without asking and on a
new yes or no of an item that nobody reads, and `documentation/improvements.verified.md` draws the table.

### Giving an item

An item reaches a player through `IItemDeliveryService`. `GiveAsync` is for what was won or paid for: it always arrives,
in the bag or by parcel, also when both are full or the player is leaving. `OfferAsync` is for what the player can come
back for: it answers false when the bag is full, so ask it before taking anything. When a prize costs something, ask
`HasRoomForAsync` before drawing it. `GivenItemsTests` fails on code that adds to the bag directly.

### Deciding, in order

1. A **wire shape** — field order, separator, sentinel? → `NosCore.Packets`, evidenced by a
   packet trace.
2. A **number that scales with a level or stat**? → `NosCore.Algorithm`.
3. The **meaning of a `.dat` column or a BCard subtype**? → an enum in `NosCore.Data`,
   wired by `NosCore.Parser`. Game data belongs in the database, not in a generated C#
   table — a table cannot be regenerated when the client updates.
4. **Behaviour** — what happens when an effect fires? → a service in `NosCore.GameObject`.
5. A **player-facing string**? → the client's own text first: a `Game18NConstString` sent
   through an i18n packet (`msgi`, `sayi`, `infoi`, `qnai`, `modali`, `s_memoi` and their `2`
   variants). The client already holds a translation of almost every line, so search
   `conststring` (or the comments in `Game18NConstString.verified.cs`) before writing one.
   Lines the client builds from two texts, such as "In 5 minute(s)" followed by an event
   announcement, come from an `ArgumentType` of `msgi`, not from a new string. Only when the
   client has no equivalent does it become a `LanguageKey` plus its text in every
   `NosCore.Data/Resource/Translations/<language>.json`, never a literal. The build rejects a key
   that isn't in the enums and a translation whose placeholders differ from English. An entry is
   the text, or `{ "text": "...", "note": "..." }` when the next editor needs to know something.
6. A **log message**? → a `LogLanguageKey` with its text in `Translations/en.json`, never an
   English literal. Keep the structured placeholders (`{SessionId}`) in the text; the
   other languages fall back to English until translated.

**Never derive logic from description text.** Item, card and skill descriptions are
translations that change between client versions, so no parser or service may read them
to decide what an item does. Read a description to learn a value, then hardcode it in a
table in `NosCore.Parser` that writes it to the database (`BoxContents`, `MountSpeedBoosts`).

### Schema changes

Additive where possible. When a value's source changes, rewire the parser rather than
dropping or renaming columns. Expand a bitmask field into one boolean column per flag;
never store the raw mask as a single aggregate column.

The migration history is squashed into one baseline at each major release, so the folder holds
the baseline plus the migrations since. To squash: delete `Migrations/`, run
`dotnet ef migrations add Baseline --project src/NosCore.Database`, and set
`MigrationBaseline.LastSquashedMigration` to the last migration that was deleted. Before
merging, compare `pg_dump --schema-only` of a database migrated through the old history with
one created from the baseline. A database at that last migration is then adopted as the
baseline; an older one is refused with the reason. `MigrationTests` fails any PR whose model
changes have no migration.

---

## Research sources

The game is closed-source, so formulas and enum meanings have to be looked up. In
descending order of trust:

1. **The client data files** and their matching language files — authoritative. The data
   file has the numbers, the language file has the sentence describing what a row does.
   Pair them.
2. **Packet traces** — authoritative for the wire, and they outrank any other
   implementation's packet class.
3. **Community game databases** — reliable for player-facing values, and the right way to
   check a table before trusting it. Confirm whether a row means *at* level N or *to leave*
   level N, and whether the table runs further than the one you have.
4. **Other server implementations** — a hypothesis, never an answer. They are forks of
   older clients and carry known-wrong constants.

**Never name a source in code, comments, commit messages or PR bodies.** Describe NosCore's
behaviour in its own terms. Euphemisms count — "the sibling codebase", "the older
emulators", "the reference implementation" are the same violation. Referencing the game's
own data files or a packet trace is fine; those are project input.

If a value is doubtful, record the doubt without its provenance:

```csharp
// A ginfo line puts a level 7 family's bar at 640 000 against the 1 900 000 here, so at
// least that row is suspect.
```

One contradicted row means re-checking the whole table rather than patching that row — and
check the table's length too, since inherited tables are often truncated at an old cap.

---

## Git workflow

- **Never commit to `master`.** Branch, PR, CI green, then merge — including one-line
  chores.
- A merge to `master` is only compiled. The checks of a pull request run on `master` about every two hours while it changes, and at night with the time-space sweep as well.
- **Rebase, never merge.** Linear history: `git rebase origin/master`, `--force-with-lease`
  on push. Never merge `master` into a branch — not to pick up a fix, not to resolve a
  conflict, not to make the PR mergeable again. A `Merge remote-tracking branch` or
  `merge: origin/master` commit in a PR is a defect, and the fix is to rebase it out rather
  than leave it. Check before pushing:

  ```bash
  git log --oneline --merges origin/master..HEAD   # must print nothing
  ```

  Rebasing a long branch across a renamed API repeats the same conflict on every commit;
  `git config rerere.enabled true` resolves it once and replays the rest.
- Base new work on `origin/master`, and keep iterating on the same branch rather than
  opening a new one per follow-up.
- Opening a PR unprompted is fine; **wait for approval before merging** unless the request
  already covers it.
- After merging anything that changes a shared signature, **re-check the other open PRs**.
  Git merges text, not meaning: a new required constructor parameter compiles on its own
  branch and breaks every branch that constructs the type.

---

## Build and test

```bash
dotnet build NosCore.sln
dotnet test NosCore.sln
```

- **Tests** run against a per-test `TestWorld` and build the class under test with
  `World.Create<T>()`; `test/README.md` shows the pattern. Do not hand-wire constructors or add
  shared static state.
- **Tests handle packets as objects, never as text.** Send a typed client packet, wait for a
  typed server packet (`ExpectAsync<T>`, `ExpectSinceAsync<T>`, `NoneSinceAsync<T>`) and compare
  it with `PacketAssert`; do not build, split or match a packet's line. A line the end-to-end
  client cannot read arrives as an `UndecodedPacket`: fix the packet class in `NosCore.Packets`
  instead of matching the text.
- **End-to-end scenarios** start every world with `TestClock: true`; move time with
  `Harness.Stack.AdvanceClockAsync(channel, by)` instead of waiting. The flag stays off outside
  tests.
- **Coming back**: after each end-to-end scenario its players log in again, and `ComingBackCheck` fails it when a window shows something
  else than before. Refresh the window while the character plays, or store what is missing; leave a packet out only with its reason.
- **Instances** (time-spaces, raids, Act 4 raids, ships, scheduled events) are C# scripts in
  `instances/`, described in `documentation/instance-scripts.md`. A raid gate's script is named in
  `RaidGateScripts`; an event's times are in `configuration/world.yml`. A missing script means the
  content does not run, with no error.
- **Wolverine handlers** are generated ahead of time into each server's `Internal/Generated`. After
  adding or changing a message handler, run the server once with `codegen` from `build/net11.0`
  (`dotnet NosCore.WorldServer.dll codegen`, with the database up) and commit what it writes. A server
  whose generated handlers are missing refuses to start; `GeneratedHandlersTests` rewrites them and fails.
- **Generated documentation** (`documentation/dat/*.verified.md`) is a Verify snapshot, as in the
  sibling packages. When a parser change alters it, the test fails and writes a `.received.md` beside
  it; review the diff and rename it over the `.verified.md`. `UnusedDataTests.UnusedData.verified.md` lists
  the client data no server code reads, so wiring an effect or a column takes its line out.
  `documentation/state-machines.verified.md` works the same way and draws every state machine; a new one
  needs an entry in `StateMachineChartsTests`. `documentation/damage-formula.verified.md` lists the damage steps in
  order and the card effects each one takes; a new bonus joins a step in `DamageSteps/` or gets one in `DamageFormula`.
- **Card effects and the client's sentences**: `CardEffectWordingTests` fails when an effect changes the hits of the other side, or adds
  points where the client says a percentage. It reads `documentation/dat/BCard.dat.md`: bring its sentences up to date after a client
  update, before trusting one. A sentence that does not say whose hits it means needs its reason in the test.
- **Who a card effect works on**: `CardEffectBearerTests` measures each effect on a player, a partner, a pet and a monster and writes
  `documentation/card-effect-bearers.verified.md`. An effect that leaves one of them out fails it until it works there or its reason is
  in the test. What cards make of a cast (MP, cooldown, cast time, range, area) comes from `ICastTermsService`, whoever casts.
- **What a gear option does**: `GearEffectTests` lets two players and a monster fight with and without each shell, cellon, fairy and rune
  option and writes `documentation/gear-effects.verified.md`. An option that changes nothing fails it until it is wired or its reason is
  in the test.
- **What a new character holds**: `StartingCharacterTests` creates each class at each start from `configuration/world.yml` and writes
  `documentation/starting-characters.verified.md`. Gear it cannot wear, a weapon without ammunition, a missing training course or a row
  only some classes have fails it until it is fixed or its reason is in the test. An item or a course the starts did not give before
  needs its row in `StartingGameData`.
- **Changing what a player's clients show** (a level, the class, the gender) goes through
  `IPlayerRefreshService.ShowAsync(player, change)`, never a hand-picked list of packets. Its table is drawn in
  `documentation/player-refresh.verified.md`; a new kind of change is a `PlayerChange` and its windows.
- **Source generators** live under `tools/`. They pin their Roslyn version deliberately: a
  generator must target the *oldest* compiler it will run on. Letting them float to the
  central `Microsoft.CodeAnalysis` version produces `CS9057` and breaks every build that
  uses them.
- **Migrations**: `dotnet ef migrations add <Name> --project src/NosCore.Database`. Never
  hand-write the Designer files.
- **The parser** is interactive by default; pass `--folder <path>` for a non-interactive
  run. It applies pending migrations on startup. It must stay safe to run again on a
  database it already filled: every import updates rows in place rather than adding
  duplicates. The servers never check which parser imported the data.
- **Quests that cannot be finished**: `NosCore.QuestCheck <connection string> instances <report file>` lists every quest that asks
  for a monster, person, item, time-space or raid an imported database and the scripts do not have. Run it after changing
  quest, spawn or drop data; it needs the full game data, so CI cannot. The report stays out of the repository.
- **`MSB3026` / `MSB3027`** means a running server or an open IDE is holding the DLL. The
  compile almost certainly succeeded — stop the process rather than hunting for a code
  error.
- **Do not fake local infrastructure to force a green build.** No invented environment
  variables, no stubbed-out package sources. Make the change and hand back the setup steps.
- **C# only.** Ask before introducing any non-C# component.

### Changing a sibling package

Editing a sibling repo does not affect this build. It is a chain, not a single PR:

branch → PR → CI → merge → tag `X.Y.Z` (bare, no `v` prefix) → wait for nuget.org indexing
→ clear the local NuGet cache → bump `Directory.Packages.props` here → PR.

A successful `dotnet nuget push` is not the same as the package being restorable; poll the
flat-container index before bumping the consumer.

**Release a sibling package as rarely as possible.** Every release costs the whole chain above,
and every consumer has to follow it. Before cutting one, gather every change already known to be
needed in that package: its open issues, wire-shape gaps found in traces, follow-ups noted by
other PRs. Ship them together as one version. A change that needs the package and is not urgent
waits for the next batch; record it as an issue on the package's repo so that release picks it
up, rather than releasing for that one field.

A new major of a package means bumping it in the siblings that use it as well, not only here:
NosCore.Networking builds on NosCore.Packets. The nightly `siblings-head` job fails when any
reference trails the latest release by more than one major.

---

## Manual verification

Much of this project is only observable in a running client. Automated tests cover the
arithmetic; they do not tell you whether a bar moved or a monster walked.

**Read `documentation/manual-test-plan.md` whenever a change touches gameplay** — combat,
stats, movement, equipment, skills, monsters or the character — and quote the relevant
checks when handing the work over, so there is a concrete list to run.

To run those checks, NosCore.ClientLab plays the real client in a browser against a local stack.
Its MCP server drives the client through the client's own functions; never build or send packets
through it, and treat its packet log as read-only.

**Add to that file when you add a gameplay feature.** If something genuinely cannot be
observed from the client, say so in its "Not verifiable yet" section instead of inventing
steps. Never call a gameplay change verified on unit tests alone; state what was tested and
what still needs a client.
