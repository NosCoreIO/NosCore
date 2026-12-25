//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading.Tasks;
using Autofac;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking;
using NosCore.Networking;
using NosCore.Networking.Encoding;
using NosCore.Networking.Resource;
using NosCore.Networking.SessionGroup;
using NosCore.Networking.SessionRef;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Tests.Networking
{
    [TestClass]
    public class BroadcastEncodingTests
    {
        private readonly Mock<ISerializer> _serializer = new();
        private readonly SessionRefHolder _sessions = new();
        private readonly ILogLanguageLocalizer<LogLanguageKey> _logLanguage = new Mock<ILogLanguageLocalizer<LogLanguageKey>>().Object;

        [TestMethod]
        [DataRow(RegionType.EN, RegionType.EN, 1)]
        [DataRow(RegionType.EN, RegionType.RU, 2)]
        public async Task ABroadcastIsEncodedOncePerRegionHoweverManyClientsTakeIt(RegionType first, RegionType second, int encodings)
        {
            _serializer.Setup(s => s.Serialize(It.IsAny<IPacket>())).Returns("info hello");
            var builder = new ContainerBuilder();
            builder.RegisterWorldPacketSerializers();
            builder.RegisterInstance(_serializer.Object).As<ISerializer>();
            builder.RegisterInstance(_sessions).As<ISessionRefHolder>();
            await using var container = builder.Build();
            var map = new SessionGroup(new Mock<ILogger<SessionGroup>>().Object, _logLanguage);
            map.Add(Client(container, "alice", first));
            map.Add(Client(container, "bob", second));
            map.Add(Client(container, "carol", first));

            await map.Broadcast([new InfoPacket { Message = "hello" }]);

            _serializer.Verify(s => s.Serialize(It.IsAny<IPacket>()), Times.Exactly(encodings));
        }

        private NetworkClient Client(IContainer container, string id, RegionType region)
        {
            _sessions[id] = new RegionTypeMapping(1, region);
            var channel = new Mock<IChannel>();
            channel.Setup(c => c.Id).Returns(id);
            var client = new NetworkClient(new Mock<ILogger>().Object, _logLanguage, container.Resolve<IEncoder>());
            client.RegisterChannel(channel.Object);
            return client;
        }
    }
}
