<!-- claude-projects-attribution: {"github_login":"erwan-joly"} -->
_Requested by **Erwan** · [project thread](https://claude.ai/code/project/chan_01XzuZn2QdLUPk6NnkwswmAJ?thread=cmsg_01XzuZn2QdLUPk6NnkwswmAJJS45E2XB32mTFX3qPoxUDE)_

Part of #2799

## What was left

#3692 already turned `TestHelpers` into a per-test `TestWorld`, removed the static logger mocks and split CI into one lane per project. What remained on #2799:

- Test classes ran in parallel, but the methods inside a class did not. `NosCore.Instances.Tests` has only four classes, so it used four workers out of sixteen.
- `NosCore.Persistence.Tests` ran sequentially, although each test already creates and drops its own PostgreSQL database.
- `ProcessBoundaryTests` was `[DoNotParallelize]` because it swapped `Console.Error` and read `Environment.ExitCode`, both process-wide.
- No run used a randomized order.

## What changes

- **Method-level parallelism** in every unit test project: Core, Database, GameObject, Instances, PacketHandlers, Parser, Persistence and WebApi. MSTest makes a new class instance per test method, so the instance fields set in `[TestInitialize]` stay per test. I checked the remaining static fields in the tests: they are read-only data, an `Interlocked` id counter, or a probe that only one test touches.
- **`ProcessBoundary`** gets an overload that takes the error `TextWriter` and returns the exit code. The existing overload writes to `Console.Error`, sets `Environment.ExitCode` from the result, and holds the console as before. The tests use the new overload, so `[DoNotParallelize]` is removed. The four servers' entry points are unchanged.
- **Randomized order in CI.** The Test step picks a seed, prints it and passes `MSTest.RandomizeTestOrder=true MSTest.RandomTestOrderSeed=<seed>`. The MSTest 4.5 adapter has this built in. `test/README.md` explains how to replay a failing order.
- The `NosCore.Tests.Shared` lane is removed from the matrix. It holds no tests, so it built and reported zero every time.

## Timings

Local, 16 cores, `dotnet test --no-build`, wall clock including host start:

| Project | Tests | Before (class level) | After (method level) |
|---|---|---|---|
| Instances | 348 | 54.7 s | 16.0–18.1 s |
| Persistence | 16 | 66.6 s (sequential) | 26.1–30.5 s |
| WebApi | 18 | 21.9 s | 5.3–5.6 s |
| Parser | 481 | 15.8 s | 4.8–5.0 s |
| Database | 16 | 9.5 s | 3.2–3.5 s |
| Core | 54 | 5.1 s | 2.0–2.1 s |
| PacketHandlers | 1154 | 45.9 s | 41.2–41.8 s |
| GameObject | 3491 | 88.3 s | 81.4–91.2 s |

The first run of each project is excluded from the ranges because it includes the cold JIT. Some GameObject runs shared the machine with other builds, which explains the slower ones.

GameObject and PacketHandlers barely change because they were already CPU-bound. The trx shows 1,276 s of test time in about 80 s of wall time, so sixteen workers were already busy. A further speedup needs a cheaper `TestWorld` per test (in-memory database and map loading), not more parallelism. On the 4-core CI runners, the lanes that gain are Instances and Persistence.

## Verification

- Each of the eight projects passed five times in a row with method-level parallelism, then three more times with a random order, with a new seed each run. There were no failures.
- Build: 0 warnings, 0 errors.

## Not in this PR

- `NosCore.EndToEnd.Tests` still runs sequentially within each shard. Its `Harness` keeps one static server stack and database per process by design, and the four shards already run in parallel (#3791).
- A cheaper `TestWorld`, for the two CPU-bound suites.

## Client check

The only non-test change is `ProcessBoundary`, which every server's entry point goes through. Both builds were started from the same database, character and map, and logged in with the browser client.

| master | this branch |
|---|---|
| ![master](./master-world.png) | ![branch](./branch-world.png) |

Both reach Chicken Farm Path with the Tester character, HP 2230/2230 and MP 1027/1065, so the servers start and accept a login the same way.

With PostgreSQL stopped, the login server from both builds prints the same single line and exits with code 1:

```
The database cannot be read (Failed to connect to 127.0.0.1:5432). Run the parser to create it, then start the server again.
```


🤖 Generated with [Claude Code](https://claude.com/claude-code)