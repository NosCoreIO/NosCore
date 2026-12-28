//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Battle;

[TestClass]
public class CombatFullnessHandlerTests
{
    [TestMethod]
    [DataRow(100, 50, 95, 98)]
    [DataRow(2, 1, 0, 0)]
    [DataRow(100, 0, 100, 100)]
    public async Task OnlyLandedHitsCostBothFightersFullness(int before, int damage, int dealt, int taken)
    {
        var world = await TestWorld.CreateAsync();
        var attacker = await world.CreateSessionAsync();
        var target = await world.CreateSessionAsync();
        attacker.Character.Fullness = target.Character.Fullness = before;

        await world.Create<CombatFullnessHandler>().Handle(
            new EntityDamagedEvent(attacker.Character, target.Character, damage, false, 1, damage + 1));

        Assert.AreEqual(dealt, attacker.Character.Fullness);
        Assert.AreEqual(taken, target.Character.Fullness);
        Assert.AreEqual(dealt == 0, attacker.LastPackets.OfType<FoodPacket>().Any());
        Assert.AreEqual(taken == 0, target.LastPackets.OfType<FoodPacket>().Any());
    }

    [TestMethod]
    public async Task AHitOnlyCostsFullnessForFightersWhoHaveEnteredTheMap()
    {
        var world = await TestWorld.CreateAsync();
        var attacker = await world.CreateSessionAsync();
        var target = await world.CreateSessionAsync();
        attacker.Character.Fullness = target.Character.Fullness = 16_000;
        var handler = world.Create<CombatFullnessHandler>();
        var hit = new EntityDamagedEvent(attacker.Character, target.Character, 50, false, 1, 51);

        target.Character.IsChangingMapInstance = true;
        await handler.Handle(hit);
        Assert.AreEqual(16_000, target.Character.Fullness);
        Assert.AreEqual(15_995, attacker.Character.Fullness);

        target.Character.IsChangingMapInstance = false;
        attacker.Character.IsChangingMapInstance = true;
        await handler.Handle(hit);
        Assert.AreEqual(15_998, target.Character.Fullness);
        Assert.AreEqual(15_995, attacker.Character.Fullness);
    }

    [TestMethod]
    public async Task NearbyHitsAreReportedTogetherWithTheNormalLoss()
    {
        var world = await TestWorld.CreateAsync();
        var session = await world.CreateSessionAsync();
        var player = session.Character;
        player.Fullness = 81_054;

        Assert.IsFalse(player.TickFullness());
        await player.SpendFullnessOnHitAsync(5);
        Assert.IsFalse(session.LastPackets.OfType<FoodPacket>().Any());
        await player.SpendFullnessOnHitAsync(5);

        PacketAssert.AreEqual(new FoodPacket { FoodValue = 81_030 }, session.LastPackets.OfType<FoodPacket>().Single());
        Assert.IsFalse(player.TickFullness());
        await player.SpendFullnessOnHitAsync(5);
        await player.SpendFullnessOnHitAsync(2);
        PacketAssert.AreEqual(new FoodPacket { FoodValue = 81_009 }, session.LastPackets.OfType<FoodPacket>().Last());
    }
}
