//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.MiniMap;
using NosCore.Packets.ServerPackets.Npcs;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class MoritiusShipTests
    {
        private const int Channel = 0;

        [TestMethod]
        public async Task TheShipCountsDownAndLandsItsPassengerAtPortMoritius()
        {
            var player = await Harness.AddPlayerAsync("Alice", x: WorldData.MerchantX - 1, y: WorldData.MerchantY);
            await using var client = Harness.Client(player, channel: Channel);
            await client.EnterWorldAsync(player.Slot);
            await client.SendAsync(new RequestNpcPacket { Type = VisualType.Npc, TargetId = WorldData.Merchant });
            await client.ExpectAsync<NpcReqPacket>(p => p.TargetId == WorldData.Merchant);

            await client.SendAsync(new NrunPacket
            {
                Runner = NrunRunnerType.TravelToMap, Type = WorldData.MoritiusDeck, VisualType = VisualType.Npc, VisualId = WorldData.Merchant
            });

            await client.ExpectAsync<CMapPacket>(p => p.Id == WorldData.MoritiusDeck, timeout: TimeSpan.FromSeconds(30));
            var told = await client.ExpectAsync<SayiPacket>(p => p.Message == Game18NConstString.TransportToMoritiusShortly);
            Assert.AreEqual(90L, told.Game18NArguments.First());
            await client.ExpectAsync<MsgiPacket>(p => p.Message == Game18NConstString.TransportToMoritiusShortly
                && p.Game18NArguments.First() is 90L);

            var sailing = client.Mark();
            await Harness.Stack.AdvanceClockAsync(Channel, TimeSpan.FromSeconds(11));
            await client.ExpectSinceAsync<MsgiPacket>(sailing, p => p.Message == Game18NConstString.TransportToMoritiusShortly
                && p.Game18NArguments.First() is 80L, "the countdown ten seconds later");
            await Harness.Stack.AdvanceClockAsync(Channel, TimeSpan.FromSeconds(80));

            var landed = await client.ExpectSinceAsync<AtPacket>(sailing, p => p.MapId == WorldData.PortMoritius, "the landing");
            Assert.AreEqual((WorldData.MoritiusLandingX, WorldData.MoritiusLandingY), (landed.PositionX, landed.PositionY));
        }
    }
}
