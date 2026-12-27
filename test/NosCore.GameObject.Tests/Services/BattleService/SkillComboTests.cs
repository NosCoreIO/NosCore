//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Shared.Enumerations;
using NosCore.Shared.I18N;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class SkillComboTests
    {
        private const short BasicAttack = 811;
        private const short OtherSkill = 812;
        private const short ThreeRowAttack = 220;
        private const short OneRowAttack = 200;

        private static readonly List<ComboDto> Combos = new()
        {
            new ComboDto { ComboId = 1, SkillVNum = BasicAttack, Hit = 2, Animation = 12, Effect = 4101 },
            new ComboDto { ComboId = 2, SkillVNum = BasicAttack, Hit = 3, Animation = 13, Effect = 4102 },
            new ComboDto { ComboId = 3, SkillVNum = ThreeRowAttack, Hit = 3, Animation = 40, Effect = 513 },
            new ComboDto { ComboId = 4, SkillVNum = ThreeRowAttack, Hit = 4, Animation = 25, Effect = 525 },
            new ComboDto { ComboId = 5, SkillVNum = ThreeRowAttack, Hit = 5, Animation = 13, Effect = 524 },
            new ComboDto { ComboId = 6, SkillVNum = OneRowAttack, Hit = 3, Animation = 13, Effect = 205 },
        };

        private TestWorld World;
        private ClientSession _caster;
        private MapInstance _map;
        private Mock<ISkillResolver> _skillResolver;
        private GameObject.Services.BattleService.BattleService _service;
        private readonly List<short> _drawnEffects = new();
        private readonly List<int> _attackPercents = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _caster = await World.CreateSessionAsync();
            _map = World.GetBaseMap(0);
            _caster.Character.MapInstance = _map;

            _skillResolver = World.Freeze<Mock<ISkillResolver>>();
            IAliveEntity caster = _caster.Character;
            _skillResolver.Setup(r => r.Resolve(caster, 0L)).Returns(Skill(BasicAttack, 0));
            _skillResolver.Setup(r => r.Resolve(caster, 1L)).Returns(Skill(OtherSkill, 1));
            _skillResolver.Setup(r => r.Resolve(caster, 2L)).Returns(Skill(ThreeRowAttack, 2));
            _skillResolver.Setup(r => r.Resolve(caster, 3L)).Returns(Skill(OneRowAttack, 3));

            LandEveryHit();
            World.Inject<ISkillComboService>(new SkillComboService(Combos, World.Clock));
            World.UseReal<ISkillCastService, SkillCastService>();
            _service = World.Create<GameObject.Services.BattleService.BattleService>();
        }

        [TestMethod]
        public async Task ABasicAttackStreakPlaysItsComboAnimations()
        {
            await new Spec("The second and third blows in a row are drawn with the combo rows, then the streak starts over")
                .WhenAsync(TheCasterUses_, new long[] { 0, 0, 0, 0 })
                .Then(TheEffectsShouldBe_, new short[] { 4100, 4101, 4102, 4100 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherSkillBreaksTheStreak()
        {
            await new Spec("Using another skill in between restarts the combo from its first blow")
                .WhenAsync(TheCasterUses_, new long[] { 0, 1, 0, 0 })
                .Then(TheEffectsShouldBe_, new short[] { 4100, 9000, 4100, 4101 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheComboStepsHitHarder()
        {
            await new Spec("The second blow in a row adds 5% to the attack and the third 15%")
                .WhenAsync(TheCasterUses_, new long[] { 0, 0, 0, 0 })
                .Then(TheAttackPercentsShouldBe_, new[] { 0, 5, 15, 0 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheOnlyComboRowAddsFivePercent()
        {
            await new Spec("With a single combo row its blow adds 5% to the attack")
                .WhenAsync(TheCasterUses_, new long[] { 3, 3, 3, 3 })
                .Then(TheAttackPercentsShouldBe_, new[] { 0, 0, 5, 0 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheFirstOfThreeComboRowsOnlyChangesTheSwing()
        {
            await new Spec("With three combo rows the third blow is as strong as the first two, the fourth adds 5% and the fifth 15%")
                .WhenAsync(TheCasterUses_, new long[] { 2, 2, 2, 2, 2, 2 })
                .Then(TheEffectsShouldBe_, new short[] { 9000, 9000, 513, 525, 524, 9000 })
                .And(TheAttackPercentsShouldBe_, new[] { 0, 0, 0, 5, 15, 0 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APauseBreaksTheStreak()
        {
            await new Spec("More than three seconds without a blow restart the combo")
                .GivenAsync(TheCasterUses_, new long[] { 0, 0 })
                .And(FourSecondsPass)
                .WhenAsync(TheCasterUses_, new long[] { 0, 0 })
                .Then(TheEffectsShouldBe_, new short[] { 4100, 4101, 4100, 4101 })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMissedBlowIsDrawnAsTheFirstAndBreaksTheStreak()
        {
            await new Spec("A blow that misses shows the first swing, and so does the next one")
                .GivenAsync(TheCasterUses_, new long[] { 0 })
                .And(TheNextBlowMisses)
                .WhenAsync(TheCasterUses_, new long[] { 0 })
                .Then(TheMissShouldBeDrawnAs_, (short)4100)
                .Given(LandEveryHit)
                .WhenAsync(TheCasterUses_, new long[] { 0 })
                .Then(TheLastEffectShouldBe_, (short)4100)
                .ExecuteAsync();
        }

        private static SkillInfo Skill(short vnum, long castId) => new(
            SkillVnum: vnum, CastId: castId, Cooldown: 0, AttackAnimation: 11,
            CastEffect: 0, Effect: vnum == BasicAttack ? (short)4100 : (short)9000,
            Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 2, TargetRange: 0, TargetType: 0,
            Element: 0, MpCost: 0, BCards: Array.Empty<BCardDto>());

        private async Task TheCasterUses_(long[] castIds)
        {
            foreach (var castId in castIds)
            {
                var monster = World.SpawnMonster(map: _map);
                Assert.IsTrue(await _service.Hit(_caster.Character, monster, new HitArguments { SkillId = castId }));
            }
        }

        private void FourSecondsPass() => World.Clock.AdvanceSeconds(4);

        private void TheNextBlowMisses()
        {
            _map.LastPackets.Clear();
            World.Freeze<Mock<IHitQueue>>().Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .ReturnsAsync(new HitOutcome(HitStatus.Missed, 0, SuPacketHitMode.Miss, false));
        }

        private void LandEveryHit() => World.EveryHitLands(r =>
        {
            _drawnEffects.Add(r.Skill.Effect);
            _attackPercents.Add(r.Skill.AttackPercent);
        });

        private void TheMissShouldBeDrawnAs_(short effect) =>
            Assert.AreEqual((long)effect, _map.LastPackets.OfType<SuPacket>().Single().SkillEffect);

        private void TheLastEffectShouldBe_(short effect) => Assert.AreEqual(effect, _drawnEffects[^1]);

        private void TheAttackPercentsShouldBe_(int[] percents) => CollectionAssert.AreEqual(percents, _attackPercents);

        private void TheEffectsShouldBe_(short[] effects) => CollectionAssert.AreEqual(effects, _drawnEffects);
    }
}
