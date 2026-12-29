//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.EndToEnd.Tests.Infrastructure;
using NosCore.Packets.ClientPackets.Inventory;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;

namespace NosCore.EndToEnd.Tests.Scenarios;

[TestClass]
public class CookedDishTests
{
    [TestMethod]
    public async Task APlayerReturnsWithTheFullnessOfTheDishTheyAte()
    {
        var player = await Harness.AddPlayerAsync("Alice");
        await Harness.GiveAsync(player, WorldData.FriedStrawberries, 2);
        await using (var alice = await Harness.EnterAsync(player))
        {
            await alice.ExpectSinceAsync<FoodPacket>(0, p => p.FoodValue == 0, "an empty gauge on arrival");
            var meal = alice.Mark();
            await alice.SendAsync(new UseItemPacket
            {
                VisualType = VisualType.Player, VisualId = alice.CharacterId, Type = PocketType.Etc, Slot = 0
            });

            await alice.ExpectSinceAsync<FoodPacket>(meal, p => p.FoodValue == 16_000, "the points from one dish");
            await alice.ExpectSinceAsync<IvnPacket>(meal, p => p.Type == PocketType.Etc &&
                p.IvnSubPackets?.Single() is { VNum: WorldData.FriedStrawberries, RareAmount: 1 }, "one dish left");
            await alice.ExpectSinceAsync<BfPacket>(meal, p => p.Buff?.BuffId == WorldData.FullBelly, "Full Belly I");
        }

        await using var back = await Harness.ComeBackAsync(player);
        // Digestion can run between eating and the disconnect save.
        var saved = (await Harness.StoredAsync(player.CharacterId)).Fullness;
        Assert.IsTrue(saved is > 0 and <= 16_000);
        Assert.AreEqual(0, (16_000 - saved) % 14);
        var arrival = await back.ExpectSinceAsync<FoodPacket>(0, null, "the saved fullness");
        Assert.AreEqual(saved, arrival.FoodValue);
        await back.ExpectSinceAsync<BfPacket>(0, p => p.Buff?.BuffId == WorldData.FullBelly, "Full Belly I after logging in again");
    }
}
