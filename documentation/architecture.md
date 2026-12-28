# Architecture

How NosCore is put together, for someone about to change it. Setting it up is in
[getting-started.md](getting-started.md); the rules for locks, jobs and events are in
[CONTRIBUTING.md](../CONTRIBUTING.md).

## The servers

| Process | Role |
|---|---|
| `NosCore.MasterServer` | The one authority for whatever more than one channel can touch: who is connected, friends, family rows, and the bazaar, warehouses and mail as every channel shows them. An item or gold moving between those and a character is written by the channel, in the transaction that saves the character. |
| `NosCore.LoginServer` | Checks an account and hands the client the list of channels. |
| `NosCore.WorldServer` | One game channel: maps, monsters, players, combat. Several can run against one master. |
| `NosCore.WebApi` | Account login for the launcher, and the player action log for game masters. Optional. |
| `NosCore.Parser` | Not a server: reads the client's data files into the database and applies the migrations. |

They talk through [Wolverine](https://wolverinefx.net). A channel never reaches another channel
directly: it sends the master a request through a hub (`InterChannelCommunication/Hubs`), and the
master publishes what the other channels need to hear. That news reaches a channel on a queue apart
from the answers to its own requests, so its handlers may ask the master something. What a channel only has to tell the master, such as experience
earned for a family, is a `[Report]` on the hub: it is stored on its way, so a master that is down gets it when it is back, and
nobody waits for an answer. A master that stops halfway reads the report again, so each one ends with an `Occurrence` and
`IHandledReportService` stores its id together with what the report changed. By default the queues live in the same
PostgreSQL database as the game data; RabbitMQ is a configuration switch.

## Where things belong

NosCore is this repository plus NuGet packages, each in its own repository under `NosCoreIO`.
A fact belongs in exactly one place.

| Package | Owns |
|---|---|
| `NosCore.Packets` | Every packet class and the serializer: all knowledge of the wire format |
| `NosCore.Algorithm` | Every formula or table that scales with a level or a stat |
| `NosCore.Shared` | Localisation, logging, cross-cutting enums, configuration primitives |
| `NosCore.Dao` | The data-access abstraction (`IDao<,>`) |
| `NosCore.Networking` | Session and socket plumbing |
| `NosCore.PathFinder` | Path finding |
| `NosCore.Analyzers` | Roslyn analyzers |

| Project here | Owns | Must not contain |
|---|---|---|
| `NosCore.Data` | DTOs, enumerations, language resources | game logic |
| `NosCore.Database` | EF entities and migrations | game logic |
| `NosCore.GameObject` | ECS components and bundles, game services, event handlers | wire formats, stat curves |
| `NosCore.PacketHandlers` | One handler per client packet | rules that belong in a service |
| `NosCore.Parser` | Reading the `.dat` files, generating their documentation | |
| `NosCore.Core` | Shared infrastructure | |

Deciding where a change goes, in order:

1. The shape of a packet: `NosCore.Packets`, backed by a packet trace.
2. A number that scales with a level or a stat: `NosCore.Algorithm`.
3. The meaning of a `.dat` column: an enum in `NosCore.Data`, filled by `NosCore.Parser`. Game
   data lives in the database, not in generated C#.
4. What happens when something fires: a service in `NosCore.GameObject`.
5. Text a player reads: the client's own text first, a `Game18NConstString` sent through an i18n
   packet (`msgi`, `sayi`, `infoi` and the like). Only when the client has no such line does it
   become a `LanguageKey` with its text in every `Resource/Translations/*.json`, never a literal.
6. A log message: a `LogLanguageKey` with its text in `Resource/Translations/en.json`.

## Game data

The game's data lives in the database, filled by `NosCore.Parser`, never in tables the servers
compile in. Most of it comes from the client's `.dat` and language files, and the positions of
monsters, NPCs, portals and shops from `packet.txt`. What neither holds, such as what a box
contains or what a speed booster does on each mount, is a table in `NosCore.Parser/Parsers`
(`BoxContents`, `MountSpeedBoosts`, `NpcExchanges`, `UpgradeCosts`, `RaidGateScripts`,
`WeaponAmmunition`, `SkillSummons` and the like) that the parser writes to the database. A value
read from an item's description goes into such a table; no code reads a description to decide what
something does.

The parser must stay safe to run again: every import updates its rows in place, and the servers
never ask which parser filled the database.

Each import is a class in `NosCore.Parser/Parsers` that implements `IImporter`: it gets the input
folder and the packets read from `packet.txt`, and writes its rows through the DAOs. `ImportFactory`
lists the importers in the order they run, since one may read what an earlier one wrote; a test fails
when an importer is missing from that list. A `.dat` file is described with `FluentParserBuilder`:
one `.Field(x => x.Property, "SECTION", row, column, "description")` per column, with a converter only
when the text is not a plain number or `1`/`0` flag. The same description generates the pages in
[dat](dat), so a new column is documented by the line that reads it. Write rows in batches, one
`TryInsertOrUpdateAsync(IEnumerable<T>)` per table, rather than one call per row.

## Instances

Time-spaces, raids, the Act 4 raids, the ships and the scheduled events (Instant Combat, Ice
Breaker, Land of Death, Talent Arena, Rainbow Battle) each run on their own copies of their maps,
driven by a C# script in `instances/` that is compiled when it is first entered.
`NosCore.Instances.Abstractions` is the library those scripts are written against, and
[instance-scripts.md](instance-scripts.md) describes it. Content whose script file is missing
does not run, with no error.

## Channels

Several worlds can run against one master. One started with `ACT4_CHANNEL=true` is the Act 4
channel: it hosts Glacernon, stays out of the channel list, and the ship and Glacernon's NPCs move
players to it and back through the master. Without one, every channel hosts Glacernon itself.
Each channel runs its own scheduled events, listed under `Events` in `configuration/world.yml`.
Their times are on the server's own clock. On the night an hour comes twice an event starts once, and
one set inside a skipped hour starts an hour later.

The master keeps who is connected in memory only, so a channel outlives it. A channel and the
login server ping the master every second; when the master cannot be reached they keep trying, and
when it answers that it does not know them, because it restarted or lost sight of them for 15
seconds, they register again. A channel then claims again every account still online on it, with
the address the mall checks, and restores the maintenance state it last had. The mall waits for the
claim before it accepts the address. If the master refuses a claim because of its age, the channel
tries once with a fresh time. After a second refusal the player has to sign in again. A channel that
stops answering is dropped from the list after 15 seconds and its accounts are free to log in elsewhere.

News between channels, such as a friend logging in, a dismissal from a family or a new parcel, is sent
once and only to the channels the master knows at that moment. What a player holds from it is therefore
also read again: 6 seconds after the last account was claimed again, the master sends `CatchUpData` to
every channel, and `CatchUpService` shows each player their family, friends, blacklist and new mail as
they are now, and sends off anyone banned meanwhile. A new kind of news that would leave a player with
old data when it is lost gets its part there.

### Checking a master and its worlds after an update

Use the same build of MasterServer and every WorldServer. The channel list can look healthy even
when a world cannot restore a character or read the list of online friends. A heartbeat checks
neither operation.

1. Before an upgrade or rollback, stop new logins, let players leave and stop the worlds. Install
   the matching servers, check their clocks and start the master first. The ten seconds allowed
   for a claim include the time the message spends on the way.
2. Keep public access closed. On the isolated deployment, sign in two test characters who are
   friends. Use different worlds when available. Check that each sees the other online.
3. Restart just the master. Leave both clients connected. After the worlds register again and the
   lists refresh, send a friend message in each direction. Both must arrive without either player
   signing in again. Have a third character on the first world accept a friend request from
   the first character. Check that the new friend appears online.
4. Sign one character out. Check that the other sees the departure. Sign back in and check the
   friend's status on both lists. A fresh login reads the online list again.
5. If any check fails, keep public access closed. Check the builds and clocks on every host.
   Restore the matching set together if necessary and repeat these checks before reopening.

## Entities

Players, monsters, NPCs and mates are [Arch](https://github.com/genaray/Arch) entities.

- **Components** (`Ecs/Components`) hold all state. New per-entity state goes into a component,
  never into a service dictionary keyed by entity or a static.
- **Bundles** (`[ComponentBundle]` partial structs) are the generated facade the rest of the code
  reads and writes. Hand-written members are computed views with no backing field.
- **Extension methods** (`Ecs/Extensions`) are behaviour on one entity, through its bundle.
- **Systems** (`Ecs/Systems`) are for queries over many entities, such as the map life loop.

## State machines

A connection, a player's death and revival, a pet or partner's place with its owner, a raid or
time-space run and a Talent Arena fighter are each in exactly one state at a time, held by a
[Stateless](https://github.com/dotnet-state-machine/stateless) machine that lists every allowed move.
[state-machines.verified.md](state-machines.verified.md) draws them.

## A packet's way through a channel

1. `NosCore.Networking` decodes the bytes into a packet from `NosCore.Packets`.
2. The session takes its packet lock, so one player's packets are handled one at a time. The
   packet's own attributes (scope, minimum interval, refusals while dead or in a shop) are checked
   before any handler runs.
3. The handler in `NosCore.PacketHandlers` reads the packet and calls a service in
   `NosCore.GameObject`.
4. Work that changes what others on the map see runs on that map's `MapExecutor`
   (`entity.OnMapAsync`), one item at a time with the life-loop tick. A handler gives its map back
   (`MapExecutor.StepAwayAsync`) while it waits for the database or the master.
5. A change to state that other channels share goes to the master, which re-reads the row and
   writes it under its own lock.
6. Reactions that cross features (a kill gives experience, moves a quest) are game events raised
   through `IGameEventDispatcher` and handled in `Messaging/Handlers` before the raise returns.
   Work that crosses a server or waits for later is a Wolverine message carrying ids and values.

## Tests

Every test gets its own `TestWorld` with an in-memory database, a fake clock and three maps, and
builds the class under test with `World.Create<T>()`. [test/README.md](../test/README.md) has the
pattern. The end-to-end scenarios start the real servers, the Act 4 channel included, on a test
clock they move forward from the test, and exchange typed packets with them over sockets.

What only a running client can show is listed in [manual-test-plan.md](manual-test-plan.md).
[NosCore.ClientLab](https://github.com/NosCoreIO/NosCore.ClientLab) runs the real client in a
browser against a local stack for those checks; its MCP server lets an agent play it by calling
the client's own functions, never by building packets.
