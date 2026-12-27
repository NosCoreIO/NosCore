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
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.MovementService;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.MateService
{
    [TestClass]
    public class MateMoveTests
    {
        private TestWorld World;
        private MateControlService _service;
        private Mock<IBuffService> _buffs;
        private ClientSession _session;
        private ClientSession _otherSession;
        private MapInstance _map;
        private Mate _pet;
        private Mate _partner;
        private Mate _otherPet;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _otherSession = await World.CreateSessionAsync();
            _map = World.GetBaseMap(0);
            _session.Character.MapInstance = _map;
            _otherSession.Character.MapInstance = _map;
            _buffs = World.Freeze<Mock<IBuffService>>();
            _service = World.UseReal<IWalkService, WalkService>().Create<MateControlService>();
        }

        [TestMethod]
        public async Task AnOwnPetWalksToTheOrderedCell()
        {
            await new Spec("An own pet out on the map walks to the cell it is ordered to")
                .GivenAsync(APetOutAt_, (short)5, (short)5)
                .WhenAsync(OrderingTo_, (short)6, (short)4)
                .Then(ThePetShouldStandAt_, (short)6, (short)4)
                .And(TheMapShouldSeeThePetMoveTo_, (short)6, (short)4)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EveryMateInTheOrderMoves()
        {
            await new Spec("Ordering the pet and then the partner moves both")
                .GivenAsync(APetOutAt_, (short)5, (short)5)
                .AndAsync(APartnerOutAt_, (short)4, (short)5)
                .WhenAsync(OrderingBothMates)
                .Then(ThePetShouldStandAt_, (short)6, (short)5)
                .And(ThePartnerShouldStandAt_, (short)5, (short)4)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherPlayersPetIsIgnored()
        {
            await new Spec("An order naming another player's pet leaves that pet where it is")
                .GivenAsync(AnotherPlayersPetOutAt_, (short)5, (short)5)
                .WhenAsync(OrderingTheOtherPlayersPetTo_, (short)6, (short)4)
                .Then(TheOtherPlayersPetShouldStandAt_, (short)5, (short)5)
                .And(NothingShouldBeBroadcast)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnwalkableCellIsRefused()
        {
            await new Spec("A pet ordered onto a tall obstacle stays put")
                .GivenAsync(APetOutAt_, (short)5, (short)5)
                .And(TheCellAt_Holds_, (short)2, (short)2, (byte)9)
                .WhenAsync(OrderingTo_, (short)2, (short)2)
                .Then(ThePetShouldStandAt_, (short)5, (short)5)
                .And(NothingShouldBeBroadcast)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APetCrossesALowObstacle()
        {
            await new Spec("A pet may stand on an obstacle a player cannot, as long as it is not a tall one")
                .GivenAsync(APetOutAt_, (short)5, (short)5)
                .WhenAsync(OrderingTo_, (short)2, (short)2)
                .Then(ThePetShouldStandAt_, (short)2, (short)2)
                .ExecuteAsync();
        }

        private void TheCellAt_Holds_(short x, short y, byte cell) => _map.Map.Data[4 + y * _map.Map.Width + x] = cell;

        [TestMethod]
        public async Task ACellOutOfReachIsRefused()
        {
            await new Spec("A pet ordered further than one step stays put")
                .GivenAsync(APetOutAt_, (short)5, (short)5)
                .And(ThePetsSpeedIs_, (byte)5)
                .WhenAsync(OrderingTo_, (short)0, (short)0)
                .Then(ThePetShouldStandAt_, (short)5, (short)5)
                .And(NothingShouldBeBroadcast)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OrdersSentAtOnceDoNotAddUp()
        {
            await new Spec("A pet ordered many cells in one moment takes only as many as a hung connection can have held back")
                .GivenAsync(APetOutAt_, (short)5, (short)5)
                .WhenAsync(OrderingBackAndForth_Times, 40)
                .Then(ItShouldHaveWalked_Cells, 26)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APetWalksAsLongAsItKeepsItsPace()
        {
            await new Spec("A pet ordered one cell every 250 ms at speed 10 takes every step")
                .GivenAsync(APetOutAt_, (short)5, (short)5)
                .WhenAsync(OrderingACellEvery_Milliseconds_Times, 250, 40)
                .Then(ItShouldHaveWalked_Cells, 40)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EscortOrdersSentAtOnceDoNotAddUp()
        {
            await new Spec("An escort cannot be rushed ahead either")
                .Given(AnEscortLedBy_At_, _session, (short)5, (short)5)
                .WhenAsync(OrderingTheEscortBackAndForth_Times, 40)
                .Then(ItShouldHaveWalked_Cells, 26)
                .ExecuteAsync();
        }

        private int _cellsWalked;

        private Task OrderingBackAndForth_Times(int times) => WalkingACell(() => _pet.Entity.NotNull(), 0, times);

        private Task OrderingACellEvery_Milliseconds_Times(int milliseconds, int times) =>
            WalkingACell(() => _pet.Entity.NotNull(), milliseconds, times);

        private Task OrderingTheEscortBackAndForth_Times(int times) => WalkingACell(() => _escort, 0, times);

        private async Task WalkingACell(Func<IWalkedEntity> walker, int everyMilliseconds, int times)
        {
            for (var i = 0; i < times; i++)
            {
                World.Clock.AdvanceMilliseconds(everyMilliseconds);
                var before = walker().PositionX;
                await Order(_session, (walker().VisualId, (short)(before == 5 ? 6 : 5), 5));
                _cellsWalked += walker().PositionX == before ? 0 : 1;
            }
        }

        private void ItShouldHaveWalked_Cells(int cells) => Assert.AreEqual(cells, _cellsWalked);

        [TestMethod]
        public async Task ARootedPetStaysPut()
        {
            await new Spec("A pet held in place by an effect does not walk")
                .GivenAsync(APetOutAt_, (short)5, (short)5)
                .And(ThePetIsHeldInPlace)
                .WhenAsync(OrderingTo_, (short)6, (short)4)
                .Then(ThePetShouldStandAt_, (short)5, (short)5)
                .And(NothingShouldBeBroadcast)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASlowedPetTakesAShorterStep()
        {
            await new Spec("A slowed pet cannot take the step it takes at full speed")
                .GivenAsync(APetOutAt_, (short)5, (short)5)
                .And(ThePetsSpeedIs_, (byte)2)
                .WhenAsync(OrderingTo_, (short)2, (short)2)
                .Then(ThePetShouldStandAt_, (short)5, (short)5)
                .And(NothingShouldBeBroadcast)
                .ExecuteAsync();
        }

        private void ThePetIsHeldInPlace() =>
            _buffs.Setup(b => b.HasEffect(_pet.Entity.NotNull(), BCardEffect.MoveMovementImpossible)).Returns(true);

        private void ThePetsSpeedIs_(byte speed)
        {
            var pet = _pet.Entity.NotNull();
            pet.Speed = speed;
        }

        private void TheEscortsSpeedIs_(byte speed) => _escort.Speed = speed;

        [TestMethod]
        public async Task AMateKeptInTheMinilandIsIgnored()
        {
            await new Spec("A mate that is not in the team cannot be ordered")
                .Given(APetKeptInTheMiniland)
                .WhenAsync(OrderingTo_, (short)6, (short)4)
                .Then(NothingShouldBeBroadcast)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHiddenOwnersPetMoveIsSentToNobody()
        {
            await new Spec("An invisible owner's pet move is kept from the map, and the owner's client already drew it")
                .GivenAsync(APetOutAt_, (short)5, (short)5)
                .And(TheOwnerIsInvisible)
                .WhenAsync(OrderingTo_, (short)6, (short)4)
                .Then(ThePetShouldStandAt_, (short)6, (short)4)
                .And(NothingShouldBeBroadcast)
                .And(TheOwnerShouldNotBeSentThePetMove)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEscortWalksWhereItsLeaderOrders()
        {
            await new Spec("An escort following the player walks to the cell it is ordered to")
                .Given(AnEscortLedBy_At_, _session, (short)5, (short)5)
                .WhenAsync(OrderingTheEscortTo_, (short)6, (short)4)
                .Then(TheEscortShouldStandAt_, (short)6, (short)4)
                .And(TheMapShouldSeeTheEscortMove)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEscortOrderedTooFarStaysPut()
        {
            await new Spec("An escort ordered further than one step stays put")
                .Given(AnEscortLedBy_At_, _session, (short)5, (short)5)
                .And(TheEscortsSpeedIs_, (byte)5)
                .WhenAsync(OrderingTheEscortTo_, (short)0, (short)0)
                .Then(TheEscortShouldStandAt_, (short)5, (short)5)
                .And(TheMapShouldReceiveNoPacket)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnEscortLedByAnotherPlayerIsIgnored()
        {
            await new Spec("An order naming an escort that follows another player leaves it where it is")
                .Given(AnEscortLedBy_At_, _otherSession, (short)5, (short)5)
                .WhenAsync(OrderingTheEscortTo_, (short)6, (short)4)
                .Then(TheEscortShouldStandAt_, (short)5, (short)5)
                .And(NothingShouldBeBroadcast)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANpcNobodyLeadsIsIgnored()
        {
            await new Spec("An order naming an npc that follows nobody leaves it where it is")
                .Given(AnEscortLedBy_At_, (ClientSession?)null, (short)5, (short)5)
                .WhenAsync(OrderingTheEscortTo_, (short)6, (short)4)
                .Then(TheEscortShouldStandAt_, (short)5, (short)5)
                .And(NothingShouldBeBroadcast)
                .ExecuteAsync();
        }

        private NpcComponentBundle _escort;

        private void AnEscortLedBy_At_(ClientSession? leader, short x, short y)
        {
            _escort = _map.SummonNpc(new NpcMonsterDto { NpcMonsterVNum = 320, MaxHp = 10, Speed = 10 }, x, y);
            _escort.IsEscort = true;
            _escort.LeaderId = leader?.Character.CharacterId ?? 0;
            _map.LastPackets.Clear();
        }

        private Task OrderingTheEscortTo_(short x, short y) => Order(_session, (_escort.VisualId, x, y));

        private void TheEscortShouldStandAt_(short x, short y)
        {
            Assert.AreEqual((x, y), (_escort.PositionX, _escort.PositionY));
        }

        private void TheMapShouldReceiveNoPacket() => Assert.AreEqual(0, _map.LastPackets.Count);

        private void TheMapShouldSeeTheEscortMove()
        {
            var move = _map.LastPackets.OfType<MovePacket>().Single();
            Assert.AreEqual(VisualType.Npc, move.VisualType);
            Assert.AreEqual(_escort.VisualId, move.VisualEntityId);
        }

        private async Task APetOutAt_(short x, short y)
        {
            _pet = await OutMate(_session, TestMates.Pet(_session.Character.CharacterId), x, y);
        }

        private async Task APartnerOutAt_(short x, short y)
        {
            _partner = await OutMate(_session, TestMates.Partner(_session.Character.CharacterId), x, y);
        }

        private async Task AnotherPlayersPetOutAt_(short x, short y)
        {
            _otherPet = await OutMate(_otherSession, TestMates.Pet(_otherSession.Character.CharacterId), x, y);
        }

        private void APetKeptInTheMiniland()
        {
            _pet = TestMates.Pet(_session.Character.CharacterId, isTeamMember: false);
            _session.Character.Mates[_pet.MateTransportId] = _pet;
        }

        private void TheOwnerIsInvisible()
        {
            _session.Character.Invisible = true;
        }

        private async Task<Mate> OutMate(ClientSession owner, Mate mate, short x, short y)
        {
            mate.NpcMonster.Speed = 10;
            owner.Character.Mates[mate.MateTransportId] = mate;
            await mate.SpawnAsync(owner.Character, _map, x, y, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            _map.LastPackets.Clear();
            owner.LastPackets.Clear();
            return mate;
        }

        private Task OrderingTo_(short x, short y) => Order(_session, (_pet.MateTransportId, x, y));

        private Task OrderingTheOtherPlayersPetTo_(short x, short y) =>
            Order(_session, (_otherPet.MateTransportId, x, y));

        private Task OrderingBothMates() =>
            Order(_session, (_pet.MateTransportId, 6, 5), (_partner.MateTransportId, 5, 4));

        private async Task Order(ClientSession session, params (long Id, short X, short Y)[] orders)
        {
            foreach (var (id, x, y) in orders)
            {
                await _service.MoveAsync(session.Character, id, x, y);
            }
        }

        private void ThePetShouldStandAt_(short x, short y) => AssertStandsAt(_pet, x, y);

        private void ThePartnerShouldStandAt_(short x, short y) => AssertStandsAt(_partner, x, y);

        private void TheOtherPlayersPetShouldStandAt_(short x, short y) => AssertStandsAt(_otherPet, x, y);

        private static void AssertStandsAt(Mate mate, short x, short y)
        {
            Assert.AreEqual((x, y), (mate.Entity.NotNull().PositionX, mate.Entity.NotNull().PositionY));
        }

        private void TheMapShouldSeeThePetMoveTo_(short x, short y)
        {
            var move = _map.LastPackets.OfType<MovePacket>().Single();
            Assert.AreEqual(VisualType.Npc, move.VisualType);
            Assert.AreEqual(_pet.MateTransportId, move.VisualEntityId);
            Assert.AreEqual((x, y), (move.MapX, move.MapY));
            Assert.AreEqual(10, move.Speed);
        }

        private void NothingShouldBeBroadcast()
        {
            Assert.IsFalse(_map.LastPackets.OfType<MovePacket>().Any());
        }

        private void TheOwnerShouldNotBeSentThePetMove()
        {
            Assert.IsFalse(_session.LastPackets.OfType<MovePacket>().Any(s => s.VisualEntityId == _pet.MateTransportId));
        }
    }
}
