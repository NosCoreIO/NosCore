//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.PacketHandlers.Battle;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.PacketHandlers.Tests.Battle
{
    [TestClass]
    public class SkillPacketHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<ISkillUseService> Skills;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Skills = World.Freeze<Mock<ISkillUseService>>();
        }

        [TestMethod]
        public async Task ACastOnATargetIsPassedOn()
        {
            var packet = new UseSkillPacket { CastId = 1, TargetVisualType = VisualType.Monster, TargetId = 200 };

            await World.Create<UseSkillPacketHandler>().ExecuteAsync(packet, Session);

            Skills.Verify(s => s.UseAsync(Session, packet), Times.Once);
        }

        [TestMethod]
        public async Task ACastNothingAnswersLetsTheClientGo()
        {
            await World.Create<UseSkillPacketHandler>().ExecuteAsync((IPacket)new UseSkillPacket { CastId = 1 }, Session);
            await World.Create<UseAoeSkillPacketHandler>().ExecuteAsync((IPacket)new UseAoeSkillPacket { CastId = 3 }, Session);

            CollectionAssert.AreEqual(new long[] { 1, 3 }, Session.LastPackets.OfType<CancelPacket>().Select(p => (long)p.TargetId).ToArray());
        }

        [TestMethod]
        public async Task ACastAtACellIsPassedOn()
        {
            var packet = new UseAoeSkillPacket { CastId = 3, MapX = 4, MapY = 5 };

            await World.Create<UseAoeSkillPacketHandler>().ExecuteAsync(packet, Session);

            Skills.Verify(s => s.UseAtAsync(Session, packet), Times.Once);
        }

        [TestMethod]
        public async Task AListOfTargetsIsKeptForTheNextCast()
        {
            await World.Create<MultiTargetListPacketHandler>().ExecuteAsync(new MultiTargetListPacket
            {
                TargetsAmount = 2,
                Targets = new List<MultiTargetListSubPacket>
                {
                    new() { VisualType = VisualType.Monster, VisualId = 201 },
                    new() { VisualType = VisualType.Monster, VisualId = 202 },
                },
            }, Session);

            CollectionAssert.AreEqual(new long[] { 201, 202 }, Session.Character.ListedTargets?.Select(t => t.VisualId).ToArray());
        }

        [TestMethod]
        public async Task AListWithAnEmptyEntryIsDropped()
        {
            Session.Character.ListedTargets = [(VisualType.Monster, 100)];

            await World.Create<MultiTargetListPacketHandler>().ExecuteAsync(new MultiTargetListPacket
            {
                TargetsAmount = 2,
                // A -1 entry on the line is read as null.
                Targets = (List<MultiTargetListSubPacket>)(object)new List<MultiTargetListSubPacket?>
                {
                    new() { VisualType = VisualType.Monster, VisualId = 201 },
                    null,
                },
            }, Session);

            Assert.IsNull(Session.Character.ListedTargets);
        }

        [TestMethod]
        public async Task AListWhoseAnnouncedCountDiffersFromItsEntriesIsDropped()
        {
            Session.Character.ListedTargets = [(VisualType.Monster, 100)];

            await World.Create<MultiTargetListPacketHandler>().ExecuteAsync(new MultiTargetListPacket
            {
                TargetsAmount = 3,
                Targets = new List<MultiTargetListSubPacket> { new() { VisualType = VisualType.Monster, VisualId = 201 } },
            }, Session);

            Assert.IsNull(Session.Character.ListedTargets);
        }
    }
}
