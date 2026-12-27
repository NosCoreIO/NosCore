//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.MateService
{
    [TestClass]
    public class MateAttackServiceTests
    {
        private TestWorld World;
        private ClientSession _session;
        private MapInstance _map;
        private Mock<IBattleService> _battleService;
        private MateComponentBundle _pet;
        private MonsterComponentBundle _monster;
        private bool _attacked;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _map = World.GetBaseMap(0);
            _session.Character.MapInstance = _map;
            _battleService = World.Freeze<Mock<IBattleService>>();
            _battleService.Setup(s => s.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()))
                .ReturnsAsync(true);

            var pet = TestMates.Pet(_session.Character.CharacterId);
            pet.NpcMonster.BasicRange = 1;
            pet.NpcMonster.BasicCooldown = 10;
            _session.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(_session.Character, _map, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            _pet = pet.Entity.NotNull();
        }

        [TestMethod]
        public async Task APetHitsAMonsterInReachWithItsBasicAttack()
        {
            await new Spec("A pet's basic attack on a monster in reach goes through the battle service as a basic attack")
                .Given(AMonsterAt_, (short)6, (short)5)
                .WhenAsync(ThePetAttacks)
                .Then(TheAttackShouldBe_, true)
                .And(ThePetShouldHaveHit_Times, 1)
                .And(TheHitShouldBeABasicAttack)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALedNpcStrikesWithTheSkillItAttacksWith()
        {
            await new Spec("An NPC a player leads strikes with its kind's own attack, as when it fights by itself")
                .Given(ALedNpcWhoseAttackIsASkill)
                .And(AMonsterAt_, (short)8, (short)5)
                .WhenAsync(TheNpcAttacks)
                .Then(TheAttackShouldBe_, true)
                .And(TheHitShouldBeThatSkill)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALedNpcsOwnBlowDoesNotHoldUpItsLeadersOrder()
        {
            await new Spec("An NPC that just struck by itself obeys the next order, then leaves its own blows until the order's pause is over")
                .Given(ALedNpcWhoseAttackIsASkill)
                .And(AMonsterAt_, (short)8, (short)5)
                .And(TheNpcJustStruckByItself)
                .WhenAsync(TheNpcAttacks)
                .Then(TheAttackShouldBe_, true)
                .And(TheNpcStrikesByItselfAgainAfter_Seconds, 2)
                .WhenAsync(TheNpcAttacks)
                .Then(TheAttackShouldBe_, false)
                .ExecuteAsync();
        }

        private SkillCooldownComponent Cooldowns => _map.EcsWorld.TryGetComponent<SkillCooldownComponent>(_npc.Entity).NotNull();

        private void TheNpcJustStruckByItself() =>
            Cooldowns.NextUsableAt[0] = World.Clock.GetCurrentInstant().Plus(Duration.FromSeconds(5));

        private void TheNpcStrikesByItselfAgainAfter_Seconds(int seconds) =>
            Assert.AreEqual(World.Clock.GetCurrentInstant().Plus(Duration.FromSeconds(seconds)), Cooldowns.NextUsableAt[0]);

        private NpcComponentBundle _npc;

        private void ALedNpcWhoseAttackIsASkill()
        {
            World.Inject(new List<SkillDto> { new() { SkillVNum = 532, CastId = 1, Range = 3, Type = 2 } });
            World.Inject(new List<NpcMonsterSkillDto>
            {
                new() { NpcMonsterSkillId = 1, NpcMonsterVNum = 503, SkillVNum = 533, Rate = 20 },
                new() { NpcMonsterSkillId = 2, NpcMonsterVNum = 503, SkillVNum = 532, IsBasicAttack = true },
            });
            World.UseReal<INpcCombatCatalog, NpcCombatCatalog>();
            _npc = _map.SummonNpc(new NpcMonsterDto { NpcMonsterVNum = 503, MaxHp = 10, BasicRange = 1, BasicCooldown = 10 }, 5, 5);
            _npc.LeaderId = _session.Character.CharacterId;
        }

        private async Task TheNpcAttacks() =>
            _attacked = await World.Create<MateAttackService>().BasicAttackAsync(_npc, _monster);

        private void TheHitShouldBeThatSkill() =>
            _battleService.Verify(s => s.Hit(It.Is<IAliveEntity>(e => e.VisualId == _npc.VisualId), It.IsAny<IAliveEntity>(),
                It.Is<HitArguments>(a => !a.BasicAttack && a.SkillId == 1 && a.Skill != null && a.Skill.SkillVNum == 532)), Times.Once);

        [TestMethod]
        public async Task APetDoesNotAttackWhileATalkStopsTheRoom()
        {
            await new Spec("A pet's basic attack is refused while a talk stops the room")
                .Given(AMonsterAt_, (short)6, (short)5)
                .And(ATalkStopsTheRoom)
                .WhenAsync(ThePetAttacks)
                .Then(TheAttackShouldBe_, false)
                .And(ThePetShouldHaveHit_Times, 0)
                .ExecuteAsync();
        }

        private void ATalkStopsTheRoom() => _map.OnlyPlayersAct = true;

        [TestMethod]
        public async Task ACardThatLengthensTheRangeOfAttacksDoesItForAPet()
        {
            await new Spec("A pet that holds a card for a longer attack range strikes a monster it does not reach without it")
                .Given(AMonsterAt_, (short)9, (short)5)
                .AndAsync(ThePetHoldsACardOf_CellsMore, 2)
                .WhenAsync(ThePetAttacks)
                .Then(TheAttackShouldBe_, true)
                .ExecuteAsync();
        }

        private Task ThePetHoldsACardOf_CellsMore(int cells) => World.UseReal<IBuffService, BuffService>().Create<IBuffService>()
            .ApplyAsync(_pet, new CardDto { CardId = 74, Duration = 600 }, [new BCardDto
            {
                CardId = 74, Type = BCardEffect.FearSkillAttackRangedIncreased.Type(),
                SubType = BCardEffect.FearSkillAttackRangedIncreased.SubType(), FirstData = cells
            }], _session.Character);

        [TestMethod]
        public async Task AMonsterOutOfReachIsRefused()
        {
            await new Spec("A monster beyond the pet's basic range is not hit")
                .Given(AMonsterAt_, (short)0, (short)0)
                .WhenAsync(ThePetAttacks)
                .Then(TheAttackShouldBe_, false)
                .And(ThePetShouldHaveHit_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(8, 0, true)]
        [DataRow(9, 0, false)]
        [DataRow(10, 2, true)]
        [DataRow(11, 2, false)]
        public async Task ALargeMonsterIsHitFromFurtherAway(int x, int size, bool hit)
        {
            await new Spec("A pet hits a monster from as many cells further away as the monster's size, however slow the monster's own blow")
                .Given(AMonsterOfSize_WithASlowBlowAt_, size, (short)x)
                .WhenAsync(ThePetAttacks)
                .Then(TheAttackShouldBe_, hit)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonsterOnAnotherMapIsRefused()
        {
            await new Spec("A monster on another map is not hit")
                .Given(AMonsterOnAnotherMap)
                .WhenAsync(ThePetAttacks)
                .Then(TheAttackShouldBe_, false)
                .And(ThePetShouldHaveHit_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAttackWaitsForTheBasicCooldown()
        {
            await new Spec("A pet cannot hit again before its basic cooldown is over")
                .Given(AMonsterAt_, (short)6, (short)5)
                .AndAsync(ThePetAttacks)
                .WhenAsync(ThePetAttacks)
                .Then(TheAttackShouldBe_, false)
                .And(ThePetShouldHaveHit_Times, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAttackIsBackAfterTheBasicCooldown()
        {
            await new Spec("A pet hits again once its basic cooldown is over")
                .Given(AMonsterAt_, (short)6, (short)5)
                .AndAsync(ThePetAttacks)
                .And(_SecondsPass, 1)
                .WhenAsync(ThePetAttacks)
                .Then(TheAttackShouldBe_, true)
                .And(ThePetShouldHaveHit_Times, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABlowWithACastTimeIsWoundUpWithoutHoldingTheOwnerUp()
        {
            var blow = new TaskCompletionSource<bool>();
            await new Spec("A pet winding up its blow answers its owner at once, takes no second order and counts its cooldown from the order")
                .Given(ThePetsBlowHasACastTime)
                .And(TheBlowLandsWith_, blow)
                .And(AMonsterAt_, (short)6, (short)5)
                .WhenAsync(ThePetAttacks)
                .Then(TheAttackShouldBe_, true)
                .WhenAsync(ThePetAttacks)
                .Then(TheAttackShouldBe_, false)
                .WhenAsync(TheBlowLands, blow)
                .And(_SecondsPass, 1)
                .AndAsync(ThePetAttacks)
                .Then(TheAttackShouldBe_, true)
                .AndAsync(ThePetShouldSoonHaveHit_Times, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABlowIsNotStruckAtAMonsterGoneBeforeItsWindUpBegan()
        {
            await new Spec("A pet ordered to strike a monster that is gone by its wind-up strikes nothing and is free again")
                .Given(ThePetsBlowHasACastTime)
                .And(AMonsterAt_, (short)6, (short)5)
                .WhenAsync(ThePetAttacksAMonsterThatGoesAtOnce)
                .ThenAsync(ThePetIsSoonFreeAgain)
                .And(ThePetShouldHaveHit_Times, 0)
                .ExecuteAsync();
        }

        private Task ThePetAttacksAMonsterThatGoesAtOnce() => _map.Executor.RunAsync(async () =>
        {
            await ThePetAttacks();
            _map.EcsWorld.DestroyEntity(_monster.Entity);
        });

        private Task ThePetIsSoonFreeAgain() => Eventually.TrueAsync(() => _pet.CastingUntil == Instant.MinValue);

        private void ThePetsBlowHasACastTime() => _pet.NpcMonster.BasicArea = 2;

        private void TheBlowLandsWith_(TaskCompletionSource<bool> blow) =>
            _battleService.Setup(s => s.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()))
                .Returns(blow.Task);

        private async Task TheBlowLands(TaskCompletionSource<bool> blow)
        {
            blow.SetResult(true);
            await Eventually.TrueAsync(() => _pet.CastingUntil == Instant.MinValue);
        }

        private async Task ThePetShouldSoonHaveHit_Times(int times)
        {
            await Eventually.TrueAsync(() => _battleService.Invocations.Count == times);
            ThePetShouldHaveHit_Times(times);
        }

        private void AMonsterAt_(short x, short y) =>
            _monster = _map.SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 100 }, x, y, false);

        private void AMonsterOfSize_WithASlowBlowAt_(int size, short x) =>
            _monster = _map.SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 100, CellSize = (byte)size, BasicArea = 90 }, x, 5, false);

        private void AMonsterOnAnotherMap() =>
            _monster = World.GetBaseMap(TestWorld.ShopMapId)
                .SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 100 }, 6, 5, false);

        private void _SecondsPass(int seconds) => World.Clock.Advance(Duration.FromSeconds(seconds));

        private async Task ThePetAttacks() =>
            _attacked = await World.Create<MateAttackService>().BasicAttackAsync(_pet, _monster);

        private void TheAttackShouldBe_(bool attacked) => Assert.AreEqual(attacked, _attacked);

        private void ThePetShouldHaveHit_Times(int times) =>
            _battleService.Verify(s => s.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()),
                Times.Exactly(times));

        private void TheHitShouldBeABasicAttack() =>
            _battleService.Verify(s => s.Hit(
                It.Is<IAliveEntity>(e => e.VisualType == VisualType.Npc && e.VisualId == _pet.VisualId),
                It.Is<IAliveEntity>(e => e.VisualType == VisualType.Monster && e.VisualId == _monster.VisualId),
                It.Is<HitArguments>(a => a.BasicAttack && a.Skill == null)), Times.Once);
    }
}
