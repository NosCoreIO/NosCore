//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // Cards that change a blow for who bears them: Mark of the Moon (691), Laurena's Mighty Curse (1440),
    // Merling Curse (920) and Serious Injury (897).
    [TestClass]
    public class MarkAndCurseCardTests
    {
        private const short MarkCard = 691;
        private const short SkillVNum = 1609;

        private static readonly SkillInfo Blow =
            new(1, 1, 0, 0, 0, 0, 0, TargetHitType.SingleTargetHit, 20, 0, SkillReach.TargetedSkill, 0, 0, []);

        private TestWorld World;
        private ClientSession _session;
        private ClientSession _other;
        private MonsterComponentBundle _monster;
        private BuffService _buffs;
        private CharacterSkill _skill;
        private int _dealt;

        private PlayerComponentBundle Caster => _session.Character;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _other = await World.CreateSessionAsync();
            _monster = Caster.MapInstance.SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 1000000 }, 5, 5, false);
            _buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(_buffs);
            World.Inject<IBattleStatsProvider>(BattleStats.Provider(_buffs, World.Create<EquipmentStatsService>()));
            World.Inject(ManaShieldMock.Shieldless());
            World.Inject(ManaShieldMock.Armourless());
            World.Freeze<Mock<ISkillResolver>>().Setup(s => s.Resolve(It.IsAny<IAliveEntity>(), 3)).Returns(Blow with { SkillVnum = SkillVNum, CastId = 3 });
            _skill = new CharacterSkill
            {
                SkillVNum = SkillVNum,
                Skill = new SkillDto { SkillVNum = SkillVNum, SkillType = 1, CastId = 3, Cooldown = 100 },
            };
            Caster.Skills[SkillVNum] = _skill;
        }

        [TestMethod]
        public async Task AMarkRaisesOneBlowOfWhoeverPlacedIt() =>
            await new Spec("The next blow on a marked enemy is 25% stronger and takes the mark off")
                .Given(EveryBlowRolls_, 1000)
                .AndAsync(TheCasterMarksTheMonster)
                .WhenAsync(_StrikesTheMonster, (IAliveEntity)Caster)
                .Then(TheBlowShouldDeal_, 1250)
                .WhenAsync(_StrikesTheMonster, (IAliveEntity)Caster)
                .Then(TheBlowShouldDeal_, 1000)
                .ExecuteAsync();

        [TestMethod]
        public async Task SomeoneElsesBlowLeavesTheMark() =>
            await new Spec("Another player's blow is as strong as ever and leaves the mark for its owner")
                .Given(EveryBlowRolls_, 1000)
                .AndAsync(TheCasterMarksTheMonster)
                .WhenAsync(_StrikesTheMonster, (IAliveEntity)_other.Character)
                .Then(TheBlowShouldDeal_, 1000)
                .WhenAsync(_StrikesTheMonster, (IAliveEntity)Caster)
                .Then(TheBlowShouldDeal_, 1250)
                .ExecuteAsync();

        [TestMethod]
        [DataRow(50000, 20000)]
        [DataRow(15000, 15000)]
        public async Task ACurseCapsTheDamageDealt(int rolled, int dealt) =>
            await new Spec("Under Laurena's Mighty Curse a blow deals 20 000 at most")
                .Given(EveryBlowRolls_, rolled)
                .AndAsync(_Holds, (IAliveEntity)Caster, BCardEffect.LordHatusDamageCap, 20000)
                .WhenAsync(_StrikesTheMonster, (IAliveEntity)Caster)
                .Then(TheBlowShouldDeal_, dealt)
                .ExecuteAsync();

        [TestMethod]
        public async Task OnlyAMonsterTakesMoreUnderTheMerlingCurse()
        {
            var stats = World.Create<IBattleStatsProvider>();
            var (monster, player) = (stats.GetStats(_monster).DamageTakenPercent, stats.GetStats(Caster).DamageTakenPercent);

            await _Holds(_monster, BCardEffect.BearSpiritDamageAgainstMonsters, 20);
            await _Holds(Caster, BCardEffect.BearSpiritDamageAgainstMonsters, 20);

            Assert.AreEqual((monster + 20, player), (stats.GetStats(_monster).DamageTakenPercent, stats.GetStats(Caster).DamageTakenPercent));
        }

        [TestMethod]
        [DataRow(9, true)]
        [DataRow(10, false)]
        public async Task ASeriouslyInjuredTargetMayGiveTheCooldownBack(int roll, bool readyAgain)
        {
            World.Random.Setup(r => r.Next(0, 100)).Returns(roll);
            World.EveryHitLands();
            World.Inject<ISkillCastService>(World.Create<SkillCastService>());
            await _Holds(_monster, BCardEffect.InflictSkillCooldownResetOnHitChance, 10);

            Assert.IsTrue(await World.Create<GameObject.Services.BattleService.BattleService>().Hit(Caster, _monster, new HitArguments { SkillId = 3 }));
            await World.Create<ISkillCastService>().SpendAsync(Caster, _skill, 0);

            Assert.AreEqual(readyAgain, _skill.LastUse == null);
            Assert.IsFalse(_skill.IsCooldownForgiven);
        }

        [TestMethod]
        public async Task AMarkWhoseCasterIsGoneChangesNothing()
        {
            EveryBlowRolls_(100);
            var gone = World.SpawnMonster(1099);
            await HoldAsync(_monster, gone, BCardEffect.IncreaseDamageToMarkedEnemy, 25);
            _monster.MapInstance.EcsWorld.DestroyEntity(gone.Entity);

            await _StrikesTheMonster(Caster);

            TheBlowShouldDeal_(100);
        }

        private void EveryBlowRolls_(int damage) => World.Freeze<Mock<IDamageCalculator>>()
            .Setup(c => c.Calculate(It.IsAny<CombatStats>(), It.IsAny<CombatStats>(), It.IsAny<SkillInfo>()))
            .Returns(new DamageResult(damage, SuPacketHitMode.SuccessAttack));

        private Task TheCasterMarksTheMonster() => HoldAsync(_monster, Caster, BCardEffect.IncreaseDamageToMarkedEnemy, 25);

        private Task _Holds(IAliveEntity bearer, BCardEffect effect, int value) => HoldAsync(bearer, null, effect, value);

        private Task HoldAsync(IAliveEntity bearer, IAliveEntity? caster, BCardEffect effect, int value) =>
            _buffs.ApplyAsync(bearer, new CardDto { CardId = MarkCard, GroupId = MarkCard, Duration = 200 },
                [new BCardDto { Type = effect.Type(), SubType = effect.SubType(), FirstData = value }], caster);

        private async Task _StrikesTheMonster(IAliveEntity attacker)
        {
            var hpBefore = _monster.Hp;
            await World.Create<HitQueue>().EnqueueAsync(new HitRequest(attacker, _monster,
                Blow, true, new TaskCompletionSource<HitOutcome>(TaskCreationOptions.RunContinuationsAsynchronously), CancellationToken.None));
            _dealt = hpBefore - _monster.Hp;
        }

        private void TheBlowShouldDeal_(int damage) => Assert.AreEqual(damage, _dealt);
    }
}
