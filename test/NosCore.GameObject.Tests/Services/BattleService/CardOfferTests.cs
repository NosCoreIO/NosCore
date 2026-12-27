//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class CardOfferTests
    {
        private const short Fetters = 1187;
        private const short FettersCard = 608;
        private const short Flame = 1191;
        private const short Ice = 1192;
        private const short NoElement = 1195;
        private const short SpiritLance = 1190;

        private TestWorld World;
        private ClientSession _session;

        private PlayerComponentBundle Player => _session.Character;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            Learn(Fetters, 7);
            Learn(SpiritLance, 10);
            Learn(Flame, 11);
            Learn(Ice, 12);
            Learn(NoElement, 15);
            var catalog = World.Freeze<Mock<ICardCatalog>>();
            catalog.Setup(c => c.GetCardBCards(FettersCard)).Returns([EndsWithTheFirstHit, Opens(Flame), Opens(Ice), Opens(NoElement)]);
            foreach (var element in new[] { Flame, Ice, NoElement })
            {
                catalog.Setup(c => c.GetOfferingCard(element)).Returns(FettersCard);
            }

            World.Freeze<Mock<ISkillCastService>>()
                .Setup(s => s.Cooldown(It.IsAny<PlayerComponentBundle>(), It.IsAny<short>(), It.IsAny<short>(), It.IsAny<byte>(), It.IsAny<long>()))
                .Returns(Duration.FromSeconds(12));
            _session.LastPackets.Clear();
        }

        private static BCardDto EndsWithTheFirstHit => Line(BCardEffect.BuffEndsAfterHitCount, 1, FettersCard);

        private static BCardDto Opens(short skill) => Line(BCardEffect.MeditationSkillCausingChance, 100, skill);

        private static BCardDto Line(BCardEffect effect, int first, int second) =>
            new() { CardId = FettersCard, Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second };

        private void Learn(short vnum, short castId) => Player.Skills[vnum] = new CharacterSkill
        {
            SkillVNum = vnum,
            Skill = new SkillDto { SkillVNum = vnum, CastId = castId, SkillType = 1, Cooldown = 120 },
        };

        private Task CastAsync(short vnum, params BCardDto[] cards) =>
            World.Create<CardOfferService>().FollowCastAsync(Player, new SkillInfo(vnum, Player.Skills[vnum].Skill.CastId, 0, 0, 0, 0, 0,
                TargetHitType.SingleTargetHit, 0, 0, SkillReach.SelfSkill, 0, 0, cards));

        private Task BreakFettersAsync() => World.Create<CardOfferService>().OfferAsync(Player, FettersCard);

        private bool Refuses(short castId) => World.Create<CardOfferService>().Refuses(Player, castId);

        [TestMethod]
        public async Task ABrokenCardOpensEverySkillItNames()
        {
            await BreakFettersAsync();

            var offers = _session.LastPackets.OfType<MslotPacket>().ToList();
            Assert.HasCount(3, offers);
            PacketAssert.AreEqual(new MslotPacket { SkillCastId = Flame, KeyId = (KeyBind)0 }, offers[0]);
            PacketAssert.AreEqual(new MslotPacket { SkillCastId = Ice, KeyId = (KeyBind)1 }, offers[1]);
            PacketAssert.AreEqual(new MslotPacket { SkillCastId = NoElement, KeyId = (KeyBind)2 }, offers[2]);
        }

        [TestMethod]
        public async Task AnOfferedSkillIsRefusedUntilItsCardBreaks()
        {
            Assert.IsTrue(Refuses(11));
            Assert.IsFalse(Refuses(10));

            await BreakFettersAsync();

            Assert.IsFalse(Refuses(11));
        }

        [TestMethod]
        public async Task CastingOneStartsTheCooldownOfTheOthersAndLeavesThemOffered()
        {
            await BreakFettersAsync();
            _session.LastPackets.Clear();

            await CastAsync(Ice);

            var started = _session.LastPackets.OfType<SkillResetPacket>().ToList();
            Assert.HasCount(2, started);
            PacketAssert.AreEqual(new SkillResetPacket { CastId = -10, Unknown1 = 11, Unknown2 = 120 }, started[0]);
            PacketAssert.AreEqual(new SkillResetPacket { CastId = -10, Unknown1 = 15, Unknown2 = 120 }, started[1]);
            Assert.IsFalse(Refuses(11));
        }

        [TestMethod]
        public async Task AnotherSkillLeavesTheOfferAlone()
        {
            await BreakFettersAsync();
            _session.LastPackets.Clear();

            await CastAsync(SpiritLance);

            Assert.IsFalse(_session.LastPackets.Any());
            Assert.IsFalse(Refuses(11));
        }

        [TestMethod]
        public async Task CastingTheCardAgainTakesTheOfferBack()
        {
            await BreakFettersAsync();
            _session.LastPackets.Clear();

            await CastAsync(Fetters, Line(BCardEffect.BuffChanceCausing, 100, FettersCard));

            PacketAssert.AreEqual(new MscPacket { Unknown = 1 }, _session.LastPackets.OfType<MscPacket>().Single());
            Assert.IsTrue(Refuses(11));
        }

        [TestMethod]
        public async Task OnlyABlowThatEndsTheCardAnnouncesIt()
        {
            var events = World.Freeze<Mock<IGameEventDispatcher>>();
            var buffs = World.Create<BuffService>();
            await buffs.ApplyAsync(Player, new CardDto { CardId = FettersCard, Duration = 3000 }, [EndsWithTheFirstHit, Opens(Flame)], Player);
            events.Verify(e => e.RaiseAsync(It.IsAny<OfferingCardBrokenEvent>()), Times.Never);

            await buffs.CountHitTakenAsync(Player, 100);

            events.Verify(e => e.RaiseAsync(It.Is<OfferingCardBrokenEvent>(b => b.CardId == FettersCard)), Times.Once);
        }
    }
}
