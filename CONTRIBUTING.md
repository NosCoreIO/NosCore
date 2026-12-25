# Contributing to NosCore

## Concurrency & locking

Setting the project up is in [documentation/getting-started.md](documentation/getting-started.md).

Three things keep concurrent work apart. Use the one that already owns the state you are touching
rather than adding a lock next to it.

| What it serializes | How | Where it lives |
|---|---|---|
| The packets of one session | `AsyncLock _handlingPacketLock` | `ClientSession` |
| Everything that changes one map: the life-loop tick, the packet handlers of the players on it, hits, vitals, entering and leaving | `MapExecutor`, taken by the packet strategy or reached with `entity.OnMapAsync(...)` | `MapInstance` |
| Rows several channels share: bazaar listings, warehouses, family rows | the master server is their only writer, and takes a lock around each change | the master-side service (`BazaarService`, `WarehouseService`, `FamilyRecordService`) |
| An item going from a bag into a warehouse | one database transaction holds the warehouse row and the character (`ISaveService.SaveAsync(session, alongside)`), and the database refuses whichever of two conflicting changes commits last | `WarehouseTransferService` on the channel |

### Rules

1. **Work on a map goes through its executor.** The packet handlers of a player in the world already
   run on that player's map: the session's packet lock is taken first and the map's executor second.
   A handler gives the map back while it waits on the master, and one that moves its own player
   carries on on the new map, so re-read state read before either. A handler moving another player does
   not wait: the move runs in the background, which takes that player's packet lock. A packet the server dispatches itself
   (`HandlePacketsAsync` without `isFromNetwork`) does not take the lock, so dispatch it only from
   code that already holds it, such as another handler. Work that is not a packet handler (hosted
   services, scheduled jobs) goes through `OnMapAsync`.

   Work running on an executor never waits on another executor or on a session's packet lock. To
   reach an entity on another map, a handler first gives its own map back with
   `MapExecutor.StepAwayAsync`; that only lets go when `MapExecutor.CanStepAway` is true, which it is
   not inside `RunExclusiveAsync` or other map work, so there hand the job off instead of waiting. A
   map change takes two executors through `RunExclusiveAsync`, in a fixed order. Start a map change
   outside `OnMapAsync`: from inside the later-created of the two maps it throws instead of waiting.

   Debug builds check this: a component write, an added or removed component or a destroyed entity
   from inside another map's work throws. A test that puts a player on another map moves the entity
   with `MapChangeService.MovePlayer` rather than setting `MapInstance`.
2. **State shared between channels is written by the master**, except what must be stored together with a
   character: a warehouse deposit writes both in one transaction. A channel asks through a hub
   (`IBazaarHub`, `IWarehouseHub`, `IFamilyHub`) and the master re-reads the row, checks and writes
   under its lock. A lock in a channel does not stop another channel.
3. **One purpose per lock.** A lock guards exactly one mutable resource. Don't reuse an existing one
   for unrelated state.
4. **Use `AsyncLock` (`NosCore.Core.Concurrency`) with `using var _ = await x.AcquireAsync();`** so it
   is released on every path, and `ConcurrentDictionary` for shared maps. Don't reach for
   `lock(obj)`: async code can't `await` inside it.
5. **Don't hold a channel-side lock across a call to the master or to another server.** The
   master-side locks in the table are the exception: holding them across the read and the write is
   their purpose. A packet handler's map is given back during every master request by
   `MessageBusExtensions`; other map work still holds it.
6. **Don't acquire two locks at once** unless the order is documented at both call sites.

If a new feature needs cross-cutting coordination (e.g. "all map instances must agree on X"), prefer an event handled by the code that owns the state — not adding a lock that spans subsystems.

## Exceptions

Catch everything only at a boundary. Each boundary logs the exception, counts it in the
`noscore.failures` metric under its `boundary` tag, and carries on with the next unit of work:

| Boundary | Unit | Tag |
|---|---|---|
| `ClientSession.HandlePacketAsync` | one client package; the session is disconnected | `packet` |
| `ClientSession.OnDisconnectedAsync` | one disconnect step, or one hub release once the player is gone | `disconnect` |
| `MapInstance` life loop | one tick of one map | `map_tick` |
| `MapInstance` per-entity tick steps, a player's digestion, a mate's revival, and a monster's skill that lands after its cast time | one monster, NPC, player or mate in a tick; one delayed monster hit | `map_entity` |
| `GameEventDispatcher`, and inside a handler the per-item isolation of a kill's quest progress, an item quest's progress and a speaker broadcast | one handler of one game event; one contributor, one quest, one listener | `game_event` |
| Script loading, each call into a time-space or raid script, and a new character's first quest script at game start | one script load or one trigger; a failed call abandons the run | `script` |
| `ScriptedInstanceRun` triggers and steps, `ScriptedInstanceService.TickAsync` | one trigger, one step of a trigger, one run in a tick | `scripted_instance` |
| A Rainbow Battle, Ice Breaker or Instant Combat run, the Talent Arena registration loop, and a Land of Death return once the revive prompt times out | one run, one pass of the loop, one return | `event_run` |
| `BattleService` per target of one hit | one target; the others still take the hit | `hit` |
| `SessionRegistry` broadcasts and the hero chat relay | one listener | `broadcast` |
| `PlayerRevivalService`, once a dead player leaves the revive prompt unanswered | one return to the save point | `revive_timeout` |
| A map change that `MapChangeService` starts in the background because it was asked from inside a map's executor | one map change | `map_change` |
| `ProcessBoundary.RunAsync`, around each server's and the parser's `Main` | the process: it writes the whole exception to stderr (only the message for one that already tells the operator what to do, such as `DatabaseNotReadyException`) and exits with code 1 | not counted |
| Hosted service loops, Wolverine handlers | one iteration, one message | not counted yet |
| `GenericParser`, per chunk of a `.dat` file | one chunk; logged at trace, since a short or malformed chunk is expected | not counted |
| `BazaarHubOperations.RequestAsync` | one request to the master; after its retries it throws `MasterUnreachableException`, and the caller settles the operation by its id | not counted |

