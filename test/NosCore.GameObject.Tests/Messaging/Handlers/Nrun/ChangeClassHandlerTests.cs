//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD.Steps;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Nrun
{
    [TestClass]
    public class ChangeClassHandlerTests
    {
        private TestWorld World;
        private ClientSession _session;
        private NpcComponentBundle _npc;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.WalkTo(1, 1);
            _npc = _session.WithNpcAt(100, 1, 1);
            _session.Character.Class = CharacterClassType.Adventurer;
            _session.Character.Level = 15;
            _session.Character.JobLevel = 20;
        }

        [TestMethod]
        public async Task AnAdventurerOfTheRightLevelsChangesClass()
        {
            await new Spec("An adventurer at level 15 and job level 20 becomes the class they chose")
                .WhenAsync(Choosing_, (short)CharacterClassType.Swordsman)
                .Then(TheClassIs_, CharacterClassType.Swordsman)
                .And(TheJobLevelIs_, (byte)1)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow((short)0)]
        [DataRow((short)4)]
        [DataRow((short)-1)]
        public async Task AChoiceOutsideTheThreeClassesIsIgnored(short type)
        {
            await new Spec("A choice that is not swordsman, archer or mage is ignored")
                .WhenAsync(Choosing_, type)
                .Then(TheClassIs_, CharacterClassType.Adventurer)
                .And(TheJobLevelIs_, (byte)20)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyAnAdventurerChangesClass()
        {
            await new Spec("A character who already has a class cannot change it here")
                .Given(TheCharacterIs_, CharacterClassType.Archer)
                .WhenAsync(Choosing_, (short)CharacterClassType.Mage)
                .Then(TheClassIs_, CharacterClassType.Archer)
                .And(NothingIsSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NoClassChangeInAGroup()
        {
            await new Spec("A character in a group is told to leave it first")
                .GivenAsync(TheCharacterIsInAGroupAsync)
                .WhenAsync(Choosing_, (short)CharacterClassType.Mage)
                .Then(TheClassIs_, CharacterClassType.Adventurer)
                .And(TheyAreToldInRed_, Game18NConstString.CantUseInGroup)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow((byte)14, (byte)20)]
        [DataRow((byte)15, (byte)19)]
        public async Task TooLowALevelIsRefused(byte level, byte jobLevel)
        {
            await new Spec("Below level 15 or job level 20 the class change is refused")
                .Given(TheCharacterIsLevel_JobLevel_, level, jobLevel)
                .WhenAsync(Choosing_, (short)CharacterClassType.Mage)
                .Then(TheClassIs_, CharacterClassType.Adventurer)
                .And(TheyAreToldTheLevelIsTooLow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANonNpcTargetIsIgnored()
        {
            await new Spec("Only an NPC can change the character's class")
                .WhenAsync(ANonNpcIsAsked)
                .Then(TheClassIs_, CharacterClassType.Adventurer)
                .ExecuteAsync();
        }

        private void TheCharacterIs_(CharacterClassType classType) => _session.Character.Class = classType;

        private void TheCharacterIsLevel_JobLevel_(byte level, byte jobLevel)
        {
            _session.Character.Level = level;
            _session.Character.JobLevel = jobLevel;
        }

        private async Task TheCharacterIsInAGroupAsync()
        {
            var friend = await World.CreateSessionAsync();
            _session.Character.Group.JoinGroup(_session.Character);
            _session.Character.Group.JoinGroup(friend.Character);
        }

        private static NrunPacket Packet(short type) => new()
        {
            Runner = NrunRunnerType.ChangeClass,
            Type = type,
            VisualType = VisualType.Npc,
            VisualId = 100,
        };

        private Task Choosing_(short type) =>
            World.Create<ChangeClassHandler>().HandleAsync(_session, _npc, Packet(type));

        private Task ANonNpcIsAsked() =>
            World.Create<ChangeClassHandler>().HandleAsync(_session, new Mock<IAliveEntity>().Object,
                Packet((short)CharacterClassType.Mage));

        private void TheClassIs_(CharacterClassType classType) => Assert.AreEqual(classType, _session.Character.Class);

        private void TheJobLevelIs_(byte jobLevel) => Assert.AreEqual(jobLevel, _session.Character.JobLevel);

        private void NothingIsSent() => Assert.AreEqual(0, _session.LastPackets.Count);

        private void TheyAreToldInRed_(Game18NConstString message) =>
            PacketAssert.AreEqual(_session.Character.GenerateSayi(SayColorType.Red, message),
                _session.LastPackets.OfType<SayiPacket>().Single());

        private void TheyAreToldTheLevelIsTooLow()
        {
            PacketAssert.AreEqual(new MsgiPacket
            {
                Type = MessageType.Default,
                Message = Game18NConstString.CanNotChangeJobAtThisLevel,
            }, _session.LastPackets.OfType<MsgiPacket>().Single());
            PacketAssert.AreEqual(
                _session.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.CanNotChangeJobAtThisJobLevel),
                _session.LastPackets.OfType<SayiPacket>().Single());
        }
    }
}
