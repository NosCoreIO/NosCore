//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // BCard 46/41 on a monster's skill: "Transforms %s into %s", as the Chicken King's cry does to the eggs around him.
    [TestClass]
    public class TransformMonstersSkillTests
    {
        private const short King = 388;
        private const short Egg = 390;
        private const short Eggy = 383;
        private const short Bystander = 384;
        private const short Reach = 20;

        private static readonly List<NpcMonsterDto> Kinds =
        [
            new() { NpcMonsterVNum = King, Level = 65, MaxHp = 1000, MaxMp = 100 },
            new() { NpcMonsterVNum = Egg, Level = 1, MaxHp = 10 },
            new() { NpcMonsterVNum = Eggy, Level = 1, MaxHp = 50, CanWalk = true },
            new() { NpcMonsterVNum = Bystander, Level = 1, MaxHp = 50 },
        ];

        private static readonly SkillDto Cry = new() { SkillVNum = 463, TargetType = SkillReach.SelfSkill, TargetRange = Reach };

        private TestWorld World;
        private ClientSession _player;
        private MapInstance _map;
        private MonsterComponentBundle _king;
        private readonly Mock<ISkillResolver> _skills = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _player = await World.CreateSessionAsync();
            _map = _player.Character.MapInstance;
            World.Inject(Kinds);
            World.UseReal<INpcMonsterCatalog, NpcMonsterCatalog>();
            World.UseReal<ISummonService, SummonService>();
            World.Inject(_skills.Object);
            _skills.Setup(s => s.Describe(Cry, It.IsAny<SpPartnerRank>())).Returns(new SkillInfo(
                SkillVnum: Cry.SkillVNum, CastId: 0, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: Reach, TargetType: SkillReach.SelfSkill,
                Element: 0, MpCost: 0, BCards:
                [
                    new BCardDto
                    {
                        Type = BCardEffect.SpecialBehaviourTransformInto.Type(),
                        SubType = BCardEffect.SpecialBehaviourTransformInto.SubType(), FirstData = Egg, SecondData = Eggy,
                    },
                ], Kind: SkillKind.Support));
            _king = Spawn(King, 30, 30);
        }

        [TestMethod]
        public Task TheMonstersInReachBecomeTheOtherKindOnTheirCell() =>
            new Spec("The cry turns the eggs in its reach, and nothing else")
                .Given(A_StandsAt_, Egg, (short)32, (short)31)
                .And(A_StandsAt_, Egg, (short)10, (short)30)
                .And(A_StandsAt_, Egg, (short)9, (short)30)
                .And(A_StandsAt_, Bystander, (short)31, (short)30)
                .WhenAsync(TheKingCriesAsync)
                .Then(TheStanding_ShouldBeAt_, Eggy, new[] { (10, 30), (32, 31) })
                .And(TheStanding_ShouldBeAt_, Egg, new[] { (9, 30) })
                .And(TheStanding_ShouldBeAt_, Bystander, new[] { (31, 30) })
                .ExecuteAsync();

        [TestMethod]
        public Task ADeadMonsterStaysDead() =>
            new Spec("An egg broken before the cry hatches into nothing")
                .Given(ABrokenEggLiesNextToTheKing)
                .WhenAsync(TheKingCriesAsync)
                .Then(TheStanding_ShouldBeAt_, Eggy, System.Array.Empty<(int, int)>())
                .ExecuteAsync();

        [TestMethod]
        public Task ATargetOfTheScriptStaysOne() =>
            new Spec("A monster the script waits for is still waited for once transformed")
                .Given(AnEggTheScriptWaitsForStandsNextToTheKing)
                .WhenAsync(TheKingCriesAsync)
                .Then(TheEggyShouldBeATarget)
                .ExecuteAsync();

        private MonsterComponentBundle Spawn(short vnum, short x, short y) =>
            _map.SummonMonster(Kinds.Single(kind => kind.NpcMonsterVNum == vnum), x, y, true);

        private void A_StandsAt_(short vnum, short x, short y) => Spawn(vnum, x, y);

        private void ABrokenEggLiesNextToTheKing()
        {
            var egg = Spawn(Egg, 31, 31);
            egg.IsAlive = false;
        }

        private void AnEggTheScriptWaitsForStandsNextToTheKing()
        {
            var egg = Spawn(Egg, 31, 31);
            egg.IsTarget = true;
        }

        private async Task TheKingCriesAsync() => Assert.IsTrue(await World
            .Create<GameObject.Services.BattleService.BattleService>()
            .Hit(_king, _player.Character, new HitArguments { Skill = Cry }));

        private IEnumerable<MonsterComponentBundle> Standing(short vnum) =>
            _map.EnumerateMonsters().Where(monster => monster.IsAlive && monster.VNum == vnum);

        private void TheStanding_ShouldBeAt_(short vnum, (int, int)[] cells) => CollectionAssert.AreEquivalent(cells,
            Standing(vnum).Select(monster => ((int)monster.PositionX, (int)monster.PositionY)).ToArray());

        private void TheEggyShouldBeATarget() => Assert.IsTrue(Standing(Eggy).Single().IsTarget);
    }
}
