//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Shared.Enumerations;
using SpecLight;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.Core.Tests
{
    [TestClass]
    public class ChannelNumberingTests
    {
        private readonly List<ChannelInfo> Channels = [];
        private int Number;

        [TestMethod]
        public async Task WorldsAreNumberedInOrderOfRegistration()
        {
            await new Spec("Worlds are numbered in order of registration")
                .Given(World_OnServer_IsRegistered, 1L, (byte)1)
                .And(World_OnServer_IsRegistered, 2L, (byte)1)
                .And(World_OnServer_IsRegistered, 3L, (byte)1)
                .When(NumberingChannel_, 3L)
                .Then(TheNumberShouldBe_, 3)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EachServerNumbersItsOwnWorlds()
        {
            await new Spec("Each server numbers its own worlds")
                .Given(World_OnServer_IsRegistered, 1L, (byte)1)
                .And(World_OnServer_IsRegistered, 2L, (byte)2)
                .When(NumberingChannel_, 2L)
                .Then(TheNumberShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task Act4AndLoginChannelsDoNotTakeANumber()
        {
            await new Spec("Act 4 and login channels do not take a number")
                .Given(Act4Channel_OnServer_IsRegistered, 1L, (byte)1)
                .And(LoginChannel_IsRegistered, 2L)
                .And(World_OnServer_IsRegistered, 3L, (byte)1)
                .When(NumberingChannel_, 3L)
                .Then(TheNumberShouldBe_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheAct4ChannelIsAlways51()
        {
            await new Spec("The Act 4 channel is always 51")
                .Given(World_OnServer_IsRegistered, 1L, (byte)1)
                .And(Act4Channel_OnServer_IsRegistered, 2L, (byte)1)
                .When(NumberingChannel_, 2L)
                .Then(TheNumberShouldBe_, ChannelNumbering.Act4ChannelNumber)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyNonAct4WorldsAreListed()
        {
            await new Spec("Only non Act 4 worlds are listed")
                .Given(World_OnServer_IsRegistered, 1L, (byte)1)
                .And(Act4Channel_OnServer_IsRegistered, 2L, (byte)1)
                .And(LoginChannel_IsRegistered, 3L)
                .Then(TheListedChannelsShouldBe_, new[] { 1L })
                .ExecuteAsync();
        }

        private void World_OnServer_IsRegistered(long id, byte server) =>
            Channels.Add(new ChannelInfo { Host = "127.0.0.1", Id = id, ServerId = server, Type = ServerType.WorldServer });

        private void Act4Channel_OnServer_IsRegistered(long id, byte server) =>
            Channels.Add(new ChannelInfo { Host = "127.0.0.1", Id = id, ServerId = server, Type = ServerType.WorldServer, IsAct4 = true });

        private void LoginChannel_IsRegistered(long id) =>
            Channels.Add(new ChannelInfo { Host = "127.0.0.1", Id = id, ServerId = 1, Type = ServerType.LoginServer });

        private void NumberingChannel_(long id) => Number = Channels.NumberOf(Channels.Single(c => c.Id == id));

        private void TheNumberShouldBe_(int expected) => Assert.AreEqual(expected, Number);

        private void TheListedChannelsShouldBe_(long[] ids) =>
            CollectionAssert.AreEqual(ids, Channels.Where(c => c.IsListed()).Select(c => c.Id).ToArray());
    }
}
