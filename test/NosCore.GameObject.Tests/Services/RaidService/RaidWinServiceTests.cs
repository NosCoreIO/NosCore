//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.RaidService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.RaidService
{
    [TestClass]
    public class RaidWinServiceTests
    {
        private const short Draco = 16;
        private const short Ticket = 5511;
        private const byte PerDay = 5;
        private TestWorld World;
        private ClientSession _session;
        private PlayerComponentBundle _player;
        private RaidWinService _wins;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _player = _session.Character;
            _wins = World.Create<RaidWinService>();
        }

        [TestMethod]
        public void ACharacterWhoNeverWonHasEveryWinLeft()
        {
            Assert.AreEqual(PerDay, _wins.WinsLeft(_player, Draco, PerDay));
        }

        [TestMethod]
        public void EachWinUsesOneOfTheDay()
        {
            Assert.AreEqual(4, _wins.CountWin(_player, Draco, PerDay));
            Assert.AreEqual(3, _wins.CountWin(_player, Draco, PerDay));
            Assert.AreEqual(3, _wins.WinsLeft(_player, Draco, PerDay));
        }

        [TestMethod]
        public void TheLastWinLeavesNone()
        {
            for (var i = 0; i < PerDay; i++)
            {
                _wins.CountWin(_player, Draco, PerDay);
            }

            Assert.AreEqual(0, _wins.WinsLeft(_player, Draco, PerDay));
        }

        [TestMethod]
        public void AnotherRaidKeepsItsOwnCount()
        {
            _wins.CountWin(_player, Draco, PerDay);

            Assert.AreEqual(PerDay, _wins.WinsLeft(_player, 17, PerDay));
        }

        [TestMethod]
        public void TheCountStartsAgainTheNextDay()
        {
            _wins.CountWin(_player, Draco, PerDay);
            _wins.CountWin(_player, Draco, PerDay);

            World.Clock.Advance(Duration.FromDays(1));

            Assert.AreEqual(PerDay, _wins.WinsLeft(_player, Draco, PerDay));
            Assert.AreEqual(4, _wins.CountWin(_player, Draco, PerDay));
        }

        [TestMethod]
        public async Task ResettingGivesBackOnlyTheRaidsWonToday()
        {
            var draco = Raid(Draco);
            var glacerus = Raid(17);
            for (var i = 0; i < PerDay; i++)
            {
                _wins.CountWin(_player, Draco, PerDay);
            }

            Assert.IsTrue(await _wins.ResetWinsAsync(_player, [draco, glacerus]));

            Assert.AreEqual(PerDay, _wins.WinsLeft(_player, Draco, PerDay));
            var line = _session.LastPackets.OfType<SayiPacket>().Single();
            Assert.AreEqual(Game18NConstString.RaidEntriesLimitReset, line.Message);
            Assert.AreEqual((short)2034, line.Game18NArguments[0]);
        }

        [TestMethod]
        public async Task WithNoWinTodayThereIsNothingToReset()
        {
            _wins.CountWin(_player, Draco, PerDay);
            World.Clock.Advance(Duration.FromDays(1));

            Assert.IsFalse(await _wins.ResetWinsAsync(_player, [Raid(Draco)]));
        }

        [TestMethod]
        public async Task AMemberOutOfWinsIsToldTheItemThatGivesThemBack()
        {
            for (var i = 0; i < PerDay; i++)
            {
                _wins.CountWin(_player, Draco, PerDay);
            }

            Assert.IsTrue(await _wins.RefuseSpentMembersAsync([_session], Raid(Draco)));

            var lines = _session.LastPackets.OfType<SayiPacket>().ToList();
            Assert.AreEqual(Game18NConstString.RaidEntriesLimitReached, lines[0].Message);
            Assert.AreEqual(Game18NConstString.UseItemToJoinRaid, lines[1].Message);
            Assert.AreEqual((byte)2, lines[1].ArgumentType);
            Assert.AreEqual(Ticket, lines[1].Game18NArguments[0]);
        }

        private static ScriptedInstanceDefinition Raid(short id) => InstanceDefinitionBuilder.Named(id, "raid", "raid")
            .WithBoss(2034).LimitedToWinsPerDay(PerDay, resetBy: Ticket).Build();
    }
}
