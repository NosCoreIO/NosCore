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
    public class SetHeroLevelCommandPacketHandlerTests : SelfOrRemoteStatHandlerTests<SetHeroLevelCommandPacketHandler, SetHeroLevelCommandPacket>
    {
        protected override UpdateStatActionType Action => UpdateStatActionType.UpdateHeroLevel;

        protected override long Value => 50;

        protected override SetHeroLevelCommandPacket Packet(string name) => new() { Name = name, Level = 50 };

        protected override void ShouldHaveChangedTheCaller() => Assert.AreEqual(50, Session.Character.HeroLevel);
    }
}
