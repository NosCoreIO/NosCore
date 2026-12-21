//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.CommandPackets;
using NosCore.Data.Enumerations;
using NosCore.PacketHandlers.Command;
using NosCore.Shared.Enumerations;

namespace NosCore.PacketHandlers.Tests.Command
{
    [TestClass]
    public class ChangeClassPacketHandlerTests : SelfOrRemoteStatHandlerTests<ChangeClassPacketHandler, ChangeClassPacket>
    {
        protected override UpdateStatActionType Action => UpdateStatActionType.UpdateClass;

        protected override long Value => (byte)CharacterClassType.Archer;

        protected override ChangeClassPacket Packet(string name) => new() { Name = name, ClassType = CharacterClassType.Archer };

        protected override void ShouldHaveChangedTheCaller() => Assert.AreEqual(CharacterClassType.Archer, Session.Character.Class);
    }
}
