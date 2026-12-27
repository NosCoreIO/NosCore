//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Event;
using NosCore.Packets.ClientPackets.SheepFarm;
using NosCore.Packets.ServerPackets.SheepFarm;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using EventPacket = NosCore.Data.CommandPackets.EventPacket;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    // The Sheep Farm raid asks who joins; a player who says yes is taken to the farm when the sign-up closes
    // and catches sheep there once the wait is over.
    [TestClass]
    public class SheepFarmTests
    {
        private const int Channel = ArenaTests.OwnClock;
        private static readonly TimeSpan SignUp = TimeSpan.FromSeconds(29);
        private static readonly TimeSpan Wait = TimeSpan.FromSeconds(40);

        [TestMethod]
        public async Task APlayerWhoSaysYesAndReconnectsIsTakenToTheFarmAndCatchesASheepThere()
        {
            var player = await Harness.AddPlayerAsync("Shepherd", authority: AuthorityType.GameMaster);
            await using var before = await Harness.EnterAsync(player, Channel);
            var latecomer = await Harness.AddPlayerAsync("Latecomer");
            await using var late = await Harness.EnterAsync(latecomer, Channel);
            var started = before.Mark();
            await before.SendAsync(new EventPacket { EventType = EventType.SheepFarm });
            await before.ExpectSinceAsync<MsgiPacket>(started, p => p.Type == MessageType.EventRegistration
                && p.Message == Game18NConstString.CanNowRegisterForTheSheepFarmRaid, "the call to register");
            await before.ExpectSinceAsync<QnamliPacket>(started, q => q.Question == Game18NConstString.WantToJoinTheSheepFarmRaid,
                "the question");

            await before.SendAsync(new NosCore.Packets.ClientPackets.UI.GuriPacket { Type = GuriPacketType.SheepFarmJoin });
            await before.ExpectSinceAsync<BSInfoPacket>(started, null, "the wait window");
            var lateStarted = late.Mark();
            await late.SendAsync(new NosCore.Packets.ClientPackets.UI.GuriPacket { Type = GuriPacketType.SheepFarmJoin });
            await late.ExpectSinceAsync<BSInfoPacket>(lateStarted, null, "the wait window of the one who will be loading");
            await late.LoseConnectionAsync();
            await before.HandledAsync();
            await before.LoseConnectionAsync();
            await using var client = await Harness.ComeBackAsync(player, Channel);
            await using var loading = await Harness.ComeBackLoadingAsync(latecomer, Channel);
            var closed = client.Mark();
            await Harness.Stack.AdvanceClockAsync(Channel, SignUp + TimeSpan.FromSeconds(1));
            var arrived = await client.ExpectSinceAsync<AtPacket>(closed, p => p.MapId == WorldData.SheepFarm, "the player on the farm",
                TimeSpan.FromSeconds(20));
            await client.ExpectSinceAsync<SrlstPacket>(closed, p => p.Type == SrlstType.Open, "the ranking opened");

            var entered = await loading.FinishLoadingAsync();
            Assert.AreEqual(WorldData.Town, entered.OfType<CMapPacket>().First().Id, "a player who was still loading stays where they were");

            // The farm's script starts once the player has finished entering, so the last seconds are stepped
            // until the catching opens rather than assumed to be enough.
            await Harness.Stack.AdvanceClockAsync(Channel, Wait - TimeSpan.FromSeconds(1));
            for (var steps = 0; steps < 30 && await client.NoneSinceAsync<ShOpenPacket>(closed, null, TimeSpan.FromMilliseconds(500)); steps++)
            {
                await Harness.Stack.AdvanceClockAsync(Channel, TimeSpan.FromSeconds(1));
            }

            await client.ExpectSinceAsync<ShOpenPacket>(closed, null, "the catching opened");
            var sheep = client.Since<InPacket>(closed)
                .Where(p => p.VisualType == VisualType.Monster && p.VNum == WorldData.Sheep.ToString())
                .MinBy(p => Math.Max(Math.Abs(p.PositionX - arrived.PositionX), Math.Abs(p.PositionY - arrived.PositionY)));
            Assert.IsNotNull(sheep, "a sheep on the farm");
            Assert.AreEqual((byte)2, sheep.Direction);
            Assert.AreEqual(SpawnEffectType.NoEffect, sheep.InNonPlayerSubPacket?.SpawnEffect);
            Assert.IsFalse(sheep.InNonPlayerSubPacket?.IsRaidTarget);
            var selected = client.Mark();
            await client.SendAsync(new NcifPacket { Type = VisualType.Monster, TargetId = sheep.VisualId });
            await client.ExpectSinceAsync<StPacket>(selected, p => p.VisualId == sheep.VisualId, "the selected sheep's state");

            await Steps.WalkToAsync(client, arrived.PositionX, arrived.PositionY, sheep.PositionX, sheep.PositionY);
            var caught = client.Mark();
            await client.SendAsync(new ShPacket { TargetVisualType = VisualType.Monster, TargetId = sheep.VisualId });

            var score = await client.ExpectSinceAsync<SrlstPacket>(caught, p => p.Type == SrlstType.Score, "the catch on the ranking");
            Assert.AreEqual((5, 1, 0), (score.Score, score.Sheep, score.Kills));
            await client.ExpectSinceAsync<ShClosePacket>(caught, null, "the catching closed for the player");
        }
    }
}
