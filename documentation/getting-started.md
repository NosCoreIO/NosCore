# Getting started

From a fresh clone to a character walking around on your own machine. The steps below were run
on Ubuntu 24.04 with PostgreSQL 16; the commands are the same on Windows and macOS apart from
how PostgreSQL is installed.

Nothing here needs configuration: every default in `configuration/` points at `localhost`.

## What you need

- The [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0).
- PostgreSQL, reachable on `localhost:5432` with the user `postgres` and the password `password`.
  To use other values, set `DB_HOST`, `DB_USER` and `DB_PASSWORD` in the environment of every
  process below. A fresh Linux install has no password on that user; give it one with
  `sudo -u postgres psql -c "ALTER USER postgres PASSWORD 'password';"`.
  Its default of 100 connections is enough to play alone. With a few dozen players over several
  channels the servers use more, so raise it with
  `sudo -u postgres psql -c "ALTER SYSTEM SET max_connections = 300;"` and restart PostgreSQL.
- A NosTale client installed, to play with. The browser client of step 5 downloads its own and also runs on
  Linux.

## 1. Get the game data

The server reads its items, monsters, maps, skills and quests from the client's own data files.
[NosCore.ParserInputGenerator](https://github.com/NosCoreIO/NosCore.ParserInputGenerator)
downloads those archives and unpacks them into the layout the parser reads:

```bash
git clone https://github.com/NosCoreIO/NosCore.ParserInputGenerator
```

```bash
cd NosCore.ParserInputGenerator
```

```bash
dotnet build
```

```bash
cd build/net11.0
```

```bash
dotnet NosCore.ParserInputGenerator.Launcher.dll
```

The result is `NosCore.ParserInputGenerator/build/net11.0/output/parser`: the `.dat` files, one `_code_<language>_*.txt` per
language, and a `map` folder.

The parser also needs a file the client does not contain: **`packet.txt`**, a record of what the
client and server exchange. Portals, monster and NPC positions, shops and teleporters exist only in those
packets, so the file has to be recorded while playing on a server that already has them: walk
through the maps you want filled and open the shops you want stocked.
Open every shop tab and wait for its items before choosing the next one. Keep the client's
`shopping` request with the server's `n_inv` reply. Only the request identifies the tab.
To correct a missing tab, append a complete visit with both directions to the full `packet.txt`
and rerun the parser. The import replaces the stock of every NPC shown.

The parser reads exactly one such file, named `packet.txt`, in the plain format: one packet per
line, starting with its header (`in 3 ...`, `at ...`), with no timestamp, direction or session
marker in front of it. The recording player's id may be written as `MyIdPlayer`. Several recordings
can be joined into the one file; the parser recognises the same NPC or monster seen again under a
new id. Lines it cannot read are counted and skipped, so a capture in another layout fills nothing.

Put the file in the same `parser` folder. Without it the parser warns and the maps get no
monsters, NPCs, portals or shops; with a short one the maps that were not visited are empty.

## 2. Build

From the root of the NosCore clone:

```bash
dotnet build NosCore.sln
```

Everything lands in `build/net11.0`. The servers find `configuration/` relative to that folder,
so start them from there.

## 3. Fill the database

```bash
cd build/net11.0
```

```bash
dotnet NosCore.Parser.dll --folder /path/to/output/parser
```

The parser creates the `noscore` database if it is missing, applies every migration, and
imports the data. It takes about a minute. Run it again after pulling: the servers do not
migrate, and each of them stops with "The database is N migrations behind this build" when it
meets an older schema. A change to what the parser imports needs the same run and has no
such message. Running it again on a database it already filled is safe: it updates the game
data in place. The current client data has no Russian language files, so the parser warns that each
`_code_ru_*.txt` is missing and leaves those texts untranslated; that is expected.

It also creates two accounts, both with the password `test`:

| Account | Role |
|---|---|
| `admin` | game master: can use the `$` commands (`$Help` lists them) |
| `test` | ordinary player |

A game master who still has that password can only sign in from the same computer or local
network. To give an account another password, store its SHA-512 in hexadecimal in the `Password`
column of `Account`; the server replaces it with a salted hash at the next sign-in.

Without `--folder` the parser asks for the folder and for each import in turn.

## 4. Start the servers

Each in its own terminal, from `build/net11.0`, in this order. This is the normal way to run
NosCore; no configuration file needs editing first:

```bash
dotnet NosCore.MasterServer.dll
```

```bash
dotnet NosCore.LoginServer.dll
```

```bash
dotnet NosCore.WorldServer.dll
```

Wait for each server before starting the next one. The startup messages follow each server's
`Language` setting. With the default English settings the master and world write
`Successfully Loaded!` and the login server writes `Listening Port 4000`.

The messages can appear before the ports open. For each server, check its terminal for
startup errors and confirm that the process you just started owns the listening port.
An older instance can still answer a health check after a replacement failed to start.
On Windows, run `Get-NetTCPConnection -State Listen -LocalPort 5000` in PowerShell and
compare `OwningProcess` with the new process ID. On Linux, `ss -ltnp` lists the listeners
and their process IDs for processes you can inspect. Use your configured ports in place
of the defaults below.

For both health checks below, use `curl.exe` in Windows PowerShell to avoid its `curl` alias.
The `-i` option shows the HTTP status line.

Before starting login, check that `curl -fi http://localhost:5000/health/ready` returns
HTTP 200 from the master. Check the login listener on 4000 and the world listener on 1337.
A listening port alone does not confirm registration with the master.

To reach Glacernon on a channel of its own, as the game does, start a second world as the Act 4
channel. It stays out of the channel list; the ship and Glacernon's NPCs move players to it and back.

```bash
ACT4_CHANNEL=true WORLD_PORT=1338 dotnet NosCore.WorldServer.dll
```

(`scripts\Act4WorldServer.cmd` on Windows.) Without it, Glacernon is played on the ordinary channel.

| Server | Listens on | What it does |
|---|---|---|
| Master | 5000 (HTTP) | the one authority for everything shared between channels |
| Login | 4000 | account check and channel list |
| World | 1337 | one game channel |
| World (`ACT4_CHANNEL=true`) | 1338 (`WORLD_PORT`) | optional: the Act 4 channel |
| WebApi | 8080 (`API_PORT`) | optional: account login for the browser client and the launcher |

`dotnet NosCore.WebApi.dll` is only needed for clients that log in through the browser client of step 5 or
[NosCore.Launcher](https://github.com/NosCoreIO/NosCore.Launcher), which is not released yet.
Before using WebApi, confirm that the new process owns the API port, then check that
`curl -fi http://localhost:8080/health/ready` returns HTTP 200.

It also serves the player action log (trades, shops, bazaar, drops, parcels, upgrades, warehouse
moves and GM commands) to accounts of game master rank and above. Sign in, then send the token:

```bash
TOKEN=$(curl -s localhost:8080/api/v1/auth/sessions -H 'Content-Type: application/json' \
  -d '{"identity":"admin","password":"test","gfLang":"EN","locale":"en-GB"}' | jq -r .token)
curl -s -H "Authorization: Bearer $TOKEN" \
  'localhost:8080/api/v1/player-actions?characterName=Tester&from=2026-12-01T00:00:00Z&type=TradeItemGiven&type=TradeGoldGiven'
```

Every filter is optional: `characterId` or `characterName` (rows the character recorded and rows
naming them as the other party), `from` and `to` (`to` is exclusive), `type` (repeat it for several
actions), `itemVNum`, `itemInstanceId` (follows one item from owner to owner), `skip` and `take`
(100 by default, at most 1000). Rows come newest first. The rank is read from the account on every
request, so a demoted account loses access at once.

Stop the world server with Ctrl+C rather than killing it: it saves its characters on the way
out.

Once the database is filled, `dotnet run --project src/NosCore.DevHost` from the root of the
clone can also build and start the master, the login server, the world and the Act 4 world in one
terminal, if you prefer.

## 5. Connect a client

The client has the official login server's address built in, so it needs a copy that points
at yours. The Client Creator in
[NosCore.DeveloperTools](https://github.com/NosCoreIO/NosCore.DeveloperTools) makes one from
`NostaleClientX.exe`: give it the address `127.0.0.1` and an output name, and put the result
in the game folder. Started without arguments, that copy opens the account and password login.

Log in as `admin` / `test`, pick the server and the channel, create a character and press
Start.

On Linux, or to play in a browser, use [NosCore.ClientLab](https://github.com/NosCoreIO/NosCore.ClientLab). Start
the web API of step 4 as well, since this client signs in through it, then follow
[Preparing a game without the window](https://github.com/NosCoreIO/NosCore.ClientLab/blob/main/docs/BROWSER-AUTOMATION.md#preparing-a-game-without-the-window---prepare):
`--prepare` downloads the client (8 GB) and compiles it for the browser, and `--serve --user admin --password test`
prints the address to open.

## With Docker instead

`docker-compose.yml` builds the servers and the parser into containers, with PostgreSQL in a
container of its own. Docker replaces the PostgreSQL install and steps 2 to 4, but not the game
data of step 1, which still needs the .NET SDK, or the client of step 5.

From the root of the clone, put the parser input of step 1 in a folder named `dats` (the parser
container reads `./dats`):

```bash
mv /path/to/output/parser dats
```

Docker publishes the login and world ports on all the network interfaces of the machine; the
database and the master are reachable from the machine itself only. The database password is in
`docker-compose.yml` for everyone to read, so keep it that way.

Build the images, start the database, then run the parser once in its container:

```bash
docker compose --profile tools build
```

```bash
docker compose up -d --wait db
```

```bash
docker compose run --rm parser
```

It ends with `Parsing done!`. Then start the servers; `--wait` returns once each reports healthy:

```bash
docker compose up -d --wait
```

The same ports as in step 4 are published, the Act 4 channel included but not the web API, which has no
container, and the accounts are the ones of step 3. The database keeps its data in `./postgres17`. `docker compose
logs -f world` follows a server's log, and `docker compose down` stops them all; the world saves
its characters on the way out. After pulling, run the `build` and `parser` commands again before
`up`.

On Windows, `scripts\Docker - Parser.cmd` builds the parser image, starts the database and runs the
parser; `scripts\Docker - All.cmd` then builds and starts the servers in the foreground.

The `Docker smoke` workflow runs these commands every night, so a change that breaks them shows
up there.

## Running the tests

```bash
dotnet test NosCore.sln
```

The unit tests use an in-memory database and need none of the above. The end-to-end scenarios
(`test/NosCore.EndToEnd.Tests`) start the three servers against a database of their own; they
need the PostgreSQL from above and report themselves as not run without it.

## When something does not work

- **A server stops with "The database is N migrations behind this build".** The schema is
  older than the code. Run the parser again.
- **"PostgreSQL cannot be used".** The text in brackets is PostgreSQL's own reason. `Failed to connect` means
  it is not running on `DB_HOST`; `password authentication failed` means `DB_USER` and `DB_PASSWORD` are not
  the ones it knows.
- **"Port N cannot be opened".** The server is already running, or another program uses the port. macOS
  itself holds port 5000 while AirPlay Receiver is on. Stop the other one, or set the variable the message names
  (`MASTER_PORT`, `LOGIN_PORT`, `WORLD_PORT` or `API_PORT`).
- **The parser stops with "The database predates the migration baseline".** The migrations were
  squashed into one baseline after this database was last updated. Run the parser of a build from
  before the baseline (commit `7aef79a02` for the first baseline) on it once, then this one.
- **The maps have no monsters or NPCs.** `packet.txt` was missing from the folder given to
  `--folder`; the parser said so when it ran.
- **"Already connected" at login.** The world server still holds the account's last session.
  It lets go when that connection closes; restarting the world server always clears it.
- **`MSB3026` or `MSB3027` during a build.** A running server holds the files being replaced.
  Stop the servers and build again.
- **A server is slow or stalls.** [observability.md](observability.md) shows how to watch its
  packet, map tick, save and master request timings while it runs.
