//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Character;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Mate;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MateService;
using NosCore.Networking.SessionGroup;
using NosCore.Shared.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Mates
{
    [TestClass]
    public class MateFollowHandlerTests
    {
        private TestWorld World;
        private ClientSession _session;
        private readonly List<IPacket> _broadcast = new();
        private Mate _mate;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            var mapSessions = new Mock<ISessionGroup>();
            mapSessions.Setup(s => s.Broadcast(It.IsAny<IPacket[]>()))
                .Callback<IPacket[]>(_broadcast.AddRange)
                .Returns(Task.CompletedTask);
            mapSessions.Setup(s => s.Broadcast(It.IsAny<IPacket[]>(), It.IsAny<ISessionMatcher>()))
                .Callback<IPacket[], ISessionMatcher>((packets, _) => _broadcast.AddRange(packets))
                .Returns(Task.CompletedTask);
            _session.Character.MapInstance.Sessions = mapSessions.Object;
            _session.Character.PositionX = 4;
            _session.Character.PositionY = 4;
        }

        [TestMethod]
        public async Task AMateInTheTeamFollowsItsOwner()
        {
            await new Spec("A mate in the team walks next to its owner and everyone on the map sees it")
                .Given(TheCharacterHasAMate_InTheTeam, true)
                .WhenAsync(TheCharacterMoves)
                .Then(TheMapSeesTheMateWalkNextToTheOwner)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMateLeftBehindDoesNotFollow()
        {
            await new Spec("A mate that is not in the team does not follow")
                .Given(TheCharacterHasAMate_InTheTeam, false)
                .WhenAsync(TheCharacterMoves)
                .Then(NoMateMoves)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHiddenOwnersMateOnlyMovesOnTheOwnersScreen()
        {
            await new Spec("The mate of an invisible owner moves only on the owner's own screen")
                .Given(TheCharacterHasAMate_InTheTeam, true)
                .And(TheCharacterIsInvisible)
                .WhenAsync(TheCharacterMoves)
                .Then(NothingIsBroadcast)
                .And(TheOwnerSeesTheMateWalk)
                .ExecuteAsync();
        }

        private void TheCharacterHasAMate_InTheTeam(bool inTeam)
        {
            _mate = new Mate
            {
                MateId = 1,
                CharacterId = _session.Character.CharacterId,
                VNum = 333,
                MateType = MateType.Pet,
                IsTeamMember = inTeam,
                MateTransportId = 2_000_001,
                NpcMonster = new NpcMonsterDto { NpcMonsterVNum = 333, Speed = 12 },
            };
            _session.Character.Mates[_mate.MateTransportId] = _mate;
        }

        private void TheCharacterIsInvisible() => _session.Character.Invisible = true;

        private Task TheCharacterMoves() =>
            World.Create<MateFollowHandler>().Handle(new CharacterMovedEvent(_session.Character, 4, 4, _session.Character.MapId));

        private static void AssertMateWalk(MovePacket move)
        {
            Assert.AreEqual(VisualType.Npc, move.VisualType);
            Assert.AreEqual(2_000_001, move.VisualEntityId);
            Assert.AreEqual(12, move.Speed);
            Assert.IsTrue(Math.Abs(move.MapX - 4) <= 2 && Math.Abs(move.MapY - 4) <= 2,
                $"the mate should land next to its owner, not on {move.MapX},{move.MapY}");
        }

        private void TheMapSeesTheMateWalkNextToTheOwner() => AssertMateWalk(_broadcast.OfType<MovePacket>().Single());

        private void NoMateMoves()
        {
            Assert.IsFalse(_broadcast.OfType<MovePacket>().Any());
            Assert.IsFalse(_session.LastPackets.OfType<MovePacket>().Any());
        }

        private void NothingIsBroadcast() => Assert.IsFalse(_broadcast.OfType<MovePacket>().Any());

        private void TheOwnerSeesTheMateWalk() => AssertMateWalk(_session.LastPackets.OfType<MovePacket>().Single());
    }
}
