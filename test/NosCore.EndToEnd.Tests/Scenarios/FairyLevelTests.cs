//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Algorithm.FairyExperienceService;
using NosCore.Data.Enumerations;
using NosCore.Database.Entities;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.EndToEnd.Tests.Scenarios
{
    [TestClass]
    public class FairyLevelTests
    {
        private static readonly FairyExperienceService FairyLevels = new();

        private static async Task FairyLevelsUpOnTheKillAsync(short elementRate, Game18NConstString line)
        {
            var player = await Harness.AddPlayerAsync("Alice", WorldData.Meadow, 30, 71);
            await Harness.GiveAsync(player, new WearableInstance
            {
                ItemVNum = WorldData.Fairy, Amount = 1, ElementRate = elementRate,
                Xp = FairyLevels.GetFairyExperience((byte)(WorldData.FairyElementRate + elementRate)) - 1,
            }, NoscorePocketType.Wear, (short)EquipmentType.Fairy);
            await using var alice = Harness.Client(player);
            await alice.EnterWorldAsync(player.Slot);
            await alice.ExpectSinceAsync<InPacket>(0, p => p.VisualType == VisualType.Monster && p.VisualId == WorldData.Prey,
                "the prey on the map");
            var beforeTheKill = alice.Mark();

            await Steps.KillAsync(alice, WorldData.Prey);

            PacketAssert.AreEqual(new MsgiPacket
            {
                Type = MessageType.Default, Message = line, ArgumentType = 2, Game18NArguments = { WorldData.Fairy }
            }, await alice.ExpectSinceAsync<MsgiPacket>(beforeTheKill, p => p.Message == line, "the fairy's line naming it"));
        }

        [TestMethod]
        public async Task AFairyLevellingUpIsNamedInItsLine() =>
            await FairyLevelsUpOnTheKillAsync(0, Game18NConstString.HasLevelledUp);

        [TestMethod]
        public async Task AFairyReachingItsMaximumIsNamedInItsLine() =>
            await FairyLevelsUpOnTheKillAsync(WorldData.FairyMaxElementRate - WorldData.FairyElementRate - 1, Game18NConstString.ReachedMaxLeve);
    }
}
