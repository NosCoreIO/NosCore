//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Dto;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Tests.Shared;
using SpecLight;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Ecs
{
    [TestClass]
    public class TitlePacketTests
    {
        private TestWorld World;
        private ClientSession Session;
        private TitlePacket Packet;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
        }

        [TestMethod]
        public async Task AFirstRangeTitleCountsFromItem9300()
        {
            await new Spec("A title item from the first range is numbered from item 9300")
                .Given(TheCharacterOwnsTitle_, (short)9373)
                .When(WritingTheTitleList)
                .Then(TheTitleIdShouldBe_, (short)73)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASecondRangeTitleCountsFrom200AtItem13000()
        {
            await new Spec("A title item from the second range is numbered from 200 at item 13000")
                .Given(TheCharacterOwnsTitle_, (short)13038)
                .When(WritingTheTitleList)
                .Then(TheTitleIdShouldBe_, (short)238)
                .ExecuteAsync();
        }

        private void TheCharacterOwnsTitle_(short vnum) =>
            Session.Character.Titles = new List<TitleDto> { new TitleDto { TitleType = vnum } };

        private void WritingTheTitleList() => Packet = Session.Character.GenerateTitle();

        private void TheTitleIdShouldBe_(short id) =>
            Assert.AreEqual(id, Packet.Data?.Single()?.TitleId);
    }
}
