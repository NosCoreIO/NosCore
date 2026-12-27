//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Messaging.Events;
using NosCore.Algorithm.LoyaltyService;
using System.Collections.Generic;
using NosCore.Algorithm.CaptureRateService;
using NosCore.Data.Enumerations.Map;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.MateExperienceService;
using NosCore.Dao.Interfaces;
using NosCore.Core.Services.IdService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using Mate = NosCore.GameObject.Services.MateService.Mate;
using MateStatsService = NosCore.GameObject.Services.MateService.MateStatsService;
using MateServiceImpl = NosCore.GameObject.Services.MateService.MateService;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class CaptureServiceTests
    {
        private TestWorld World;
        private ClientSession _session;
        private MonsterComponentBundle _monster;
        private Mock<IRandomProvider> _random;
        private CaptureService _service;
        private MateServiceImpl _mateService;

        private static readonly SkillInfo Capture = new(209, 16, 150, 15, -1, 0, 0, default, 1, 0, 0, 0, 0,
            new List<BCardDto>
            {
                new() { Type = BCardEffect.CaptureCaptureAnimal.Type(), SubType = BCardEffect.CaptureCaptureAnimal.SubType() }
            }, CastAnimation: -1);

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.Level = 10;
            var map = _session.Character.MapInstance;
            var name = new I18NString();
            name[RegionType.EN] = "Chicken";
            var creature = new NpcMonsterDto { NpcMonsterVNum = 333, Level = 1, MaxHp = 100, MaxMp = 10, Name = name, CanCatch = true };
            _monster = new MonsterComponentBundle(
                map.EcsWorld.CreateMonster(9001, creature, map, 12, 14, 2, 12, 14, false, true, false), map.EcsWorld);
            _monster.Hp = 40;
            _session.Character.PositionX = 12;
            _session.Character.PositionY = 13;

            _random = new Mock<IRandomProvider>();
            _random.Setup(r => r.Next(0, 100)).Returns(0);
            World.UseRealHandlersOf<MovementConditionChangedEvent>();
            _mateService = new MateServiceImpl(World.MateDao, new NpcMonsterCatalog(new List<NpcMonsterDto> { creature }),
                new IdService<Mate>(2000000), World.Create<MateStatsService>(), NullLogger<MateServiceImpl>.Instance, TestLocalizers.Log,
                new NosCore.GameObject.Services.MateService.PartnerSkillCatalog(new()), new LoyaltyService(), World.Create<IGameEventDispatcher>(), World.Create<NosCore.GameObject.Services.MateService.TeamPresenceService>(), World.Create<ICardCatalog>());
            _service = new CaptureService(_mateService,
                World.Create<IGameEventDispatcher>(), World.Clock, _random.Object,
                World.DistanceCalculator,
                World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>(), new CaptureRateService(), new LoyaltyService(), World.Create<NosCore.GameObject.Services.MateService.TeamPresenceService>());

            map.LastPackets.Clear();
            _session.LastPackets.Clear();
        }

        private bool _counted;

        private async Task Catching() => _counted = await _service.TryCaptureAsync(_session.Character, _monster, Capture);

        [TestMethod]
        public async Task ACaughtPetThatJoinsTheTeamBringsItsSkillBar()
        {
            const short petSkill = 1050;
            World.Inject(new List<SkillDto> { new() { SkillVNum = petSkill, SkillType = 5 } });
            World.Inject(new List<NpcMonsterSkillDto> { new() { NpcMonsterVNum = 333, SkillVNum = petSkill } });
            World.UseReal<INpcCombatCatalog, NpcCombatCatalog>()
                .UseReal<NosCore.GameObject.Services.MateService.IPetSkillBarService, NosCore.GameObject.Services.MateService.PetSkillBarService>();
            var service = new CaptureService(_mateService, World.Create<IGameEventDispatcher>(), World.Clock, _random.Object,
                World.DistanceCalculator, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>(), new CaptureRateService(),
                new LoyaltyService(), World.Create<NosCore.GameObject.Services.MateService.TeamPresenceService>());

            await service.TryCaptureAsync(_session.Character, _monster, Capture);

            Assert.AreEqual(petSkill, _session.LastPackets.OfType<PetskiPacket>().Last().FirstSkillVNum);
        }

        private Mate? Caught => _session.Character.Mates.Values.SingleOrDefault(s => s.VNum == 333);

        [TestMethod]
        public async Task TheFirstPetComesOutWhereTheMonsterStood()
        {
            await Catching();

            Assert.IsNotNull(Caught);
            Assert.IsTrue(Caught.IsTeamMember);
            Assert.AreEqual(3000, Caught.Loyalty, "every fresh catch in the recording starts at 3000");
            var spawn = _session.Character.MapInstance.LastPackets.OfType<InPacket>().Single(s => s.VisualId == Caught.MateTransportId);
            Assert.AreEqual(((short)12, (short)14), (spawn.PositionX, spawn.PositionY));
        }

        [TestMethod]
        public async Task ASuccessfulCaptureTellsTheOwnerInTheRecordedOrder()
        {
            await Catching();

            var order = _session.LastPackets
                .Where(p => p is CtlPacket or MsgiPacket or PclearPacket or PinitPacket)
                .Select(p => p.NotNull().GetType().Name)
                .ToArray();
            CollectionAssert.AreEqual(
                new[] { nameof(CtlPacket), nameof(MsgiPacket), nameof(PclearPacket), nameof(PinitPacket), nameof(PclearPacket) },
                order);
            Assert.AreEqual(Game18NConstString.CaptureSuccessful, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
            Assert.IsTrue(_session.Character.MapInstance.LastPackets.OfType<EffectPacket>().Any(e => e.Id == 197));
        }

        [TestMethod]
        public async Task ACaughtMonsterLeavesTheMapAsAMonster()
        {
            await Catching();

            var removed = _session.Character.MapInstance.LastPackets.OfType<OutPacket>().Single();
            Assert.AreEqual(VisualType.Monster, removed.VisualType);
            Assert.AreEqual(_monster.VisualId, removed.VisualId);
        }

        [TestMethod]
        public async Task ASuccessfulCapturePlaysTheCaptureAnimation()
        {
            await Catching();

            var map = _session.Character.MapInstance.LastPackets.ToList();
            var su = map.OfType<SuPacket>().Single();
            Assert.AreEqual(_monster.VisualId, su.TargetId);
            Assert.AreEqual(15, su.AttackAnimation);
            Assert.IsNull(su.SkillVnum);
            Assert.IsTrue(su.TargetIsAlive, "the recording shows the monster alive in the animation");
            Assert.AreEqual(40, su.HpPercentage);
            Assert.AreEqual(SuPacketHitMode.NoDamageSuccess, su.HitMode);
            Assert.IsTrue(map.IndexOf(su) < map.FindIndex(p => p is EffectPacket), "the animation comes before the sparkle");
        }

        [TestMethod]
        public async Task AFailedRollPlaysTheFailAnimation()
        {
            _random.Setup(r => r.Next(0, 100)).Returns(95);

            await Catching();

            Assert.AreEqual(16, _session.Character.MapInstance.LastPackets.OfType<SuPacket>().Single().AttackAnimation);
        }

        [TestMethod]
        public async Task TheNewPetGetsItsBarAndSpeedAfterThePanel()
        {
            await Catching();

            var sent = _session.LastPackets.ToList();
            var panel = sent.FindIndex(p => p is PinitPacket);
            Assert.IsTrue(sent.FindIndex(p => p is CondPacket c && c.VisualId == Caught.NotNull().MateTransportId) > panel);
            Assert.IsTrue(sent.FindIndex(p => p is PstPacket b && b.VisualId == Caught.NotNull().MateTransportId) > panel);
        }

        [TestMethod]
        public async Task AMonsterBeingCaughtCannotBeCaughtTwice()
        {
            // A second capture lands while the first is still being told.
            var events = new Mock<IGameEventDispatcher>();
            CaptureService? service = null;
            var reentered = false;
            events.Setup(e => e.RaiseAsync(It.IsAny<NosCore.GameObject.Messaging.Events.EntityCapturedEvent>()))
                .Returns(async () =>
                {
                    if (!reentered)
                    {
                        reentered = true;
                        await service.NotNull().TryCaptureAsync(_session.Character, _monster, Capture);
                    }
                });
            service = new CaptureService(_mateService, events.Object,
                World.Clock, _random.Object, World.DistanceCalculator,
                World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>(), new CaptureRateService(), new LoyaltyService(), World.Create<NosCore.GameObject.Services.MateService.TeamPresenceService>());

            await service.TryCaptureAsync(_session.Character, _monster, Capture);

            Assert.AreEqual(1, _session.Character.Mates.Count);
        }

        [TestMethod]
        public async Task AMonsterOutOfTheSkillsReachIsNotCaught()
        {
            await new Spec("A capture cast at a monster beyond the skill's range releases the client and catches nothing")
                .Given(TheCharacterStands_CellsAway, (short)6)
                .WhenAsync(Catching)
                .Then(NothingIsCaught)
                .And(TheCastIsCancelled)
                .And(TheAttemptCostsNothing)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonsterWithinTheSkillsReachIsCaught()
        {
            await new Spec("A capture cast at a monster within the skill's range goes through")
                .Given(TheCharacterStands_CellsAway, (short)2)
                .WhenAsync(Catching)
                .Then(ThePetIsCaught)
                .ExecuteAsync();
        }

        private void TheCharacterStands_CellsAway(short cells)
        {
            _session.Character.PositionX = _monster.PositionX;
            _session.Character.PositionY = (short)(_monster.PositionY - cells);
        }

        private void NothingIsCaught() => Assert.IsNull(Caught);

        private void ThePetIsCaught() => Assert.IsNotNull(Caught);

        private void TheCastIsCancelled() =>
            PacketAssert.AreEqual(new CancelPacket { Type = CancelPacketType.CancelAutoAttack, TargetId = 16 },
                _session.LastPackets.OfType<CancelPacket>().Single());

        private void TheAttemptCostsNothing()
        {
            Assert.IsFalse(_counted);
            Assert.IsFalse(_session.Character.MapInstance.LastPackets.OfType<CtPacket>().Any());
        }

        [TestMethod]
        [DataRow(MapInstanceType.RaidInstance)]
        [DataRow(MapInstanceType.ArenaInstance)]
        [DataRow(MapInstanceType.Act4Instance)]
        [DataRow(MapInstanceType.IceBreakerInstance)]
        public async Task NothingIsCaughtOutsideTheOpenMapsAndTimeSpaces(MapInstanceType type)
        {
            _session.Character.MapInstance.MapInstanceType = type;

            await Catching();

            Assert.IsNull(Caught);
            Assert.AreEqual(Game18NConstString.CanNotCaptureHere, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
            Assert.IsTrue(_monster.IsAlive);
        }

        [TestMethod]
        public async Task NothingIsCaughtInGlacernon()
        {
            _session.Character.MapInstance.IsAct4 = true;

            await Catching();

            Assert.IsNull(Caught);
            Assert.AreEqual(Game18NConstString.CanNotCaptureHere, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task AMonsterIsCaughtInATimeSpace()
        {
            _session.Character.MapInstance.MapInstanceType = MapInstanceType.TimeSpaceInstance;

            await Catching();

            Assert.IsNotNull(Caught);
        }

        [TestMethod]
        public async Task ARefusedCaptureEndsTheCastWithTheSkill()
        {
            _monster.Hp = 60;

            await Catching();

            Assert.IsTrue(_counted, "a refusal for the monster's health still costs the attempt");
            var sent = _session.LastPackets.ToList();
            var cancel = sent.OfType<CancelPacket>().Single();
            PacketAssert.AreEqual(new CancelPacket { Type = CancelPacketType.CancelAutoAttack, TargetId = 209 }, cancel);
            Assert.IsTrue(sent.IndexOf(cancel) > sent.FindIndex(p => p is MsgiPacket), "the reason comes first");
        }

        [TestMethod]
        public async Task ARefusedCaptureStillPlaysTheCast()
        {
            _monster.Hp = 60;

            await Catching();

            PacketAssert.AreEqual(new CtPacket
            {
                VisualType = VisualType.Player,
                VisualId = _session.Character.VisualId,
                TargetVisualType = VisualType.Monster,
                TargetId = _monster.VisualId,
                CastAnimationId = -1,
                CastEffect = -1,
                SkillId = 209
            }, _session.Character.MapInstance.LastPackets.OfType<CtPacket>().Single());
        }

        [TestMethod]
        public async Task CapturingSomethingThatIsNotAMonsterCostsNothing()
        {
            var other = await World.CreateSessionAsync();

            Assert.IsFalse(await _service.TryCaptureAsync(_session.Character, other.Character, Capture));
            PacketAssert.AreEqual(new CancelPacket { Type = CancelPacketType.CancelAutoAttack, TargetId = 16 },
                _session.LastPackets.OfType<CancelPacket>().Single());
        }

        [TestMethod]
        public async Task TheQuestHearsOfTheCaptureRightAfterTheSuccessMessage()
        {
            var events = new Mock<IGameEventDispatcher>();
            var sentWhenRaised = -1;
            events.Setup(e => e.RaiseAsync(It.IsAny<NosCore.GameObject.Messaging.Events.EntityCapturedEvent>()))
                .Callback(() => sentWhenRaised = _session.LastPackets.Count)
                .Returns(Task.CompletedTask);
            var service = new CaptureService(_mateService, events.Object, World.Clock, _random.Object,
                World.DistanceCalculator, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>(), new CaptureRateService(), new LoyaltyService(), World.Create<NosCore.GameObject.Services.MateService.TeamPresenceService>());

            await service.TryCaptureAsync(_session.Character, _monster, Capture);

            var sent = _session.LastPackets.ToList();
            Assert.AreEqual(sent.FindIndex(p => p is MsgiPacket) + 1, sentWhenRaised,
                "the quest progress follows the success message, before the pet panel");
        }

        [TestMethod]
        public async Task ACaptureThatGoesOffIsNotCancelled()
        {
            await Catching();

            Assert.IsFalse(_session.LastPackets.OfType<CancelPacket>().Any(), "the animation already resolves the cast");
        }

        [TestMethod]
        public async Task WithAPetAlreadyOutTheNewOneStaysInTheList()
        {
            var alreadyOut = TestMates.Pet(_session.Character.CharacterId, vnum: 200);
            _session.Character.Mates[alreadyOut.MateTransportId] = alreadyOut;

            await Catching();

            Assert.IsFalse(Caught.NotNull().IsTeamMember);
            Assert.IsFalse(_session.LastPackets.OfType<PinitPacket>().Any());
            Assert.IsFalse(_session.Character.MapInstance.LastPackets.OfType<InPacket>().Any());
        }

        [TestMethod]
        public async Task ASecondCaptureLeavesTheFirstPetOut()
        {
            await Catching();
            var map = _session.Character.MapInstance;
            var second = new MonsterComponentBundle(
                map.EcsWorld.CreateMonster(9002, _monster.NpcMonster, map, 13, 14, 2, 13, 14, false, true, false), map.EcsWorld);
            second.Hp = 40;

            await _service.TryCaptureAsync(_session.Character, second, Capture);

            Assert.AreEqual(2, _session.Character.Mates.Count);
            Assert.AreEqual(1, _session.Character.Mates.Values.Count(s => s.IsTeamMember));
        }

        [TestMethod]
        public async Task ACaptureWithEveryPetSlotTakenIsRefused()
        {
            _session.Character.MaxMateCount = 1;
            var alreadyOwned = TestMates.Pet(_session.Character.CharacterId, vnum: 200);
            _session.Character.Mates[alreadyOwned.MateTransportId] = alreadyOwned;

            await Catching();

            Assert.IsNull(Caught);
            Assert.AreEqual(Game18NConstString.MaxPets, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
            Assert.IsTrue(_session.LastPackets.OfType<CancelPacket>().Any(), "a refused cast must release the client");
        }

        [TestMethod]
        public async Task AFailedRollSaysSoAndCatchesNothing()
        {
            _random.Setup(r => r.Next(0, 100)).Returns(95);

            await Catching();

            Assert.IsNull(Caught);
            Assert.AreEqual(Game18NConstString.CaptureFailed, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task AMonsterAboveTheOwnersLevelIsRefused()
        {
            _session.Character.Level = 1;
            var map = _session.Character.MapInstance;
            var strong = new NpcMonsterDto { NpcMonsterVNum = 334, Level = 5, MaxHp = 100, Name = _monster.NpcMonster.Name, CanCatch = true };
            var monster = new MonsterComponentBundle(
                map.EcsWorld.CreateMonster(9003, strong, map, 13, 14, 2, 13, 14, false, true, false), map.EcsWorld);
            monster.Hp = 10;

            await _service.TryCaptureAsync(_session.Character, monster, Capture);

            Assert.AreEqual(Game18NConstString.CaptureToHighLevel, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
            Assert.IsTrue(_session.LastPackets.OfType<CancelPacket>().Any(), "a refused cast must release the client");
        }

        [TestMethod]
        public async Task AMonsterAtTheOwnersLevelIsRefused()
        {
            _session.Character.Level = 1;

            await Catching();

            Assert.IsNull(Caught);
            Assert.IsTrue(_monster.IsAlive);
            Assert.AreEqual(Game18NConstString.CaptureToHighLevel, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task AMonsterTheDataMarksUncatchableIsRefused()
        {
            _monster.NpcMonster.CanCatch = false;

            await Catching();

            Assert.IsNull(Caught);
            Assert.IsTrue(_monster.IsAlive);
            Assert.AreEqual(Game18NConstString.CanNotCaptureMonster1, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
            Assert.IsTrue(_session.LastPackets.OfType<CancelPacket>().Any(), "a refused cast must release the client");
        }

        [TestMethod]
        public async Task AHealthyMonsterIsRefused()
        {
            _monster.Hp = 60;

            await Catching();

            Assert.IsNull(Caught);
            Assert.AreEqual(Game18NConstString.CaptureTooMuchLife, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task AMonsterAtExactlyHalfHealthIsCaught()
        {
            _monster.Hp = 50;

            await Catching();

            Assert.IsNotNull(Caught);
            Assert.AreEqual(Game18NConstString.CaptureSuccessful, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task AMonsterJustAboveHalfHealthIsRefused()
        {
            var map = _session.Character.MapInstance;
            var creature = new NpcMonsterDto { NpcMonsterVNum = 335, Level = 1, MaxHp = 1001, Name = _monster.NpcMonster.Name, CanCatch = true };
            var monster = new MonsterComponentBundle(
                map.EcsWorld.CreateMonster(9004, creature, map, 13, 14, 2, 13, 14, false, true, false), map.EcsWorld);
            monster.Hp = 501;

            await _service.TryCaptureAsync(_session.Character, monster, Capture);

            Assert.IsTrue(monster.IsAlive);
            Assert.AreEqual(Game18NConstString.CaptureTooMuchLife, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task AMonsterRecordedJustUnderHalfHealthIsCaught()
        {
            _monster.MaxHp = 765;
            _monster.Hp = 373;

            await Catching();

            Assert.IsNotNull(Caught);
            Assert.AreEqual(Game18NConstString.CaptureSuccessful, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task AMonsterRecordedAboveHalfHealthIsRefused()
        {
            _monster.MaxHp = 513;
            _monster.Hp = 294;

            await Catching();

            Assert.IsNull(Caught);
            Assert.AreEqual(Game18NConstString.CaptureTooMuchLife, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task ADisgracedPlayerCannotCapture()
        {
            _session.Character.Dignity = -401;

            await Catching();

            Assert.IsNull(Caught);
            Assert.IsTrue(_monster.IsAlive);
            Assert.AreEqual(Game18NConstString.DignityTooLowToCapture, _session.LastPackets.OfType<MsgiPacket>().Single().Message);
            Assert.IsTrue(_session.LastPackets.OfType<CancelPacket>().Any(), "a refused cast must release the client");
        }

        [TestMethod]
        public async Task APlayerOneTierAboveStillCaptures()
        {
            _session.Character.Dignity = -400;

            await Catching();

            Assert.IsNotNull(Caught);
        }
    }
}
