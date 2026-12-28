//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.DigestionService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.DigestionService
{
    [TestClass]
    public class DigestionServiceTests
    {
        private TestWorld World;
        private ClientSession _session;
        private GameObject.Services.DigestionService.DigestionService _service;
        private DigestionState _digestion;
        private IBuffService _buffs;
        private FailureCounter _failures;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.MaxHp = 1000;
            _session.Character.MaxMp = 1000;
            _session.Character.IsSitting = true;
            _digestion = _session.Character.Digestion;
            _digestion.LastTick = World.Clock.GetCurrentInstant();
            _buffs = World.Create<BuffService>();
            World.Inject(_buffs);
            _service = World.Create<GameObject.Services.DigestionService.DigestionService>();
        }

        [TestMethod]
        public async Task FullnessWaitsForThePlayerToFinishLoading()
        {
            _session.Character.Fullness = 16_000;
            _session.Character.IsChangingMapInstance = true;
            for (var tick = 0; tick < 4; tick++)
            {
                _SecondsPass(2);
                await TheMapTicks();
                Assert.AreEqual(16_000, _session.Character.Fullness);
                Assert.IsEmpty(_session.LastPackets.OfType<FoodPacket>());
            }

            _session.Character.IsChangingMapInstance = false;
            _SecondsPass(2);
            await TheMapTicks();
            Assert.AreEqual(15_986, _session.Character.Fullness);
        }

        [TestMethod]
        public async Task FullnessFallsEvenWhileStandingAndShowsEveryThirdTickAndAtZero()
        {
            _session.Character.IsSitting = false;
            _session.Character.Fullness = 50;
            foreach (var (points, shown) in new[] { (36, false), (22, false), (8, true), (0, true), (0, false) })
            {
                _SecondsPass(2);
                await TheMapTicks();
                Assert.AreEqual(points, _session.Character.Fullness);
                var update = _session.LastPackets.OfType<FoodPacket>().SingleOrDefault();
                Assert.AreEqual(shown ? points : (int?)null, update?.FoodValue);
            }
        }

        [TestMethod]
        public async Task NothingHealsBeforeTwoSeconds()
        {
            await new Spec("A tick due in two seconds does not land after one")
                .Given(CharacterHas_Hp_Mp, 100, 100)
                .And(FoodOwes_Hp_MpPerTick, 140, 0)
                .And(_SecondsPass, 1)
                .WhenAsync(TheMapTicks)
                .Then(HpShouldBe_, 100)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATickHealsAndShowsTheGreenNumber()
        {
            await new Spec("After two seconds one fifth heals, rc shows it to the map and stat refreshes the bars")
                .Given(CharacterHas_Hp_Mp, 100, 100)
                .And(FoodOwes_Hp_MpPerTick, 140, 0)
                .And(_SecondsPass, 2)
                .WhenAsync(TheMapTicks)
                .Then(HpShouldBe_, 240)
                .And(TheMapShouldSeeAHealOf_, 140)
                .And(TheBarsShouldBeRefreshed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALateTickDoesNotPushBackTheNextOne()
        {
            await new Spec("The map loop picks a tick up 400 ms late; the next is still due two seconds after the first was")
                .Given(CharacterHas_Hp_Mp, 100, 100)
                .And(FoodOwes_Hp_MpPerTick, 140, 0)
                .And(_MillisecondsPass, 2400)
                .AndAsync(TheMapTicks)
                .And(_MillisecondsPass, 1600)
                .WhenAsync(TheMapTicks)
                .Then(HpShouldBe_, 380)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TicksDoNotBunchUpAfterAStall()
        {
            await new Spec("After a long stall one tick lands, and the next waits the full two seconds")
                .Given(CharacterHas_Hp_Mp, 100, 100)
                .And(FoodOwes_Hp_MpPerTick, 140, 0)
                .And(_MillisecondsPass, 10000)
                .AndAsync(TheMapTicks)
                .And(_MillisecondsPass, 400)
                .WhenAsync(TheMapTicks)
                .Then(HpShouldBe_, 240)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFoodTickNeverHealsMoreThanSixHundred()
        {
            await new Spec("However much food is digesting, one tick heals at most 600")
                .Given(CharacterHasMaximum_Hp, 5000)
                .And(CharacterHas_Hp_Mp, 100, 100)
                .And(FoodOwes_Hp_MpPerTick, 700, 0)
                .And(_SecondsPass, 2)
                .WhenAsync(TheMapTicks)
                .Then(HpShouldBe_, 700)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABigSnackTickIsNotCapped()
        {
            await new Spec("A snack tick heals its full amount, even above 600")
                .Given(CharacterHasMaximum_Hp, 5000)
                .And(CharacterHas_Hp_Mp, 100, 100)
                .And(SnackOwes_Hp_MpPerTick, 1000, 0)
                .And(_SecondsPass, 2)
                .WhenAsync(TheMapTicks)
                .Then(HpShouldBe_, 1100)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task HealingStopsAtTheMaximum()
        {
            await new Spec("A tick never lifts HP past the maximum, and rc shows what actually healed")
                .Given(CharacterHas_Hp_Mp, 950, 100)
                .And(FoodOwes_Hp_MpPerTick, 140, 0)
                .And(_SecondsPass, 2)
                .WhenAsync(TheMapTicks)
                .Then(HpShouldBe_, 1000)
                .And(TheMapShouldSeeAHealOf_, 50)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ManaOnlyHealingSendsNoGreenNumber()
        {
            await new Spec("rc carries HP, so a mana-only tick only refreshes the bars")
                .Given(CharacterHas_Hp_Mp, 100, 100)
                .And(FoodOwes_Hp_MpPerTick, 0, 500)
                .And(_SecondsPass, 2)
                .WhenAsync(TheMapTicks)
                .Then(MpShouldBe_, 600)
                .And(NoHealShouldBeShown)
                .And(TheBarsShouldBeRefreshed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task StandingUpThrowsAwayTheFoodButNotTheSnack()
        {
            await new Spec("Food only heals while resting; snacks keep going")
                .Given(CharacterHas_Hp_Mp, 100, 100)
                .And(FoodOwes_Hp_MpPerTick, 140, 0)
                .And(SnackOwes_Hp_MpPerTick, 50, 0)
                .And(TheCharacterStandsUp)
                .And(_SecondsPass, 2)
                .WhenAsync(TheMapTicks)
                .Then(HpShouldBe_, 150)
                .And(TheFoodScheduleShouldBeEmpty)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DeathEmptiesTheFoodButKeepsTheSnack()
        {
            await new Spec("A dead character heals nothing and loses the meal; the snack goes on once they are back")
                .Given(CharacterHas_Hp_Mp, 100, 100)
                .And(FoodOwes_Hp_MpPerTick, 140, 0)
                .And(SnackOwes_Hp_MpPerTick, 50, 0)
                .And(TheCharacterDies)
                .And(_SecondsPass, 2)
                .AndAsync(TheMapTicks)
                .And(HpShouldBe_, 100)
                .And(TheFoodScheduleShouldBeEmpty)
                .And(TheCharacterComesBack)
                .WhenAsync(TheMapTicks)
                .Then(HpShouldBe_, 150)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRhythmGoesOnWithNothingToDigest()
        {
            await new Spec("A snack eaten a second after an empty tick heals a second later, not two")
                .Given(CharacterHas_Hp_Mp, 100, 100)
                .And(_SecondsPass, 2)
                .AndAsync(TheMapTicks)
                .And(_SecondsPass, 1)
                .And(SnackOwes_Hp_MpPerTick, 50, 0)
                .And(_SecondsPass, 1)
                .WhenAsync(TheMapTicks)
                .Then(HpShouldBe_, 150)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AtFullHealthTheTickPassesSilently()
        {
            await new Spec("At full HP and MP the slot is used up but nothing is sent")
                .Given(CharacterHas_Hp_Mp, 1000, 1000)
                .And(FoodOwes_Hp_MpPerTick, 140, 140)
                .And(_SecondsPass, 2)
                .WhenAsync(TheMapTicks)
                .Then(NoHealShouldBeShown)
                .And(NoBarRefreshShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnePlayerFailingDoesNotStopTheOthersDigesting()
        {
            using var failures = new FailureCounter("map_entity");
            _failures = failures;
            await new Spec("A player whose digestion throws first is counted, and the player after them still heals")
                .GivenAsync(AnotherPlayerOnTheMapWhoseDigestionFails)
                .And(CharacterHas_Hp_Mp, 100, 100)
                .And(FoodOwes_Hp_MpPerTick, 140, 0)
                .And(_SecondsPass, 2)
                .WhenAsync(TheWholeMapTicks)
                .Then(HpShouldBe_, 240)
                .And(TheFailureShouldBeCounted)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASnackTickHealsThePetToo()
        {
            await new Spec("A snack's tick heals the team pet by the same amount, its number after the eater's")
                .Given(CharacterHas_Hp_Mp, 100, 100)
                .AndAsync(ATeamPetWithHp_OutOf_, 400, 1000)
                .And(SnackOwes_Hp_MpPerTick, 50, 0)
                .And(_SecondsPass, 2)
                .WhenAsync(TheMapTicks)
                .Then(ThePetShouldHaveHp_, 450)
                .And(TheMapShouldSeeTheEatersThenThePetsHealOf_, 50)
                .And(ThePetsBarShouldBeRefreshed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePetStillSharesASnackOnceTheEaterIsFull()
        {
            await new Spec("At full HP the eater floats no number, but the pet's heal still shows and the bars refresh")
                .Given(CharacterHas_Hp_Mp, 1000, 1000)
                .AndAsync(ATeamPetWithHp_OutOf_, 400, 1000)
                .And(SnackOwes_Hp_MpPerTick, 50, 0)
                .And(_SecondsPass, 2)
                .WhenAsync(TheMapTicks)
                .Then(ThePetShouldHaveHp_, 450)
                .And(TheBarsShouldBeRefreshed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMealIsNotShared()
        {
            await new Spec("A meal's tick heals the eater only")
                .Given(CharacterHas_Hp_Mp, 100, 100)
                .AndAsync(ATeamPetWithHp_OutOf_, 400, 1000)
                .And(FoodOwes_Hp_MpPerTick, 140, 0)
                .And(_SecondsPass, 2)
                .WhenAsync(TheMapTicks)
                .Then(ThePetShouldHaveHp_, 400)
                .And(TheMapShouldSeeAHealOf_, 140)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACardThatStopsHpRecoveryLosesTheHpOfTheTickButNotItsMp()
        {
            await new Spec("Under a no-HP-recovery card a meal and a snack only give MP back")
                .Given(CharacterHas_Hp_Mp, 100, 100)
                .AndAsync(TheCharacterHolds_, BCardEffect.TimeCircleSkillsDisableHpRecovery)
                .And(FoodOwes_Hp_MpPerTick, 140, 60)
                .And(SnackOwes_Hp_MpPerTick, 50, 20)
                .And(_SecondsPass, 2)
                .WhenAsync(TheMapTicks)
                .Then(HpShouldBe_, 100)
                .And(MpShouldBe_, 180)
                .And(NoHealShouldBeShown)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACardThatStopsMpRecoveryLosesTheMpOfTheTickButNotItsHp()
        {
            await new Spec("Under a no-MP-recovery card a meal only gives HP back")
                .Given(CharacterHas_Hp_Mp, 100, 100)
                .AndAsync(TheCharacterHolds_, BCardEffect.TimeCircleSkillsDisableMpRecovery)
                .And(FoodOwes_Hp_MpPerTick, 140, 60)
                .And(_SecondsPass, 2)
                .WhenAsync(TheMapTicks)
                .Then(HpShouldBe_, 240)
                .And(MpShouldBe_, 100)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThePetStillGetsItsShareWhileItsOwnerCannotRecover()
        {
            await new Spec("A no-HP/MP-recovery card on the eater does not keep the pet from the snack")
                .Given(CharacterHas_Hp_Mp, 100, 100)
                .AndAsync(ATeamPetWithHp_OutOf_, 400, 1000)
                .AndAsync(TheCharacterHolds_, BCardEffect.SummonedMonsterAttackNoHpMpRecovery)
                .And(SnackOwes_Hp_MpPerTick, 50, 20)
                .And(_SecondsPass, 2)
                .WhenAsync(TheMapTicks)
                .Then(HpShouldBe_, 100)
                .And(MpShouldBe_, 100)
                .And(ThePetShouldHaveHp_, 450)
                .ExecuteAsync();
        }

        private Task TheCharacterHolds_(BCardEffect effect) =>
            _buffs.ApplyAsync(_session.Character, new CardDto { CardId = 1, Duration = 600 },
                [new BCardDto { Type = effect.Type(), SubType = effect.SubType() }], null);

        private Mate _pet;

        private async Task ATeamPetWithHp_OutOf_(int hp, int maxHp)
        {
            _pet = TestMates.Pet(_session.Character.CharacterId);
            _pet.Hp = hp;
            _pet.LevelMaxHp = maxHp;
            _session.Character.Mates[_pet.MateTransportId] = _pet;
            await _pet.SpawnAsync(_session.Character, _session.Character.MapInstance,
                _session.Character.PositionX, _session.Character.PositionY, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
        }

        private void ThePetShouldHaveHp_(int hp) => Assert.AreEqual(hp, _pet.CurrentHp);

        private void TheMapShouldSeeTheEatersThenThePetsHealOf_(int amount)
        {
            var shown = _session.Character.MapInstance.LastPackets.OfType<RcPacket>().ToList();
            Assert.AreEqual(2, shown.Count);
            PacketAssert.AreEqual(new RcPacket
            {
                VisualType = VisualType.Player, VisualId = _session.Character.VisualId, HealAmount = amount, Unknown = 0
            }, shown[0]);
            PacketAssert.AreEqual(new RcPacket
            {
                VisualType = VisualType.Npc, VisualId = _pet.MateTransportId, HealAmount = amount, Unknown = 0
            }, shown[1]);
        }

        private void ThePetsBarShouldBeRefreshed() =>
            PacketAssert.AreEqual(_pet.GeneratePst(), _session.LastPackets.OfType<PstPacket>().Single());

        private void CharacterHas_Hp_Mp(int hp, int mp)
        {
            _session.Character.Hp = hp;
            _session.Character.Mp = mp;
        }

        private void CharacterHasMaximum_Hp(int maxHp) => _session.Character.MaxHp = maxHp;

        private void FoodOwes_Hp_MpPerTick(int hp, int mp) => _digestion.Food.Add(hp, mp);

        private void SnackOwes_Hp_MpPerTick(int hp, int mp) => _digestion.Snack.Add(hp * DigestionSchedule.TickCount, mp * DigestionSchedule.TickCount);

        private void _SecondsPass(int seconds) => World.Clock.Advance(Duration.FromSeconds(seconds));

        private void _MillisecondsPass(int milliseconds) =>
            World.Clock.Advance(Duration.FromMilliseconds(milliseconds));

        private void TheCharacterStandsUp() => _session.Character.IsSitting = false;

        private void TheCharacterComesBack() => _session.Character.IsAlive = true;

        private void TheCharacterDies() => _session.Character.IsAlive = false;

        private async Task TheMapTicks()
        {
            _session.LastPackets.Clear();
            _session.Character.MapInstance.LastPackets.Clear();
            await _service.TickPlayerAsync(_session.Character);
        }

        private async Task AnotherPlayerOnTheMapWhoseDigestionFails()
        {
            var other = await World.CreateSessionAsync();
            other.Character.Digestion.Lock.Dispose();
            var mapInstanceId = _session.Character.MapInstance.MapInstanceId;
            var registry = World.Freeze<Mock<ISessionRegistry>>();
            registry.Setup(r => r.GetClientSessionsByMapInstance(mapInstanceId))
                .Returns(new[] { other, _session });
            _service = World.Create<GameObject.Services.DigestionService.DigestionService>();
        }

        private void TheFailureShouldBeCounted() => Assert.IsTrue(_failures.Count >= 1);

        private async Task TheWholeMapTicks() => await _service.TickAsync(_session.Character.MapInstance);

        private void HpShouldBe_(int expected) => Assert.AreEqual(expected, _session.Character.Hp);

        private void MpShouldBe_(int expected) => Assert.AreEqual(expected, _session.Character.Mp);

        private void TheMapShouldSeeAHealOf_(int amount)
        {
            var rc = _session.Character.MapInstance.LastPackets.OfType<RcPacket>().SingleOrDefault();
            Assert.IsNotNull(rc);
            Assert.AreEqual(_session.Character.VisualId, rc.VisualId);
            Assert.AreEqual(amount, rc.HealAmount);
        }

        private void NoHealShouldBeShown() =>
            Assert.IsFalse(_session.Character.MapInstance.LastPackets.OfType<RcPacket>().Any());

        private void TheBarsShouldBeRefreshed() => Assert.IsTrue(_session.LastPackets.OfType<StatPacket>().Any());

        private void NoBarRefreshShouldBeSent() => Assert.IsFalse(_session.LastPackets.OfType<StatPacket>().Any());

        private void TheFoodScheduleShouldBeEmpty() => Assert.IsTrue(_digestion.Food.IsEmpty);
    }
}
