//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations.Interaction;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Event;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.ClientPackets.Player;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class DragonveilRevivalTests
    {
        private static readonly NrunPacket Button = new()
        {
            Runner = NrunRunnerType.SetPlaceOfRevival, Type = 0, VisualType = VisualType.Npc, VisualId = WorldData.Enrico
        };

        private static async Task<List<Respawn>> PlacesOfRevivalAsync(Player player)
        {
            await using var context = Harness.Database.CreateContext();
            return await context.Set<Respawn>().AsNoTracking().Where(r => r.CharacterId == player.CharacterId).ToListAsync();
        }

        private static async Task SetThePlaceOfRevivalAsync(Player player)
        {
            await using var client = Harness.Client(player);
            await client.EnterWorldAsync(player.Slot);
            await client.SendAsync(new RequestNpcPacket { Type = VisualType.Npc, TargetId = WorldData.Enrico });
            await client.ExpectAsync<NpcReqPacket>(p => p.TargetId == WorldData.Enrico, "the captain's dialog");
            var asked = client.Mark();
            await client.SendAsync(Button);
            await client.ExpectSinceAsync<QnaPacket>(asked, null, "the question");
            await client.SendAsync(Button);
            await client.ExpectSinceAsync<MsgiPacket>(asked, p => p.Message == Game18NConstString.RevivalPlaceChanged, "the place being set");
        }

        private static async Task MoveToTheSkytrailAsync(Player player)
        {
            await using var context = Harness.Database.CreateContext();
            var stored = await context.Set<Character>().SingleAsync(c => c.CharacterId == player.CharacterId);
            (stored.MapId, stored.MapX, stored.MapY, stored.Hp) = (WorldData.Skytrail, 20, 21, 1);
            await context.SaveChangesAsync();
        }

        [TestMethod]
        public async Task DyingInActEightLeadsBackToTheCaptainWhoSetThePlace()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Dragonveil, WorldData.EnricoX, WorldData.EnricoY + 1);
            await SetThePlaceOfRevivalAsync(player);
            var waited = Stopwatch.StartNew();
            while ((await PlacesOfRevivalAsync(player)).Count == 0 && waited.Elapsed < TimeSpan.FromSeconds(15))
            {
                await Task.Delay(250);
            }

            var place = (await PlacesOfRevivalAsync(player)).Single();
            Assert.AreEqual((RespawnType.DefaultAct8, WorldData.Dragonveil, WorldData.EnricoX, WorldData.EnricoY),
                (place.RespawnMapTypeId, place.MapId, place.X, place.Y), "only the place of Act 8 is set");

            await MoveToTheSkytrailAsync(player);
            await using var alice = await Harness.ComeBackAsync(player);
            var died = alice.Mark();
            await Steps.HitUntilAsync(alice, alice, WorldData.SkytrailBiter, hit => hit.Damage != 0);
            await alice.ExpectSinceAsync<DlgiPacket>(died, p => p.NoPacket is RevivalPacket { Type: RevivalType.AtSavePoint },
                "the question how to revive", TimeSpan.FromSeconds(20));

            await alice.SendAsync(new RevivalPacket { Type = RevivalType.AtSavePoint });

            await alice.ExpectSinceAsync<CMapPacket>(died, p => p is { Id: WorldData.Dragonveil, IsEntering: true }, "the captain's map");
        }

        [TestMethod]
        public async Task TheFallenStandUpOnOpenGroundWhenWallsSurroundTheirPlaceOfRevival()
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Skytrail, 40, 40, authority: AuthorityType.GameMaster);
            await using (var context = Harness.Database.CreateContext())
            {
                context.Add(new Respawn
                {
                    CharacterId = player.CharacterId, RespawnMapTypeId = RespawnType.DefaultAct8, MapId = WorldData.WalledMap,
                    X = WorldData.OpenCellX - 2, Y = WorldData.OpenCellY + 1
                });
                await context.SaveChangesAsync();
            }

            await using var alice = await Harness.EnterAsync(player);
            var died = alice.Mark();
            await alice.SendAsync(new KillPacket());
            await alice.ExpectSinceAsync<DlgiPacket>(died, p => p.NoPacket is RevivalPacket { Type: RevivalType.AtSavePoint },
                "the question how to revive", TimeSpan.FromSeconds(20));

            await alice.SendAsync(new RevivalPacket { Type = RevivalType.AtSavePoint });

            await OnTheOpenCellAsync(alice, died);
        }

        [TestMethod]
        public async Task ACharacterSavedInsideAWallComesBackBesideIt()
        {
            await using var alice = await Harness.EnterAsync("Alice", WorldData.WalledMap, WorldData.OpenCellX + 3, WorldData.OpenCellY - 4);

            await OnTheOpenCellAsync(alice, 0);
        }

        private static async Task OnTheOpenCellAsync(TestClient client, int since)
        {
            var at = await client.ExpectSinceAsync<AtPacket>(since, p => p.MapId == WorldData.WalledMap, "the walled map");
            Assert.AreEqual((WorldData.OpenCellX, WorldData.OpenCellY), (at.PositionX, at.PositionY), "the only cell without a wall");
        }
    }
}
