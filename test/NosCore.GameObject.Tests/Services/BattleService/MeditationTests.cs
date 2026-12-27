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
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class MeditationTests
    {
        private const short Meditation = 1096;
        private const short Strength = 2001;
        private const short Enlightenment = 2002;
        private const short Temperance = 2003;
        private const short BasicAttack = 1089;

        private TestWorld World;
        private ClientSession _session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            Learn(Meditation, 7, Remove(532), Remove(533), Remove(534));
            Learn(Strength, 13, Cause(534));
            Learn(Enlightenment, 14, Cause(532));
            Learn(Temperance, 15, Cause(533));
            Learn(BasicAttack, 0);
            World.Freeze<Mock<ISkillCastService>>()
                .Setup(s => s.Cooldown(It.IsAny<PlayerComponentBundle>(), It.IsAny<short>(), It.IsAny<short>(), It.IsAny<byte>(), It.IsAny<long>()))
                .Returns(Duration.FromSeconds(20));
            _session.LastPackets.Clear();
        }

        private static BCardDto Remove(short card) => Card(BCardEffect.BuffChanceRemoving, card);

        private static BCardDto Cause(short card) => Card(BCardEffect.BuffChanceCausing, card);

        private static BCardDto Card(BCardEffect effect, short card) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = 100, SecondData = card };

        private void Learn(short vnum, short castId, params BCardDto[] cards)
        {
            _session.Character.Skills[vnum] = new CharacterSkill
            {
                SkillVNum = vnum,
                Skill = new SkillDto { SkillVNum = vnum, CastId = castId, SkillType = 1, Cooldown = 200,
                    Trigger = vnum == Meditation ? SkillTrigger.Meditation : SkillTrigger.None },
            };
            World.Freeze<Mock<INpcCombatCatalog>>().Setup(c => c.GetSkillBCards(vnum)).Returns(cards);
        }

        private Task CastAsync(short vnum)
        {
            var skill = _session.Character.Skills[vnum].Skill;
            return World.Create<MeditationService>().FollowCastAsync(_session.Character,
                new SkillInfo(vnum, skill.CastId, 0, 0, 0, 0, 0, TargetHitType.SingleTargetHit, 0, 0, SkillReach.SelfSkill, 0, 0, []));
        }

        [TestMethod]
        public async Task MeditationOffersItsThreeSpirits()
        {
            await CastAsync(Meditation);

            var offers = _session.LastPackets.OfType<MslotPacket>().ToList();
            Assert.HasCount(3, offers);
            PacketAssert.AreEqual(new MslotPacket { SkillCastId = Strength, KeyId = (KeyBind)0 }, offers[0]);
            PacketAssert.AreEqual(new MslotPacket { SkillCastId = Enlightenment, KeyId = (KeyBind)1 }, offers[1]);
            PacketAssert.AreEqual(new MslotPacket { SkillCastId = Temperance, KeyId = (KeyBind)2 }, offers[2]);
        }

        [TestMethod]
        public async Task ASpiritStartsTheCooldownOfTheOtherTwo()
        {
            await CastAsync(Enlightenment);

            var started = _session.LastPackets.OfType<SkillResetPacket>().ToList();
            Assert.HasCount(2, started);
            PacketAssert.AreEqual(new SkillResetPacket { CastId = -10, Unknown1 = 13, Unknown2 = 200 }, started[0]);
            PacketAssert.AreEqual(new SkillResetPacket { CastId = -10, Unknown1 = 15, Unknown2 = 200 }, started[1]);
            var readyAt = World.Clock.GetCurrentInstant().Plus(Duration.FromSeconds(20));
            Assert.AreEqual(readyAt, _session.Character.PendingResets[13]);
            Assert.AreEqual(readyAt, _session.Character.PendingResets[15]);
            Assert.AreEqual(World.Clock.GetCurrentInstant(), _session.Character.Skills[Strength].LastUse);
        }

        [TestMethod]
        public async Task AnotherSkillOffersNothing()
        {
            await CastAsync(BasicAttack);

            Assert.IsFalse(_session.LastPackets.Any());
        }
    }
}
