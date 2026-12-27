# Writing a test

Every test gets its own `TestWorld`. It has a fresh in-memory database, a fake clock, a session
registry and three loaded maps (`TestWorld.TestMapId`, `ShopMapId` and `MinilandMapId`).
Nothing is shared between tests, so there is no reset to call.
The worlds a test created are disposed when it ends, through the `TestWorldLifetime` class in each
test project; a new test project that uses `TestWorld` needs that class too.

```csharp
[TestClass]
public class FamilyTitlePacketHandlerTests
{
    private TestWorld World;
    private ClientSession Session;
    private Mock<IFamilyService> FamilyService;

    [TestInitialize]
    public async Task SetupAsync()
    {
        World = await TestWorld.CreateAsync();
        Session = await World.CreateSessionAsync();
        FamilyService = World.Freeze<Mock<IFamilyService>>();
    }

    [TestMethod]
    public async Task OnlyTheHeadCanChangeATitle()
    {
        await new Spec("Only the head can change a title")
            .Given(TheCharacterIsAMember)
            .WhenAsync(ChangingATitle)
            .Then(NothingIsSaved)
            .ExecuteAsync();
    }

    private Task ChangingATitle() =>
        World.Create<FamilyTitlePacketHandler>().ExecuteAsync(new FamilyTitlePacket { ... }, Session);
}
```

## Parallel and in any order

Every test project runs its test methods in parallel
(`[assembly: Parallelize(Scope = ExecutionScope.MethodLevel)]`), and CI shuffles their order on
every run. MSTest makes a new instance of the class for each test method, so instance fields set
in `[TestInitialize]` are safe; a `static` field that a test writes is not. Process-wide state
such as `Console.Error`, `Environment.ExitCode` or the current directory has to be passed in
instead of being set by the test. When CI fails in an order you cannot reproduce, the Test step
prints the seed it shuffled with:

```
dotnet test test/NosCore.GameObject.Tests -- MSTest.RandomizeTestOrder=true MSTest.RandomTestOrderSeed=<seed>
```

## Building the class under test

`World.Create<T>()` builds any handler or service. Its constructor arguments come from these
places:

| Argument | What it gets |
|---|---|
| Clock, session registry, localizers, `IOptions<WorldConfiguration>` | The world's own, so `World.Clock.Advance(...)` is seen by the handler |
| A NosCore.Algorithm formula (`IExperienceService`, `IHpService`, ...) | The real formula |
| Map services, the item generator, the NPC dialog service | The world's real ones |
| `IDao<AccountDto>`, `IDao<CharacterDto>` and the other DAOs listed on `TestWorld` | A DAO on the world's in-memory database |
| `List<ItemDto>` | `World.ItemList`, the items every session can hold |
| `IIdService<T>` | A real one starting at 1 |
| Any other interface | A Moq mock that returns null, zero or an empty collection |
| Any other `List<T>` or array | Empty |

To set up or verify a dependency, freeze it **before** calling `Create`:

```csharp
var bazaar = World.Freeze<Mock<IBazaarHub>>();
bazaar.Setup(s => s.AddBazaarAsync(It.IsAny<BazaarRequest>())).ReturnsAsync(LanguageKey.OBJECT_IN_BAZAAR);
var handler = World.Create<CRegPacketHandler>();
```

A frozen mock also replaces anything the world had registered for that interface. Freezing
`Mock<ISessionRegistry>` replaces the real registry, for example.

Other ways to control a dependency:

- `World.UseReal<IFamilyManagementService, FamilyManagementService>()` uses the real
  implementation, which is itself built from the world.
- `World.Inject(instance)` hands over a specific object, such as a list of items or skills.

## Asserting on a packet

Compare a packet's values, not its serialized line. The wire format belongs to `NosCore.Packets`,
which tests it there. `PacketAssert.AreEqual` compares every `[PacketIndex]` field, including
sub-packets and lists, and names each field that differs:

