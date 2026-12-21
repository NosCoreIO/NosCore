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
    public class SetJobLevelCommandPacketHandlerTests : SelfOrRemoteStatHandlerTests<SetJobLevelCommandPacketHandler, SetJobLevelCommandPacket>
    {
        protected override UpdateStatActionType Action => UpdateStatActionType.UpdateJobLevel;

        protected override long Value => 10;

        protected override SetJobLevelCommandPacket Packet(string name) => new() { Name = name, Level = 10 };

        protected override void ShouldHaveChangedTheCaller() => Assert.AreEqual(10, Session.Character.JobLevel);
    }
}
