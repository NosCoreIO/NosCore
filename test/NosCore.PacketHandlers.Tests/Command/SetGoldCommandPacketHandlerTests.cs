//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations;
using NosCore.PacketHandlers.Command;

namespace NosCore.PacketHandlers.Tests.Command
{
    [TestClass]
    public class SetGoldCommandPacketHandlerTests : SelfOrRemoteStatHandlerTests<SetGoldCommandPacketHandler, SetGoldCommandPacket>
    {
        protected override UpdateStatActionType Action => UpdateStatActionType.UpdateGold;

        protected override long Value => 1000000;

        protected override SetGoldCommandPacket Packet(string name) => new() { Name = name, Gold = 1000000 };

        protected override void ShouldHaveChangedTheCaller() => Assert.AreEqual(1000000, Session.Character.Gold);
    }
}