```csharp
PacketAssert.AreEqual(new EInfoShellPacket
{
    ItemVNum = 565,
    ShellOptionCount = 1,
    ShellOptions = [new EInfoShellOptionSubPacket { Level = 1, Type = 1, Value = 50 }],
}, packet);
```

When only one field matters to the test, assert on that property directly.

## Sessions and players

- `World.CreateSessionAsync()` creates an account and a character, puts them on map 0 and
  returns the `ClientSession`. `session.Character` is the player entity.
- `session.LastPackets` holds what the server sent to that session.
- `session.World()` gets back to the world from a BDD step that only has the session.

## Without a world

A test that needs no session, map or database can use `new NosCoreFixture()` directly. It
follows the same rules. `TestLocalizers.Log` and `TestLocalizers.Game` echo the key they are
asked for.

## On PostgreSQL

The in-memory database has no foreign keys, unique indexes or transactions, so a write it accepts
can be one PostgreSQL refuses, and a rolled-back `IDaoTransactionScope` keeps its rows.
`NosCore.Persistence.Tests` runs what depends on those against a real database:

```csharp
[TestInitialize]
public async Task SetupAsync()
{
    _database = await PostgresDatabase.CreateAsync();
    World = await TestWorld.CreateAsync(_database);
}

[TestCleanup]
public async Task CleanupAsync()
{
    if (_database is { } database)
    {
        await database.DisposeAsync();
    }
}
```

`PostgresDatabase.CreateAsync()` creates a database of its own, applies every migration, and
drops it on dispose; `CreateEmptyAsync()` skips the migrations. The world stores its maps, items
and NPC there before anything else, so rows pointing at them pass the foreign keys; anything else
a row points at, such as a skill, the test stores itself. It needs the same PostgreSQL as the
end-to-end scenarios below, and without one reports its tests as not run unless
`NOSCORE_E2E_REQUIRED=true`.

## End-to-end scenarios

`NosCore.EndToEnd.Tests` starts the real master, login and world servers and talks to them
over sockets the way the game client does. Nothing is mocked: a scenario covers the path from
the socket through the decoder, the session, the handler and the service back to what the other
player receives.

```csharp
[TestMethod]
public async Task AStepIsSeenByTheOtherPlayer()
{
    await using var bob = await Harness.EnterAsync("Bob", x: 82, y: 116);
    await using var alice = await Harness.EnterAsync("Alice", x: 80, y: 116);

    await alice.WalkAsync(81, 117);

    var step = await bob.ExpectAsync<MovePacket>(
        p => p.VisualType == VisualType.Player && p.VisualEntityId == alice.CharacterId, "mv for Alice");
    PacketAssert.AreEqual(new MovePacket
    {
        VisualType = VisualType.Player,
        VisualEntityId = alice.CharacterId,
        MapX = 81,
        MapY = 117,
        Speed = (byte)alice.Speed,
    }, step);
}
```

What it needs and does:

- **A PostgreSQL**, on `localhost` with `postgres` / `password` or wherever `DB_HOST`,
  `DB_USER` and `DB_PASSWORD` point. Without one the scenarios report themselves as not run.
  Set `NOSCORE_E2E_REQUIRED=true` to make that a failure instead, as CI does.
- **The built servers.** Build the solution first; the servers are started from
  `build/net11.0` on free ports, with a copy of `configuration/`.
- **Its own database**, created for the run, migrated, seeded by `WorldData` and dropped at
  the end. No client files are involved: the world is two open maps joined by portals, a
  miniland, a shopkeeper with one item to sell, a broker to open the bazaar with, a chest and
  a weapon to hand out, and what a new adventurer is given. Add to `WorldData` what a new
  scenario needs; static data is read when the servers start.

Writing one:

- `Harness.EnterAsync("Name", map, x, y)` adds a character on an account of its own and brings
  it into the world. Every scenario makes its own characters, so scenarios never share one.
- Packets are objects both ways, never text. `client.SendAsync(packet)` sends a typed client
  packet. `client.ExpectAsync<T>(match, description)` returns the next server packet of that
  type that matches, and fails the test with the last packets received when none comes. Each
  `ExpectAsync` starts after the packet the previous one returned, so a chain of them also
  asserts the order. Compare what came with `PacketAssert`.
