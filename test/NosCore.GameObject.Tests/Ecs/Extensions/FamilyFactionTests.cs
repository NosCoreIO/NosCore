//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Ecs.Extensions;

[TestClass]
public class FamilyFactionTests
{
    private TestWorld World;
    private ClientSession _session;

    [TestInitialize]
    public async Task SetupAsync()
    {
        World = await TestWorld.CreateAsync();
        _session = await World.CreateSessionAsync();
        _session.Character.MapInstance = World.GetBaseMap(1);
        _session.Character.CharacterDto.Act4Points = 123;
    }

    [TestMethod]
    [DataRow(FactionType.Neutral, FactionType.Angel, false)]
    [DataRow(FactionType.Demon, FactionType.Angel, false)]
    [DataRow(FactionType.Angel, FactionType.Demon, true)]
    public async Task MemberTakesTheFamilysPower(FactionType own, FactionType family, bool joined)
    {
        Join(own, family);
        await _session.Character.FollowFamilyFactionAsync(joined);
        Assert.AreEqual(family, _session.Character.Faction);
        Assert.AreEqual(0, _session.Character.CharacterDto.Act4Points);
        Assert.AreEqual(family, _session.LastPackets.OfType<FsPacket>().Single().Faction);
        Assert.AreEqual(Game18NConstString.ChangeIntoFamillyPower, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
    }

    [TestMethod]
    public async Task JoiningANeutralFamilyTakesThePowerAway()
    {
        Join(FactionType.Demon, FactionType.Neutral);
        await _session.Character.FollowFamilyFactionAsync(joined: true);
        Assert.AreEqual(FactionType.Neutral, _session.Character.Faction);
        Assert.AreEqual(Game18NConstString.LostProtectionAsNeutralFamilly, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
    }

    [TestMethod]
    public async Task ANeutralFamilyLeavesAnOlderMemberAlone()
    {
        Join(FactionType.Demon, FactionType.Neutral);
        await _session.Character.FollowFamilyFactionAsync(joined: false);
        AssertUnchanged(FactionType.Demon);
    }

    [TestMethod]
    public async Task AMemberAlreadyOnTheFamilysSideKeepsThePoints()
    {
        Join(FactionType.Angel, FactionType.Angel);
        await _session.Character.FollowFamilyFactionAsync(joined: true);
        AssertUnchanged(FactionType.Angel);
    }

    [TestMethod]
    public async Task ACharacterWithoutAFamilyKeepsThePower()
    {
        _session.Character.Faction = FactionType.Angel;
        await _session.Character.FollowFamilyFactionAsync(joined: true);
        AssertUnchanged(FactionType.Angel);
    }

    private void Join(FactionType own, FactionType family)
    {
        _session.Character.Faction = own;
        _session.Character.Family = new Family { FamilyId = 3, Name = "Side", FamilyFaction = family };
    }

    private void AssertUnchanged(FactionType faction)
    {
        Assert.AreEqual(faction, _session.Character.Faction);
        Assert.AreEqual(123, _session.Character.CharacterDto.Act4Points);
        Assert.IsFalse(_session.LastPackets.OfType<FsPacket>().Any());
        Assert.IsFalse(_session.LastPackets.OfType<MsgiPacket>().Any());
    }
}
