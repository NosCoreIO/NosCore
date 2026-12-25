//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.MinilandService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Groups;
using NosCore.Packets.ServerPackets.Mates;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Nrun
{
    [TestClass]
    public class PetManagementHandlerTests
    {
        private const short PetSkill = 664;

        private TestWorld World;
        private ClientSession _session;
        private Mock<IMinilandService> _miniland;
        private PetManagementHandler _handler;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.Level = 30;
            _miniland = World.Freeze<Mock<IMinilandService>>();
            World.Inject(new List<SkillDto> { new() { SkillVNum = PetSkill, SkillType = 5 } });
            World.Inject(new List<NpcMonsterSkillDto> { new() { NpcMonsterVNum = 333, SkillVNum = PetSkill } });
            _handler = World.UseReal<IPartnerSpecialistService, PartnerSpecialistService>()
                .UseReal<INpcCombatCatalog, NpcCombatCatalog>()
                .UseReal<IPetSkillBarService, PetSkillBarService>()
                .Create<PetManagementHandler>();
        }

        private GameObject.Services.MateService.Mate Add(GameObject.Services.MateService.Mate mate)
        {
            _session.Character.Mates[mate.MateTransportId] = mate;
            return mate;
        }

        private void InOwnMiniland()
        {
            var mapInstanceId = _session.Character.MapInstance.MapInstanceId;
            var ownerId = _session.Character.CharacterId;
            _miniland.Setup(s => s.GetMinilandFromMapInstanceId(mapInstanceId))
                .Returns(new Miniland { OwnerId = ownerId });
        }

        private Task RunAsync(short type, GameObject.Services.MateService.Mate mate) =>
            _handler.HandleAsync(_session, null, new NrunPacket
            {
                Runner = NrunRunnerType.PetManagement,
                Type = type,
                VisualType = VisualType.Monster,
                VisualId = mate.MateTransportId
            });

        private void BarRanOut() => World.Clock.Advance(Duration.FromSeconds(4));

        [TestMethod]
        public async Task JoiningTheTeamReplacesTheMateOfTheSameKind()
        {
            InOwnMiniland();
            var out1 = Add(TestMates.Pet(_session.Character.CharacterId));
            await out1.SpawnAsync(_session.Character, _session.Character.MapInstance, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            var home = Add(TestMates.Pet(_session.Character.CharacterId, false));
            var partner = Add(TestMates.Partner(_session.Character.CharacterId));

            await RunAsync(2, home);

            Assert.IsTrue(home.IsTeamMember);
            Assert.IsFalse(out1.IsTeamMember);
            Assert.IsTrue(partner.IsTeamMember);
            Assert.AreEqual((short)5, out1.MapX);
            Assert.IsNotNull(out1.Entity, "The replaced pet stays in the Miniland.");
            Assert.IsTrue(_session.LastPackets.OfType<PinitPacket>().Any());
        }

        [TestMethod]
        public async Task ATeamChangeShowsInThePartnerWindowOfBoth()
        {
            InOwnMiniland();
            var replaced = Add(TestMates.Partner(_session.Character.CharacterId));
            var joining = Add(TestMates.Partner(_session.Character.CharacterId, false));

            await RunAsync(2, joining);

            var sheets = _session.LastPackets.OfType<ScnPacket>().ToDictionary(s => s.TransportId, s => s.IsTeamMember);
            Assert.IsTrue(sheets[joining.MateTransportId]);
            Assert.IsFalse(sheets[replaced.MateTransportId]);
        }

        [TestMethod]
        public async Task APetJoiningTheTeamBringsItsSkillBar()
        {
            InOwnMiniland();
            var home = Add(TestMates.Pet(_session.Character.CharacterId, false));
            await home.SpawnAsync(_session.Character, _session.Character.MapInstance, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());

            await RunAsync(2, home);

            var bar = _session.LastPackets.OfType<PetskiPacket>().Last();
            Assert.AreEqual((PetSkill, (short?)-1, (short?)-1), (bar.FirstSkillVNum, bar.SecondSkillVNum, bar.ThirdSkillVNum));
        }

        [TestMethod]
        public async Task APetSentHomeTakesItsSkillBarAway()
        {
            InOwnMiniland();
            var pet = Add(TestMates.Pet(_session.Character.CharacterId));
            await pet.SpawnAsync(_session.Character, _session.Character.MapInstance, 6, 7, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());

            await RunAsync(4, pet);

            var bar = _session.LastPackets.OfType<PetskiPacket>().Last();
            Assert.AreEqual(((short)-2, (short?)null, (short?)null), (bar.FirstSkillVNum, bar.SecondSkillVNum, bar.ThirdSkillVNum));
        }

        [TestMethod]
        public async Task ATransformedPartnerSentHomeTurnsBack()
        {
            InOwnMiniland();
            var partner = Add(TestMates.Partner(_session.Character.CharacterId));
            await partner.SpawnAsync(_session.Character, _session.Character.MapInstance, 6, 7, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            partner.SpecialistMorph = 2041;

            await RunAsync(4, partner);

            Assert.IsNull(partner.SpecialistMorph);
            Assert.AreEqual(10, _session.LastPackets.OfType<PsdPacket>().Single().SpCooldown);
        }

        [TestMethod]
        public async Task TheOwnerIsToldWhenThePartnersSideEffectEnds()
        {
            InOwnMiniland();
            var partner = Add(TestMates.Partner(_session.Character.CharacterId));
            await partner.SpawnAsync(_session.Character, _session.Character.MapInstance, 6, 7, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            partner.SpecialistMorph = 2041;
            await RunAsync(4, partner);

            World.Clock.AdvanceSeconds(30);

            Assert.IsTrue(SpinWait.SpinUntil(() => _session.LastPackets.OfType<PsdPacket>().Any(p => p.SpCooldown == 0),
                TimeSpan.FromSeconds(30)), "the cooldown bar is cleared");
            Assert.IsTrue(_session.LastPackets.OfType<SayiPacket>().Any(p => p.Message == Game18NConstString.SideEffectTransformationVanished));
        }

        [TestMethod]
        public async Task AMateAboveTheOwnersLevelCannotJoin()
        {
            InOwnMiniland();
            var strong = Add(TestMates.Pet(_session.Character.CharacterId, false, level: 50));

            await RunAsync(2, strong);

            Assert.IsFalse(strong.IsTeamMember);
            Assert.AreEqual(Game18NConstString.CantSetNosmateWithHigherLevel,
                _session.LastPackets.OfType<MsgiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task InTheMinilandAMateIsSentHomeAtOnce()
        {
            InOwnMiniland();
            var pet = Add(TestMates.Pet(_session.Character.CharacterId));
            await pet.SpawnAsync(_session.Character, _session.Character.MapInstance, 6, 7, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());

            await RunAsync(4, pet);

            Assert.IsFalse(pet.IsTeamMember);
            Assert.AreEqual(((short)6, (short)7), (pet.MapX, pet.MapY));
            Assert.IsFalse(_session.LastPackets.OfType<QnaiPacket>().Any());
        }

        [TestMethod]
        public async Task ElsewhereSendingAMateHomeAsksFirst()
        {
            var pet = Add(TestMates.Pet(_session.Character.CharacterId));

            await RunAsync(4, pet);

            var question = _session.LastPackets.OfType<QnaiPacket>().Single();
            Assert.AreEqual(Game18NConstString.AskMateReturn, question.Question);
            Assert.AreEqual((short)5, ((NrunPacket)question.YesPacket.NotNull()).Type);
            Assert.IsTrue(pet.IsTeamMember);
        }

        [TestMethod]
        public async Task ConfirmingStartsTheBarAndItsEndSendsTheMateHome()
        {
            var pet = Add(TestMates.Pet(_session.Character.CharacterId));
            await pet.SpawnAsync(_session.Character, _session.Character.MapInstance, 6, 7, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());

            await RunAsync(5, pet);
            var bar = _session.LastPackets.OfType<DelayPacket>().Single();
            Assert.AreEqual(DelayPacketType.BackToMiniland, bar.Type);
            Assert.AreEqual((short)6, ((NrunPacket)bar.Packet.NotNull()).Type);

            BarRanOut();
            await RunAsync(6, pet);

            Assert.IsFalse(pet.IsTeamMember);
            Assert.IsNull(pet.Entity);
            Assert.IsTrue(_session.Character.MapInstance.LastPackets.OfType<OutPacket>()
                .Any(s => s.VisualId == pet.MateTransportId));
            Assert.AreEqual(Game18NConstString.SentBackToMiniland,
                _session.LastPackets.OfType<MsgiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task TheBarsFollowUpIsIgnoredWithoutABar()
        {
            var pet = Add(TestMates.Pet(_session.Character.CharacterId));

            await RunAsync(6, pet);

            Assert.IsTrue(pet.IsTeamMember);
        }

        [TestMethod]
        public async Task SummoningIsRefusedWhileAMateOfTheSameKindIsOut()
        {
            Add(TestMates.Pet(_session.Character.CharacterId));
            var home = Add(TestMates.Pet(_session.Character.CharacterId, false));

            await RunAsync(7, home);

            Assert.AreEqual(Game18NConstString.PetAlreadyAccompanying,
                _session.LastPackets.OfType<MsgiPacket>().Single().Message);
            Assert.IsFalse(_session.LastPackets.OfType<DelayPacket>().Any());
        }

        [TestMethod]
        public async Task ASummonedMateAppearsNextToTheOwner()
        {
            var home = Add(TestMates.Partner(_session.Character.CharacterId, false));

            await RunAsync(7, home);
            var bar = _session.LastPackets.OfType<DelayPacket>().Single();
            Assert.AreEqual(DelayPacketType.Invocation, bar.Type);
            Assert.AreEqual((short)8, ((NrunPacket)bar.Packet.NotNull()).Type);
            BarRanOut();
            await RunAsync(8, home);

            Assert.IsTrue(home.IsTeamMember);
            Assert.IsNotNull(home.Entity);
            Assert.IsTrue(Math.Abs(home.Entity.NotNull().PositionX - _session.Character.PositionX) <= 1);
            Assert.AreEqual(Game18NConstString.MateSummoned,
                _session.LastPackets.OfType<MsgiPacket>().Single().Message);
            Assert.AreEqual(Game18NConstString.MateSummoned,
                _session.LastPackets.OfType<SayiPacket>().Single().Message);
        }

        [TestMethod]
        public async Task AMateSentHomeWhileItRecoversComesBackRested()
        {
            var pet = Add(TestMates.Pet(_session.Character.CharacterId));
            pet.TryKnockOut(World.Clock.GetCurrentInstant().Plus(Duration.FromMinutes(3)));

            await RunAsync(5, pet);
            BarRanOut();
            await RunAsync(6, pet);
            await RunAsync(7, pet);
            BarRanOut();
            await RunAsync(9, pet);

            Assert.AreEqual(MateState.WithOwner, pet.State);
            Assert.AreEqual(pet.MaxHp, pet.Entity.NotNull().Hp);
        }

        [TestMethod]
        public async Task ARecoveringMateAskedToJoinAgainStaysAway()
        {
            InOwnMiniland();
            var pet = Add(TestMates.Pet(_session.Character.CharacterId));
            pet.TryKnockOut(World.Clock.GetCurrentInstant().Plus(Duration.FromMinutes(3)));

            await RunAsync(2, pet);

            Assert.AreEqual(MateState.Recovering, pet.State);
            Assert.IsNull(pet.Entity);
        }

        [TestMethod]
        public async Task AnotherPlayersMateIsIgnored()
        {
            var foreign = TestMates.Pet(_session.Character.CharacterId + 1, false);

            await RunAsync(2, foreign);

            Assert.IsFalse(foreign.IsTeamMember);
            Assert.AreEqual(0, _session.LastPackets.Count);
        }

        [TestMethod]
        [DataRow((short)2, DisplayName = "joining")]
        [DataRow((short)7, DisplayName = "summoning")]
        public async Task ADisgracedPlayerCannotBringAMate(short action)
        {
            InOwnMiniland();
            _session.Character.Dignity = -801;
            var home = Add(TestMates.Pet(_session.Character.CharacterId, false));

            await RunAsync(action, home);

            Assert.IsFalse(home.IsTeamMember);
            Assert.AreEqual(Game18NConstString.DignityTooLawForNosmate,
                _session.LastPackets.OfType<MsgiPacket>().Single().Message);
            Assert.IsFalse(_session.LastPackets.OfType<DelayPacket>().Any());
        }

        [TestMethod]
        public async Task APlayerOneTierAboveStillBringsAMate()
        {
            InOwnMiniland();
            _session.Character.Dignity = -800;
            var home = Add(TestMates.Pet(_session.Character.CharacterId, false));

            await RunAsync(2, home);

            Assert.IsTrue(home.IsTeamMember);
        }

        [TestMethod]
        public async Task AMateStandingInTheMinilandHasItsSpeedWorkedOutWhenItJoins()
        {
            InOwnMiniland();
            var events = World.Freeze<Mock<IGameEventDispatcher>>();
            _handler = World.Create<PetManagementHandler>();
            var home = Add(TestMates.Partner(_session.Character.CharacterId, false));
            await home.SpawnAsync(_session.Character, _session.Character.MapInstance, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());

            await RunAsync(2, home);

            events.Verify(e => e.RaiseAsync(It.Is<MovementConditionChangedEvent>(m => m.Target.VisualId == home.MateTransportId)), Times.Once);
        }

        [TestMethod]
        [DataRow(false, DisplayName = "not on the map")]
        [DataRow(true, DisplayName = "from the Miniland floor")]
        public async Task AMateJoiningARiderWaitsOffTheMap(bool standing)
        {
            InOwnMiniland();
            var home = Add(TestMates.Pet(_session.Character.CharacterId, false));
            if (standing)
            {
                await home.SpawnAsync(_session.Character, _session.Character.MapInstance, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            }

            _session.Character.Mount();

            await RunAsync(2, home);

            Assert.IsTrue(home.IsTeamMember);
            Assert.IsNull(home.Entity);
        }

        [TestMethod]
        public async Task ARidersMateSentHomeInTheMinilandStandsOnItsSpot()
        {
            InOwnMiniland();
            var pet = Add(TestMates.Pet(_session.Character.CharacterId));
            pet.MapX = 6;
            pet.MapY = 7;
            _session.Character.Mount();

            await RunAsync(4, pet);

            Assert.IsFalse(pet.IsTeamMember);
            Assert.AreEqual(((short)6, (short)7), (pet.Entity.NotNull().PositionX, pet.Entity.NotNull().PositionY));
        }

        [TestMethod]
        public async Task AMateWithoutASummoningBookIsNotSummoned()
        {
            var home = Add(TestMates.Pet(_session.Character.CharacterId, false));
            home.IsSummonable = false;

            await RunAsync(7, home);

            Assert.IsFalse(_session.LastPackets.OfType<DelayPacket>().Any());
        }

        [TestMethod]
        public async Task AMateOnlyJoinsInTheOwnersMiniland()
        {
            var home = Add(TestMates.Pet(_session.Character.CharacterId, false));

            await RunAsync(2, home);

            Assert.IsFalse(home.IsTeamMember);
        }
    }
}
