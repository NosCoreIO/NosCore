//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MateService;
using NosCore.PacketHandlers.Mates;
using NosCore.Packets.ClientPackets.Mates;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.PacketHandlers.Tests.Mates
{
    // The rules are tested on MateControlService; these check what each packet asks of it.
    [TestClass]
    public class MateControlHandlerTests
    {
        private TestWorld World;
        private ClientSession Session;
        private Mock<IMateControlService> Control;
        private long _ownerId;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Session.Character.MapInstance = World.GetBaseMap(0);
            Control = World.Freeze<Mock<IMateControlService>>();
            _ownerId = Session.Character.CharacterId;
        }

        [TestMethod]
        public async Task EveryMateInAMoveOrderIsMoved()
        {
            await World.Create<PtctlPacketHandler>().ExecuteAsync(new PtctlPacket
            {
                MapType = 1,
                Amount = 2,
                Mates = new List<PtctlSubPacket?>
                {
                    new() { VisualId = 11, PositionX = 6, PositionY = 4 },
                    new() { VisualId = 12, PositionX = 5, PositionY = 3 },
                },
                VisualId = 11,
                Speed = 10
            }, Session);

            Control.Verify(s => s.MoveAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == _ownerId), 11, 6, 4), Times.Once);
            Control.Verify(s => s.MoveAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == _ownerId), 12, 5, 3), Times.Once);
        }

        [TestMethod]
        public async Task AMoveOrderStopsAtTheAmountItAnnounces()
        {
            await World.Create<PtctlPacketHandler>().ExecuteAsync(new PtctlPacket
            {
                MapType = 1,
                Amount = 1,
                Mates = new List<PtctlSubPacket?>
                {
                    new() { VisualId = 11, PositionX = 6, PositionY = 4 },
                    new() { VisualId = 12, PositionX = 5, PositionY = 3 },
                },
                VisualId = 11,
                Speed = 10
            }, Session);

            Control.Verify(s => s.MoveAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == _ownerId), 11, 6, 4), Times.Once);
            Control.Verify(s => s.MoveAsync(It.IsAny<PlayerComponentBundle>(), 12, It.IsAny<short>(), It.IsAny<short>()), Times.Never);
        }

        [TestMethod]
        public async Task EveryMateInAnAttackOrderIsSentAtTheMonster()
        {
            var monster = AMonster();

            await World.Create<SuCtlPacketHandler>().ExecuteAsync(Attack(0, (11, VisualType.Monster, monster.VisualId),
                (12, VisualType.Monster, monster.VisualId)), Session);

            Control.Verify(s => s.AttackAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == _ownerId), 11, It.Is<IAliveEntity>(e => e.VisualId == monster.VisualId)), Times.Once);
            Control.Verify(s => s.AttackAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == _ownerId), 12, It.Is<IAliveEntity>(e => e.VisualId == monster.VisualId)), Times.Once);
        }

        [TestMethod]
        public async Task TheMapIdLeadingAnAttackOrderIsNotATarget()
        {
            var monster = AMonster();

            await World.Create<SuCtlPacketHandler>().ExecuteAsync(Attack(3, (11, VisualType.Monster, monster.VisualId)), Session);

            Control.Verify(s => s.AttackAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == _ownerId), 11, It.Is<IAliveEntity>(e => e.VisualId == monster.VisualId)), Times.Once);
        }

        [TestMethod]
        public async Task AnUnknownMonsterIsNotATarget()
        {
            await World.Create<SuCtlPacketHandler>().ExecuteAsync(Attack(0, (11, VisualType.Monster, 999)), Session);

            NoMateShouldBeSentToAttack();
        }

        [TestMethod]
        public async Task AMateIsSentAtAPlayer()
        {
            var other = await World.CreateSessionAsync();
            other.Character.MapInstance = Session.Character.MapInstance;
            var otherId = other.Character.CharacterId;

            await World.Create<SuCtlPacketHandler>().ExecuteAsync(Attack(0, (11, VisualType.Player, other.Character.VisualId)), Session);

            Control.Verify(s => s.AttackAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == _ownerId), 11, It.Is<IAliveEntity>(e => e.VisualId == otherId)), Times.Once);
        }

        [TestMethod]
        public async Task TheLineIsPassedToTheMate()
        {
            await World.Create<SayPPacketHandler>().ExecuteAsync(new SayPPacket { PetId = 11, Message = "good boy" }, Session);

            Control.Verify(s => s.TalkAsync(It.Is<PlayerComponentBundle>(p => p.CharacterId == _ownerId), 11, "good boy"), Times.Once);
        }

        private MonsterComponentBundle AMonster() =>
            Session.Character.MapInstance.SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 100 }, 6, 5, false);

        private static SuCtlPacket Attack(short mapId, params (long Mate, VisualType TargetType, long TargetId)[] orders) => new()
        {
            MapId = mapId,
            Amount = (byte)orders.Length,
            Mates = orders.Select(o => (SuCtlSubPacket?)new SuCtlSubPacket { MateTransportId = o.Mate, TargetType = o.TargetType, TargetId = o.TargetId }).ToList()
        };

        private void NoMateShouldBeSentToAttack() =>
            Control.Verify(s => s.AttackAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<long>(), It.IsAny<IAliveEntity>()), Times.Never);
    }
}
