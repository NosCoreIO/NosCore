//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.CommandPackets;

namespace NosCore.PacketHandlers.Tests.Command
{
    [TestClass]
    public class CommandHelpTests
    {
        [TestMethod]
        public void HelpListsTheHeaderThenEachArgumentInOrder() =>
            Assert.AreEqual("$Size VisualType VisualId Size", new SizePacket().Help());

        [TestMethod]
        public void AnOptionalArgumentIsBracketed() =>
            Assert.AreEqual("$Mute Name Minutes [Reason]", new MutePacket().Help());

        [TestMethod]
        public void ANullableArgumentIsBracketed() =>
            Assert.AreEqual("$CreateItem VNum [DesignOrAmount] [Upgrade]", new CreateItemPacket().Help());

        [TestMethod]
        public void AHelpNameReplacesThePropertyName() =>
            Assert.AreEqual("$Teleport TeleportArgument [X] [Y]", new TeleportPacket().Help());

        [TestMethod]
        public void HelpUsesTheCommandHeader() =>
            Assert.AreEqual("$SetGold Gold [Name]", new SetGoldCommandPacket().Help());

        [TestMethod]
        public void ACommandWithoutArgumentsShowsItsHeaderOnly() =>
            Assert.AreEqual("$Position", new PositionPacket().Help());
    }
}
