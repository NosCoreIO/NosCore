//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Ecs.Extensions;

[TestClass]
public class GoldSpendingTests
{
    private TestWorld World;
    private ClientSession _session;

    [TestInitialize]
    public async Task SetupAsync()
    {
        World = await TestWorld.CreateAsync();
        _session = await World.CreateSessionAsync();
        _session.Character.Gold = 500;
        _session.LastPackets.Clear();
    }

    [TestMethod]
    public async Task ConcurrentPaymentsOnlyAddWhatFitsInFull()
    {
        var payments = await Task.WhenAll(Enumerable.Range(0, 100)
            .Select(_ => Task.Run(() => _session.Character.TryAddGold(25, 1010))));

        Assert.AreEqual(20, payments.Count(added => added));
        Assert.AreEqual(1000, _session.Character.Gold);
    }

    [TestMethod]
    public async Task SpendingTakesTheGoldAndShowsTheNewAmount()
    {
        Assert.IsTrue(await _session.Character.TrySpendGoldAsync(200));

        Assert.AreEqual(300, _session.Character.Gold);
        PacketAssert.AreEqual(new GoldPacket { Gold = 300 }, _session.LastPackets.OfType<GoldPacket>().Single());
    }

    [TestMethod]
    public async Task TheWholePurseCanBeSpent()
    {
        Assert.IsTrue(await _session.Character.TrySpendGoldAsync(500));

        Assert.AreEqual(0, _session.Character.Gold);
    }

    [TestMethod]
    public async Task ShortOfGoldNothingIsTakenAndTheDefaultRefusalIsSaid()
    {
        Assert.IsFalse(await _session.Character.TrySpendGoldAsync(501));

        Assert.AreEqual(500, _session.Character.Gold);
        Assert.IsFalse(_session.LastPackets.OfType<GoldPacket>().Any());
        var refusal = _session.LastPackets.OfType<SayiPacket>().Single();
        Assert.AreEqual(SayColorType.Yellow, refusal.Type);
        Assert.AreEqual(Game18NConstString.NotEnoughGold, refusal.Message);
    }

    [TestMethod]
    public async Task ShortOfGoldTheCallersRefusalIsSentInstead()
    {
        Assert.IsFalse(await _session.Character.CanPayAsync(501, new InfoiPacket { Message = Game18NConstString.NotEnoughGold }));

        Assert.AreEqual(Game18NConstString.NotEnoughGold, _session.LastPackets.OfType<InfoiPacket>().Single().Message);
        Assert.IsFalse(_session.LastPackets.OfType<SayiPacket>().Any());
    }

    [TestMethod]
    public async Task AFreeActionSendsNoGoldLine()
    {
        Assert.IsTrue(await _session.Character.TrySpendGoldAsync(0));

        Assert.IsFalse(_session.LastPackets.Any());
    }
}
