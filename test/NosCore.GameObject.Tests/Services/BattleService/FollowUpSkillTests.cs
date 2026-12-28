//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Arch.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Ecs.Systems;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Quicklist;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // Volcanic Roar (1085, cast id 6) names Aftershocks (1932, cast id 12) at 100 % with type 68 subtype 1.
    [TestClass]
    public class FollowUpSkillTests
    {
        private const short VolcanicRoar = 1085;
        private const short Aftershocks = 1932;
        private const short MagmaFist = 1087;
        private const short VolcanicRoarCastId = 6;
        private const short AftershocksCastId = 12;
        private const short MagmaFistCastId = 10;
        private const short BasicAttackCastId = 0;
        private const short LastTremor = 1933;
        private const short LastTremorCastId = 13;

        private TestWorld World;
        private ClientSession _session;
        private const int MostFollowUpsTried = 10;

        private int _chance = 100;
        private int _length;
        private int _followUpsCast;
        private bool _castsRefused;
        private readonly List<Entity> _expired = new();

        private PlayerComponentBundle Player => _session.Character;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            Learn(VolcanicRoar, VolcanicRoarCastId);
            Learn(Aftershocks, AftershocksCastId);
            Learn(MagmaFist, MagmaFistCastId);
            Learn(1078, BasicAttackCastId);
            World.Freeze<Mock<INpcCombatCatalog>>()
                .Setup(c => c.GetSkillBCards(VolcanicRoar))
                .Returns(() => new[] { FollowUpCard(_chance, Aftershocks) });
        }

        [TestMethod]
        public async Task ACastOffersItsFollowUpSkill()
        {
            await new Spec("A cast whose follow-up roll succeeds makes the follow-up usable and shows it on the quicklist")
                .Given(VolcanicRoarIsOnTheQuicklistAt_, (short)1, (short)1)
                .WhenAsync(VolcanicRoarHasBeenCast)
                .Then(AftershocksShouldBeOffered)
                .And(TheFollowUpShouldBeAnnounced)
                .And(TheQuicklistIconAt__ShouldShowCastId_, (short)1, (short)1, AftershocksCastId)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFollowUpOffersTheNextOneOnTheKeyOfTheFirst()
        {
            await new Spec("A chain of follow-ups stays on the quicklist key of the skill that opened it, even when two follow-ups name each other")
                .Given(VolcanicRoarIsOnTheQuicklistAt_, (short)1, (short)1)
                .And(AftershocksAnd_NameEachOther, LastTremor)
                .WhenAsync(AftershocksHasBeenCast)
                .Then(TheQuicklistIconAt__ShouldShowCastId_, (short)1, (short)1, LastTremorCastId)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(3)]
        [DataRow(5)]
        public async Task AChainWithALengthEndsAfterIt(int length)
        {
            await new Spec("Two follow-ups that name each other stop offering once the chain's length is reached, and casting the first skill starts over")
                .Given(AftershocksAnd_NameEachOther, LastTremor)
                .And(TheChainHas_FollowUps, length)
                .WhenAsync(VolcanicRoarIsCastAndEveryOfferTaken)
                .Then(_FollowUpsShouldHaveBeenCast, length)
                .WhenAsync(VolcanicRoarIsCastAndEveryOfferTaken)
                .Then(_FollowUpsShouldHaveBeenCast, length)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChainWithoutALengthGoesOn()
        {
            await new Spec("Two follow-ups that name each other go on when the chain has no length")
                .Given(AftershocksAnd_NameEachOther, LastTremor)
                .WhenAsync(VolcanicRoarIsCastAndEveryOfferTaken)
                .Then(_FollowUpsShouldHaveBeenCast, MostFollowUpsTried)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedRollOffersNothing()
        {
            await new Spec("A cast whose follow-up roll fails offers nothing")
                .Given(TheFollowUpChanceIs_Percent, 20)
                .And(TheRollIs_, 20)
                .WhenAsync(VolcanicRoarHasBeenCast)
                .Then(NothingShouldBeOffered)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnlearnedFollowUpIsNotOffered()
        {
            await new Spec("A follow-up skill the player has not learned is not offered")
                .Given(ThePlayerHasForgotten_, Aftershocks)
                .WhenAsync(VolcanicRoarHasBeenCast)
                .Then(NothingShouldBeOffered)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheFollowUpCannotBeCastOnItsOwn()
        {
            await new Spec("A follow-up skill cast without the chance to is refused")
                .WhenAsync(ThePlayerCasts_, AftershocksCastId)
                .Then(TheCastShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheOfferedFollowUpCanBeCast()
        {
            await new Spec("The offered follow-up skill is cast, after the quicklist is shown back")
                .GivenAsync(VolcanicRoarHasBeenCast)
                .WhenAsync(ThePlayerCasts_, AftershocksCastId)
                .Then(TheCastShouldGoThrough)
                .And(NothingShouldBeOffered)
                .And(TheChanceShouldBeShownOver)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherSkillTakesTheChanceBack()
        {
            await new Spec("Casting another skill takes the follow-up chance back")
                .GivenAsync(VolcanicRoarHasBeenCast)
                .WhenAsync(ThePlayerCasts_, MagmaFistCastId)
                .Then(TheCastShouldGoThrough)
                .And(NothingShouldBeOffered)
                .And(TheChanceShouldBeShownOver)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheBasicAttackKeepsTheChance()
        {
            await new Spec("The basic attack leaves the follow-up chance alone")
                .GivenAsync(VolcanicRoarHasBeenCast)
                .WhenAsync(ThePlayerCasts_, BasicAttackCastId)
                .Then(TheCastShouldGoThrough)
                .And(AftershocksShouldBeOffered)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheChanceRunsOut()
        {
            await new Spec("Five seconds after it was offered the follow-up is taken back, once, and can no longer be cast")
                .GivenAsync(VolcanicRoarHasBeenCast)
                .And(_SecondsPass, 5)
                .When(TheExpiredFollowUpsAreTaken)
                .Then(ThePlayerShouldBeAmongTheExpired_Times, 1)
                .And(NothingShouldBeOffered)
                .AndAsync(ThePlayerCasts_, AftershocksCastId)
                .And(TheCastShouldBeRefused)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheChanceLastsFiveSeconds()
        {
            await new Spec("Within five seconds the follow-up is still offered")
                .GivenAsync(VolcanicRoarHasBeenCast)
                .And(_SecondsPass, 4)
                .When(TheExpiredFollowUpsAreTaken)
                .Then(ThePlayerShouldBeAmongTheExpired_Times, 0)
                .And(AftershocksShouldBeOffered)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARefusedFollowUpIsCancelledBeforeItLands()
        {
            await new Spec("A cast the follow-up rule refuses is cancelled and lands nothing")
                .Given(TheFollowUpRuleRefusesEveryCast)
                .WhenAsync(ThePlayerAttacksAMonsterWithCastId_, AftershocksCastId)
                .Then(TheBattleShouldHaveRefusedTheCast)
                .And(ACancelShouldBeSentForCastId_, (long)AftershocksCastId)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALandedCastOffersItsFollowUp()
        {
            await new Spec("A cast that lands hands its skill to the follow-up rule")
                .WhenAsync(ThePlayerAttacksAMonsterWithCastId_, VolcanicRoarCastId)
                .Then(TheFollowUpRuleShouldHaveSeenSkill_, VolcanicRoar)
                .ExecuteAsync();
        }

        private static BCardDto FollowUpCard(int chance, short followUp, int length = 0) => new()
        {
            Type = BCardType.CardType.MeditationSkill, SubType = 11, FirstData = chance, SecondData = followUp, ThirdData = length,
        };

        private void Learn(short vnum, short castId)
        {
            Player.Skills[vnum] = new CharacterSkill
            {
                SkillVNum = vnum,
                Skill = new SkillDto { SkillVNum = vnum, CastId = castId, SkillType = 1 },
            };
        }

        private static SkillInfo Skill(short vnum, short castId, IReadOnlyList<BCardDto> cards) =>
            new(vnum, castId, 0, 0, 0, 0, 0, TargetHitType.SingleTargetHit, 13, 0, SkillReach.TargetedSkill, 0, 0, cards);

        private FollowUpSkillService Service => World.Create<FollowUpSkillService>();

        private void VolcanicRoarIsOnTheQuicklistAt_(short list, short slot) =>
            Player.QuicklistEntries.Add(new QuicklistEntryDto
            {
                Id = Guid.NewGuid(), CharacterId = Player.CharacterId, Type = (short)QSetType.Set,
                QuickListIndex = list, Slot = slot, IconType = 1, IconVNum = VolcanicRoarCastId,
            });

        private void TheFollowUpChanceIs_Percent(int chance) => _chance = chance;

        private void TheRollIs_(int roll) => World.Random.Setup(r => r.Next(0, 100)).Returns(roll);

        private void ThePlayerHasForgotten_(short vnum) => Player.Skills.TryRemove(vnum, out _);

        private Task VolcanicRoarHasBeenCast() =>
            Service.OfferAsync(Player, Skill(VolcanicRoar, VolcanicRoarCastId, new[] { FollowUpCard(_chance, Aftershocks) }));

        private void AftershocksAnd_NameEachOther(short vnum)
        {
            Learn(vnum, LastTremorCastId);
            var catalog = World.Freeze<Mock<INpcCombatCatalog>>();
            catalog.Setup(c => c.GetSkillBCards(Aftershocks)).Returns(new[] { FollowUpCard(100, vnum) });
            catalog.Setup(c => c.GetSkillBCards(vnum)).Returns(new[] { FollowUpCard(100, Aftershocks) });
        }

        private void TheChainHas_FollowUps(int length) => _length = length;

        private async Task VolcanicRoarIsCastAndEveryOfferTaken()
        {
            _followUpsCast = 0;
            var catalog = World.Create<INpcCombatCatalog>();
            await Service.OfferAsync(Player, Skill(VolcanicRoar, VolcanicRoarCastId, [FollowUpCard(_chance, Aftershocks, _length)]));
            while (Player.FollowUpSkillVnum != 0 && _followUpsCast < MostFollowUpsTried)
            {
                var offered = Player.Skills[Player.FollowUpSkillVnum].Skill;
                Assert.IsFalse(await Service.RefusesAsync(Player, offered.CastId));
                _followUpsCast++;
                await Service.OfferAsync(Player, Skill(offered.SkillVNum, offered.CastId, catalog.GetSkillBCards(offered.SkillVNum)));
            }
        }

        private void _FollowUpsShouldHaveBeenCast(int count) => Assert.AreEqual(count, _followUpsCast);

        private Task AftershocksHasBeenCast() =>
            Service.OfferAsync(Player, Skill(Aftershocks, AftershocksCastId, new[] { FollowUpCard(100, LastTremor) }));

        private async Task ThePlayerCasts_(short castId)
        {
            _session.LastPackets.Clear();
            _castsRefused = await Service.RefusesAsync(Player, castId);
        }

        private void _SecondsPass(int seconds) => World.Clock.Advance(Duration.FromSeconds(seconds));

        private void TheExpiredFollowUpsAreTaken()
        {
            var system = new FollowUpSkillSystem();
            system.TakeExpired(Player.MapInstance.EcsWorld, World.Clock.GetCurrentInstant(), _expired);
            system.TakeExpired(Player.MapInstance.EcsWorld, World.Clock.GetCurrentInstant(), _expired);
        }

        private void AftershocksShouldBeOffered() => Assert.AreEqual(Aftershocks, Player.FollowUpSkillVnum);

        private void TheFollowUpShouldBeAnnounced()
        {
            var mslot = _session.LastPackets.OfType<MslotPacket>().Single();
            Assert.AreEqual(Aftershocks, mslot.SkillCastId);
            Assert.AreEqual(KeyBind.SameKey, mslot.KeyId);
        }

        private void NothingShouldBeOffered() => Assert.AreEqual(0, Player.FollowUpSkillVnum);

        private void TheQuicklistIconAt__ShouldShowCastId_(short list, short slot, short castId)
        {
            var qset = _session.LastPackets.OfType<QsetClientPacket>().Single();
            Assert.AreEqual(list, qset.OriginQuickList);
            Assert.AreEqual(slot, qset.OriginQuickListSlot);
            var data = qset.Data;
            Assert.IsNotNull(data);
            Assert.AreEqual(QSetType.Set, data.Type);
            Assert.AreEqual((short)1, data.OriginQuickList);
            Assert.AreEqual(castId, data.OriginQuickListSlot);
            Assert.AreEqual(VolcanicRoarCastId, Player.QuicklistEntries.Single().IconVNum, "the stored entry is kept");
        }

        private void TheCastShouldBeRefused() => Assert.IsTrue(_castsRefused);

        private void TheCastShouldGoThrough() => Assert.IsFalse(_castsRefused);

        private void TheChanceShouldBeShownOver()
        {
            Assert.AreEqual(1, _session.LastPackets.OfType<MscPacket>().Count());
            Assert.AreEqual(2, _session.LastPackets.OfType<QSlotPacket>().Count());
        }

        private void ThePlayerShouldBeAmongTheExpired_Times(int times) =>
            Assert.AreEqual(times, _expired.Count(e => e == Player.Entity));

        private Mock<IFollowUpSkillService> _followUps;
        private Mock<IHitQueue> _hitQueue;
        private bool _hitAccepted;

        private void TheFollowUpRuleRefusesEveryCast() => FollowUps()
            .Setup(f => f.RefusesAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<long>()))
            .ReturnsAsync(true);

        private Mock<IFollowUpSkillService> FollowUps() => _followUps ??= World.Freeze<Mock<IFollowUpSkillService>>();

        private async Task ThePlayerAttacksAMonsterWithCastId_(short castId)
        {
            FollowUps();
            var monster = Player.MapInstance.SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 1000 }, 5, 5, false);
            World.Freeze<Mock<ISkillResolver>>()
                .Setup(s => s.Resolve(It.IsAny<IAliveEntity>(), It.IsAny<long>()))
                .Returns<IAliveEntity, long>((_, id) => Skill(id == VolcanicRoarCastId ? VolcanicRoar : Aftershocks, (short)id,
                    Array.Empty<BCardDto>()));
            _hitQueue = World.EveryHitLands();
            World.Freeze<Mock<IBuffService>>();
            _session.LastPackets.Clear();
            _hitAccepted = await World.Create<GameObject.Services.BattleService.BattleService>()
                .Hit(Player, monster, new HitArguments { SkillId = castId });
        }

        private void TheBattleShouldHaveRefusedTheCast()
        {
            Assert.IsFalse(_hitAccepted);
            _hitQueue.Verify(q => q.EnqueueAsync(It.IsAny<HitRequest>()), Times.Never);
        }

        private void ACancelShouldBeSentForCastId_(long castId)
        {
            var cancel = _session.LastPackets.OfType<CancelPacket>().Single();
            Assert.AreEqual(CancelPacketType.CancelAutoAttack, cancel.Type);
            Assert.AreEqual(castId, cancel.TargetId);
        }

        private void TheFollowUpRuleShouldHaveSeenSkill_(short vnum)
        {
            Assert.IsTrue(_hitAccepted);
            _followUps.Verify(f => f.OfferAsync(It.IsAny<PlayerComponentBundle>(), It.Is<SkillInfo>(s => s.SkillVnum == vnum)),
                Times.Once);
        }
    }
}
