//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Core.Time;
using NosCore.Packets.Enumerations;
using NosCore.Data.Enumerations;
using NosCore.Database;
using NosCore.Database.Entities;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Infrastructure
{
    // One database and one set of servers for the whole test run. Starting them takes longer
    // than every scenario together, so scenarios share them and keep to their own characters.
    [TestClass]
    public static class Harness
    {
        private static TestDatabase? _database;
        private static ServerStack? _stack;
        private static string? _unavailable;
        private static int _players;
        private static int _families;

        // The running servers. A test that needs them and cannot have them is reported as not
        // run rather than failed: without a PostgreSQL to reach there is nothing to test.
        public static ServerStack Stack
        {
            get
            {
                if (_stack == null)
                {
                    Assert.Inconclusive(_unavailable ?? "The servers were not started.");
                }

                return _stack;
            }
        }

        public static bool HasStarted => _stack != null;

        public static TestDatabase Database =>
            _database ?? throw new InvalidOperationException(_unavailable ?? "The database was not created.");

        // A new character on an account of its own, standing where the scenario wants it.
        public static async Task<Player> AddPlayerAsync(string name, short mapId = WorldData.Town, short x = 80, short y = 116,
            Action<Character>? configure = null, AuthorityType authority = AuthorityType.User)
        {
            _ = Stack;
            await using var context = Database.CreateContext();
            var unique = $"{name}{Interlocked.Increment(ref _players)}";
            return await WorldData.AddPlayerAsync(context, unique, mapId, x, y, configure, authority);
        }

        public static TestClient Client(Player player, string password = WorldData.Password, int channel = 0, BadLine? line = null) =>
            new(Stack.Host, Stack.LoginPort, player.Account, password, channel) { Line = line };

        // A new character, already in the world.
        public static async Task<TestClient> EnterAsync(string name, short mapId = WorldData.Town, short x = 80, short y = 116,
            Action<Character>? configure = null, int channel = 0)
        {
            var client = Client(await AddPlayerAsync(name, mapId, x, y, configure), channel: channel);
            try
            {
                await client.EnterWorldAsync(0);
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }

            return client;
        }

        public static async Task<TestClient> EnterAsync(Player player, int channel = 0)
        {
            var client = Client(player, channel: channel);
            try
            {
                await client.EnterWorldAsync(player.Slot);
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }

            return client;
        }

        // A character that has just left, in the world again: its account is refused until the
        // servers have let go of the session it had.
        public static Task<TestClient> ComeBackAsync(Player player, int channel = 0) =>
            ComeBackAsync(player, channel, client => client.EnterWorldAsync(player.Slot));

        // The same for one who has picked the character and is still loading.
        public static Task<TestClient> ComeBackLoadingAsync(Player player, int channel = 0) =>
            ComeBackAsync(player, channel, client => client.SelectAsync(player.Slot));

        private static Task<TestClient> ComeBackAsync(Player player, int channel, Func<TestClient, Task> enter) =>
            ComeBackAsync(() => Client(player, channel: channel), enter);

        public static async Task<TestClient> ComeBackAsync(Func<TestClient> client, Func<TestClient, Task> enter)
        {
            var waited = Stopwatch.StartNew();
            while (true)
            {
                var back = client();
                try
                {
                    await enter(back);
                    return back;
                }
                catch (Exception refused) when (refused is InvalidOperationException or TimeoutException
                    && waited.Elapsed < TimeSpan.FromSeconds(15))
                {
                    await back.DisposeAsync();
                    await Task.Delay(250);
                }
                catch
                {
                    await back.DisposeAsync();
                    throw;
                }
            }
        }

        // Puts items in a character's bag. Call it before the character enters the world.
        public static async Task GiveAsync(Player player, short vnum, short amount, short slot = 0,
            NoscorePocketType pocket = NoscorePocketType.Etc)
        {
            await using var context = Database.CreateContext();
            await WorldData.GiveAsync(context, player.CharacterId, vnum, amount, slot, pocket);
        }

        // Installs what the character holds of an item in its Miniland. Call it before the character enters the world.
        public static async Task InstallAsync(Player player, short vnum, short x, short y, byte level1Boxes = 0)
        {
            await using var context = Database.CreateContext();
            var item = await context.Set<InventoryItemInstance>()
                .SingleAsync(i => i.CharacterId == player.CharacterId && i.ItemInstance.ItemVNum == vnum);
            context.Add(new MinilandObject
            {
                MinilandObjectId = Guid.NewGuid(), InventoryItemInstanceId = item.Id, MapX = x, MapY = y, Level1BoxAmount = level1Boxes
            });
            await context.SaveChangesAsync();
        }

        // The same for one item with properties of its own, such as an upgraded weapon.
        public static async Task GiveAsync(Player player, ItemInstance item, NoscorePocketType pocket, short slot = 0)
        {
            await using var context = Database.CreateContext();
            await WorldData.GiveAsync(context, player.CharacterId, item, slot, pocket);
        }

        // Teaches a character a skill. Call it before the character enters the world.
        public static async Task TeachAsync(Player player, short skillVNum)
        {
            await using var context = Database.CreateContext();
            await WorldData.TeachAsync(context, player.CharacterId, skillVNum);
        }

        // Puts a buff on a character for that many seconds. Call it before the character enters the world.
        public static async Task GiveBuffAsync(Player player, short cardId, int seconds)
        {
            await using var context = Database.CreateContext();
            await WorldData.GiveBuffAsync(context, player.CharacterId, cardId, seconds);
        }

        // Fills a character's parcel box. Call it before the character enters the world.
        public static async Task FillParcelBoxAsync(Player player)
        {
            await using var context = Database.CreateContext();
            await WorldData.FillParcelBoxAsync(context, player.CharacterId);
        }

        // Makes the servers wait where they would next store the rows that the change touches, until the hold is
        // let go. The change itself is never kept.
        public static async Task<IAsyncDisposable> HoldAsync(Func<NosCoreContext, Task> change)
        {
            var context = Database.CreateContext();
            try
            {
                await context.Database.BeginTransactionAsync();
                await change(context);
                return context;
            }
            catch
            {
                await context.DisposeAsync();
                throw;
            }
        }

        // Gives a character a pet, in its team unless told otherwise. Call it before the character enters the world.
        public static async Task GivePetAsync(Player player, short vnum = WorldData.PetVNum, bool inTeam = true, byte level = 1,
            short loyalty = 1000)
        {
            await using var context = Database.CreateContext();
            await WorldData.GivePetAsync(context, player.CharacterId, vnum, inTeam, level, loyalty);
        }

        // Records a time-space as cleared by a character. Call it before the character enters the world.
        public static async Task CompleteTimeSpaceAsync(Player player, short timeSpaceId)
        {
            await using var context = Database.CreateContext();
            await WorldData.CompleteTimeSpaceAsync(context, player.CharacterId, timeSpaceId);
        }

        // Gives a character a quest in progress. Call it before the character enters the world.
        public static async Task GiveQuestAsync(Player player, short questId)
        {
            await using var context = Database.CreateContext();
            await WorldData.GiveQuestAsync(context, player.CharacterId, questId);
        }

        // Gives a character a partner in its team wearing a partner card. Call it before the character enters the world.
        public static async Task GivePartnerAsync(Player player, byte agility = 0,
            SpPartnerRank skillRank = SpPartnerRank.NotIdentifiedYet)
        {
            await using var context = Database.CreateContext();
            await WorldData.GivePartnerAsync(context, player.CharacterId, agility, skillRank);
        }

        // A family name no other scenario of the run uses.
        public static string FamilyName() =>
            $"Clan{Interlocked.Increment(ref _families)}x{Random.Shared.Next(100, 999)}";

        // A family that exists before its members enter the world. The first player is its head.
        public static Task<FoundedFamily> AddFamilyAsync(Player head, params Player[] members) =>
            AddFamilyAsync(null, head, members);

        public static async Task<FoundedFamily> AddFamilyAsync(Action<Family>? configure, Player head, params Player[] members)
        {
            await using var context = Database.CreateContext();
            return await WorldData.AddFamilyAsync(context, FamilyName(), configure, head, members);
        }

        // Moves a channel's clock to a few seconds after the next time it reads that hour, and returns the time it reads then.
        public static async Task<Instant> AdvanceToAsync(int channel, int hour)
        {
            var now = Instant.FromDateTimeOffset(await Stack.AdvanceClockAsync(channel, TimeSpan.Zero));
            var next = ServerCalendar.Local.Last(new LocalTime(hour, 0), now + Duration.FromHours(24)) + Duration.FromSeconds(5);
            return Instant.FromDateTimeOffset(await Stack.AdvanceClockAsync(channel, (next - now).ToTimeSpan()));
        }

        // The stored row of a character, as it is now.
        public static async Task<Character> StoredAsync(long characterId)
        {
            await using var context = Database.CreateContext();
            return await context.Set<Character>().AsNoTracking().SingleAsync(c => c.CharacterId == characterId);
        }

        [AssemblyInitialize]
        public static async Task StartAsync(TestContext _)
        {
            _database = await TestDatabase.TryCreateAsync();
            if (_database == null)
            {
                _unavailable = "No PostgreSQL answered on DB_HOST (default localhost) with DB_USER and DB_PASSWORD; " +
                    "the end-to-end scenarios need one.";
                if (string.Equals(Environment.GetEnvironmentVariable("NOSCORE_E2E_REQUIRED"), "true", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(_unavailable);
                }

                return;
            }

            await using (var context = _database.CreateContext())
            {
                await WorldData.SeedAsync(context);
            }

            _stack = await ServerStack.StartAsync(_database);
            var stack = _stack;
            TestClient.ServerDiagnosis = stack.Diagnose;
        }

        [AssemblyCleanup]
        public static async Task StopAsync()
        {
            if (_stack != null)
            {
                await _stack.DisposeAsync();
            }

            if (_database != null)
            {
                await _database.DisposeAsync();
            }
        }
    }
}