Everywhere else, catch only an exception the code can handle, by its type (`catch (DbUpdateConcurrencyException)`),
and let the rest reach the boundary. A catch-all deeper down turns a bug into a log line and leaves the
operation half applied. Where one failure must not stop the work for others, isolate per item (one
contributor of a kill, one listener of a broadcast), never around the whole loop; and when one step of an
operation must happen even if a later one fails, order the steps that way rather than catching.

## Background work & scheduled jobs

For "do X every N minutes" jobs, use the Wolverine pattern in `NosCore.GameObject.Messaging.ScheduledJobs/`:

1. Define a message record: `public sealed record FooJobMessage : IRecurringMessage;`
2. Define a handler with a `Handle(FooJobMessage _)` method.
3. Register it with `services.AddRecurringMessage<FooJobMessage>(interval)` in the relevant `*Bootstrap.cs`.

`IRecurringMessage` keeps a job's handler out of the log unless it fails, so a job that runs every
few seconds does not bury the server's console.

For one-shot delayed work, publish via `IMessageBus.PublishAsync` with a `DeliveryOptions { ScheduledTime = ... }` — see Wolverine docs for details.

## Domain events

Cross-cutting reactions ("on monster killed → award XP, update quest progress, write family log") are events, not direct calls between services. There are two kinds:

- **Game events** happen inside one world server: a hit, a death, a step, an item used, a map entered. They implement `IGameEvent` and are raised with `IGameEventDispatcher.RaiseAsync`. Every handler runs before `RaiseAsync` returns, one after another, still under the caller's packet lock and map executor, so a kill is rewarded and counted for quests before the player's next packet is read. An event names its `Subject`, the entity it is about; raised from outside any map's work, its handlers run on that entity's map, the way a packet handler runs on the player's. They may carry entities and sessions. A handler that throws is logged and the others still run.
- **Integration messages** cross a server or wait for later: master requests, scheduled and recurring jobs, a won raid written to the family. They go through Wolverine (`IMessageBus`) and carry ids and values only, never an entity, a bundle or a session, because by the time they are handled that entity may be gone.

Game events: `AttentionDrawnEvent`, `BuffExpiredEvent`, `CharacterMovedEvent`, `EntityCapturedEvent`, `EntityDamagedEvent`, `EntityDiedEvent`, `FairyLookChangedEvent`, `GuriPacketReceivedEvent`, `HiddenChangedEvent`, `ItemProducedEvent`, `ItemUsedEvent`, `ItemWornEvent`, `ItemsReceivedEvent`, `MapEntityCollectedEvent`, `MapInstanceEnteredEvent`, `MapItemPickedUpEvent`, `MovementConditionChangedEvent`, `MpDepletedEvent`, `NpcTalkedEvent`, `PartyItemPickedUpEvent`, `QuestCompletedEvent`, `ScriptedInstanceSucceededEvent`, `TimeSpaceFailedEvent`. Integration messages among the events: `GlacernonRaidWonEvent`, `RaidWonEvent`, `RainbowBattleEndedEvent`.

### Conventions

- **Events** live in `NosCore.GameObject.Messaging.Events/` as `sealed record EventNameEvent(...)`. Use past tense — `XHappenedEvent` — to make it clear the event represents something that already occurred.
- **Handlers** live in `NosCore.GameObject.Messaging.Handlers/<Domain>/`, one folder per packet/feature area (e.g. `Guri/`, `Nrun/`, `UseItem/`, `MapItem/`, `Map/`). Class names always end with `Handler`, never `EventHandler`. Handlers are plain classes with a public `Handle`/`HandleAsync` method taking the event; the dispatcher (game events) or Wolverine (messages) finds them by that method.
- **One handler per file.** Multiple handlers can subscribe to the same event; each filters internally with an early `return` if the event isn't relevant. Handlers of one game event run by name; `[GameEventOrder]` moves one earlier or later when the order matters.
- **Keyed events** (`IKeyedGameEvent`) reach only the handlers whose key attributes match: `[OnItemEffect]` and `[OnItemType]` for `ItemUsedEvent`, `[OnGuri]` for `GuriPacketReceivedEvent`. Repeat the attribute for each key a handler serves; a handler with none sees every event. Conditions beyond the key stay in the handler.
- **Raising**: inject `IGameEventDispatcher` and call `gameEvents.RaiseAsync(new XEvent(...))`. Publish an integration message with `IMessageBus.PublishAsync`. Don't introduce per-domain "runner" services.

### Recurring & scheduled work

Recurring jobs (e.g. periodic save) are registered with `AddRecurringMessage<TMessage>(interval)` in the relevant `*Bootstrap.cs`, which adds a `RecurringMessagePublisher<TMessage>` hosted service. The publisher fires a fresh message every interval; the Wolverine handler does the work. See `Messaging/ScheduledJobs/` for examples.

For one-shot delayed work (e.g. "expire this buff in 30s"), publish via `IMessageBus.PublishAsync` with `DeliveryOptions { ScheduledTime = ... }`.
