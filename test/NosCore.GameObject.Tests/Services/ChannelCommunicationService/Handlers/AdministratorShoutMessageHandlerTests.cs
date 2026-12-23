//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.I18N;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.ChannelCommunicationService.Handlers;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ChannelCommunicationService.Handlers
{
    [TestClass]
    public class AdministratorShoutMessageHandlerTests
    {
        private TestWorld World;
        private ClientSession _english;
        private ClientSession _french;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _english = await World.CreateSessionAsync();
            _french = await World.CreateSessionAsync();
            _english.Account.Language = RegionType.EN;
            _french.Account.Language = RegionType.FR;
            var sessions = new[] { _english, _french };
            World.Freeze<Mock<ISessionRegistry>>()
                .Setup(s => s.GetSessions(It.IsAny<Func<ClientSession, bool>?>()))
                .Returns((Func<ClientSession, bool>? predicate) => predicate == null ? sessions : sessions.Where(predicate));
            _english.LastPackets.Clear();
            _french.LastPackets.Clear();
        }

        [TestMethod]
        public async Task EachReaderSeesTheAdministratorTagInTheirOwnLanguage()
        {
            await World.Create<AdministratorShoutDataMessageChannelCommunicationMessageHandler>()
                .Handle(new AdministratorShoutData { Message = "server restart soon" });

#pragma warning disable CS0618
            var english = _english.LastPackets.OfType<MsgPacket>().Single();
            var french = _french.LastPackets.OfType<MsgPacket>().Single();
#pragma warning restore CS0618
            Assert.AreEqual(MessageType.Shout, english.Type);
            Assert.AreEqual($"({LanguageKey.ADMINISTRATOR}{RegionType.EN}) server restart soon", english.Message);
            Assert.AreEqual($"({LanguageKey.ADMINISTRATOR}{RegionType.FR}) server restart soon", french.Message);
        }
    }
}