- When two packets answer one action and their order is not the point, take
  `var mark = client.Mark()` before the action and use `client.ExpectSinceAsync<T>(mark, ...)`.
- To assert that something is not sent, take a mark before the action and check
  `await client.NoneSinceAsync<T>(mark, match, TimeSpan.FromSeconds(1))`.
- A line the client cannot decode arrives as an `UndecodedPacket`. Fix the packet class in
  `NosCore.Packets` rather than matching the text.
- `Harness.GiveAsync(player, vnum, amount)` puts items in a bag before the character enters;
  `configure: c => c.Gold = 1000` on `EnterAsync` or `AddPlayerAsync` sets anything on the row.
- `Harness.GivePetAsync(player)` gives a character a pet that is in its team when it enters.
- `Harness.AddFamilyAsync(head, members...)` stores a family before its members enter, for
  scenarios that are not about founding one.
- `Harness.ComeBackAsync(player)` brings a character that has just left into the world again,
  once its account is let in.
- `Harness.StoredAsync(characterId)` and `Harness.Database.CreateContext()` read what was
  stored.
- A failing start prints the server's last lines, and an expectation that times out adds the
  world servers' error lines to its message. When the server closed the client's connection
  the message also carries the world servers' last lines at every level and any server that
  has stopped, with its exit code.

The stack has two channels and the Act 4 channel: three world servers on one master and one
login server. `Harness.EnterAsync(..., channel: 1)` puts a character on the second channel, and
`Harness.Stack.Act4Port` is where the ship and Glacernon's NPCs send players.

Every world in the stack is started with `TestClock: true`, so a scenario that waits for a
schedule (a ship sailing, an event's countdown, a buff running out) does not wait in real time.
`await Harness.Stack.AdvanceClockAsync(channel, TimeSpan.FromMinutes(25))` moves that channel's
clock forward, with every timer and countdown on it, and returns the time the channel reads
afterwards. The flag is off by default and is meant for tests only: a world started with it reads
`advance 00:25:00` on its standard input and logs the new time. Move the second channel's clock
(`ArenaTests.OwnClock`), not the first's: nothing moves the clock back or the master server's with it,
so every later scenario on that channel sees the two disagree.

The servers are shared by the whole run, so a scenario must not depend on being alone on a
map: assert on packets about its own characters.

### Everyone comes back to the same windows

After every scenario that passes, `ComingBackCheck` logs its players in again and compares what each client shows with
what it showed when it left: the bag, the skills, the stats, the pets, the quests and so on. A difference fails the
scenario. It is a window nobody refreshed while the character played, or something that was not stored.

A new packet sent at login is compared by itself. One that rightly differs, such as a line of chat or the players
around, joins `NotCompared` with its reason; a single field joins `Passing` in `ClientScreen`. Players who leave from
Act 4, from a server of the scenario's own or without closing their client are not compared, nor is one whose server no
longer answers. Two groups of windows need a test of their own:

- the family's windows and the quick bar, which are never compared;
- the skills, stats, speed, level and pet skill bar of a player who leaves mounted or as a specialist, because the
  logout ends both.

### Comparing NosCore's replies with the official server's

Captures of the official server hold player names, so they stay on the PC that made them and this
check runs only there. Record what the scenarios exchange, then compare:

```bash
NOSCORE_E2E_RECORD_TO=/tmp/recorded dotnet test test/NosCore.EndToEnd.Tests
dotnet run --project tools/NosCore.ReplyComparison -- <captures folder> /tmp/recorded replies.md
```

For every client action the report lists the packets one server sends in the second after it and
the other never does, replies that come in another order, after another delay or with another
number in a field, and the actions no scenario covers with their usual replies. It names packets by their header and
the client text they show, and holds no names or ids. A line is something to look at rather than
a defect: the scenario may have played a different case of the same action.
