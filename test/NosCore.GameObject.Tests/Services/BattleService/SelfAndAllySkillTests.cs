//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Buff;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Parcel;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class SelfAndAllySkillTests
    {
        private static readonly IReadOnlyList<BCardDto> Cards = new[] { new BCardDto { Type = BCardType.CardType.Buff, SubType = 11, FirstData = 400, SecondData = 13 } };

        private TestWorld World;
        private ClientSession _caster;
        private ClientSession _ally;
        private MapInstance _map;
        private Mock<ISkillResolver> _skillResolver;
        private Mock<ITargetResolver> _targetResolver;
        private Mock<IHitQueue> _hitQueue;
        private Mock<IBuffService> _buffService;
        private Mock<ICastDelayService> _castDelay;
        private readonly Mock<IRandomProvider> _random = new();
        private GameObject.Services.BattleService.BattleService _service;
        private readonly List<IAliveEntity> _hitEntities = new();
        private bool _accepted;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _caster = await World.CreateSessionAsync();
            _ally = await World.CreateSessionAsync();
            _map = World.GetBaseMap(0);
            _caster.Character.MapInstance = _map;
            _ally.Character.MapInstance = _map;
            _caster.Character.PositionX = 10;
            _caster.Character.PositionY = 10;
            _ally.Character.PositionX = 12;
            _ally.Character.PositionY = 10;

            _skillResolver = World.Freeze<Mock<ISkillResolver>>();
            _targetResolver = World.Freeze<Mock<ITargetResolver>>().WithRealSupport(World);
            _hitQueue = World.Freeze<Mock<IHitQueue>>();
            _hitQueue.Setup(q => q.EnqueueAsync(It.IsAny<HitRequest>()))
                .Callback<HitRequest>(r => _hitEntities.Add(r.Target))
                .ReturnsAsync(new HitOutcome(HitStatus.Landed, 10, SuPacketHitMode.SuccessAttack, false));
            _buffService = World.Freeze<Mock<IBuffService>>();
            _castDelay = World.Freeze<Mock<ICastDelayService>>();
            World.Inject(_random.Object);
            World.UseReal<ISkillCastService, SkillCastService>()
                .UseReal<ISavedLocationService, SavedLocationService>();
            _service = World.Create<GameObject.Services.BattleService.BattleService>();
        }

        [TestMethod]
        public async Task ASelfBuffLandsOnTheCaster()
        {
            await new Spec("A skill cast on yourself is accepted and gives you its cards, without a blow")
                .Given(TheSkillTargets_WithHitType_, (byte)1, TargetHitType.ZoneHit)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(TheCastShouldBeAccepted_, true)
                .And(TheCardsShouldReach_, new[] { "caster" })
                .And(NothingShouldBeHit)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task ASkillThatHoldsItsPoseShowsItToTheMap(bool holdsPose)
        {
            await new Spec("The map is told to keep the caster in the skill's attack animation, for a skill that holds it only")
                .Given(ASelfSkillWithAnimation_ThatHoldsItsPose_, (short)30, holdsPose)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(TheMapShouldBeToldToHoldAnimation_, holdsPose ? 30u : (uint?)null)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonstersSupportSkillGoesToItAndTheMonstersAroundIt()
        {
            await new Spec("A monster's self skill reaching around it buffs it and the monsters near it, not the player it fights")
                .Given(AMonsterAt_, (short)10, (short)12)
                .And(AMonsterAt_, (short)12, (short)12)
                .And(AMonsterAt_, (short)30, (short)30)
                .And(TheMonstersSkillTargets_WithHitType_, TargetHitType.SingleAoeTargetHit, Cards)
                .WhenAsync(TheFirstMonsterCastsItOnTheCasterAsync)
                .Then(TheCastShouldBeAccepted_, true)
                .And(TheCardsShouldReachMonsters_, new[] { 0, 1 })
                .And(NothingShouldBeHit)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonstersSelfBuffGoesToItAlone()
        {
            await new Spec("A monster's self skill that only hands out cards buffs the monster alone")
                .Given(AMonsterAt_, (short)10, (short)12)
                .And(AMonsterAt_, (short)12, (short)12)
                .And(TheMonstersSkillTargets_WithHitType_, TargetHitType.SingleTargetHit, Cards)
                .WhenAsync(TheFirstMonsterCastsItOnTheCasterAsync)
                .Then(TheCardsShouldReachMonsters_, new[] { 0 })
                .And(NothingShouldBeHit)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonstersOtherSelfSkillStillStrikes()
        {
            await new Spec("A monster's self skill that does more than hand out cards still strikes its target")
                .Given(AMonsterAt_, (short)10, (short)12)
                .And(TheMonstersSkillTargets_WithHitType_, TargetHitType.SingleTargetHit,
                    (IReadOnlyList<BCardDto>)[new BCardDto { Type = BCardType.CardType.FearSkill, SubType = 11 }])
                .WhenAsync(TheFirstMonsterCastsItOnTheCasterAsync)
                .Then(_HitsShouldBeSent, 1)
                .ExecuteAsync();
        }

        private readonly List<MonsterComponentBundle> _monsters = new();
        private readonly List<NosCore.Data.Dto.MapMonsterDto> _spawns = new();
        private SkillDto _monsterSkill;

        private void AMonsterAt_(short x, short y)
        {
            _spawns.Add(new NosCore.Data.Dto.MapMonsterDto { MapMonsterId = 9001 + _spawns.Count, MapId = 0, MapX = x, MapY = y, VNum = 333 });
            _map.LoadMonsters(_spawns, new NpcMonsterCatalog(new List<NpcMonsterDto>
            {
                new() { NpcMonsterVNum = 333, Level = 10, MaxHp = 1000, MaxMp = 10, IsHostile = true },
            }));
            _monsters.Clear();
            _monsters.AddRange(_spawns.Select(spawn => _map.EnumerateMonsters().Single(m => m.VisualId == spawn.MapMonsterId)));
        }

        private void TheMonstersSkillTargets_WithHitType_(TargetHitType hitType, IReadOnlyList<BCardDto> cards)
        {
            _monsterSkill = new SkillDto { SkillVNum = 567, CastId = 0, TargetType = 1, HitType = (byte)hitType, TargetRange = 4 };
            _skillResolver.Setup(r => r.Describe(_monsterSkill, It.IsAny<SpPartnerRank>())).Returns(new SkillInfo(
                SkillVnum: 567, CastId: 0, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                Type: 0, HitType: hitType, Range: 2, TargetRange: 4, TargetType: 1,
                Element: 0, MpCost: 0, BCards: cards));
            IAliveEntity monster = _monsters[0];
            IAliveEntity player = _caster.Character;
            _targetResolver.Setup(r => r.Resolve(monster, player, It.IsAny<SkillInfo>())).Returns(new[] { player });
        }

        private async Task TheFirstMonsterCastsItOnTheCasterAsync() =>
            _accepted = await _service.Hit(_monsters[0], _caster.Character, new HitArguments { Skill = _monsterSkill });

        private void TheCardsShouldReachMonsters_(int[] which)
        {
            var reached = _buffService.Invocations
                .Where(i => i.Method.Name == nameof(IBuffService.InflictCardsAsync))
                .Select(i => i.Arguments[0] is IAliveEntity e ? (e.VisualType, e.VisualId) : (VisualType.Map, -1L))
                .ToList();
            CollectionAssert.AreEquivalent(which.Select(i => (VisualType.Monster, _monsters[i].VisualId)).ToList(), reached);
        }

        [TestMethod]
        public async Task AnAllyBuffIsRefusedOnAMonsterThatCannotBeStruck()
        {
            await new Spec("A monster out of reach of blows, such as one in the middle of a leap, is still no ally")
                .Given(AMonsterAt_, (short)12, (short)12)
                .And(TheMonsterCannotBeStruck)
                .And(TheSkillTargets_WithHitType_, (byte)2, TargetHitType.SingleTargetHit)
                .WhenAsync(TheCasterCastsItOnTheMonsterAsync)
                .Then(TheCastShouldBeAccepted_, false)
                .And(TheCardsShouldReachMonsters_, Array.Empty<int>())
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAllyBuffIsRefusedOnAPlayerWhoLeavesDuringTheCast()
        {
            await new Spec("A friend who left the map before the cast ended gets nothing")
                .Given(TheAllySkillTakesTimeToCast)
                .And(TheAllyLeavesTheMapDuringTheCast)
                .WhenAsync(TheCasterCastsItOn_, "ally")
                .Then(TheCastShouldBeAccepted_, false)
                .And(TheCardsShouldReach_, Array.Empty<string>())
                .ExecuteAsync();
        }

        private void TheAllySkillTakesTimeToCast()
        {
            IAliveEntity caster = _caster.Character;
            _skillResolver.Setup(r => r.Resolve(caster, 1L)).Returns(new SkillInfo(
                SkillVnum: 207, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 10, TargetRange: 0, TargetType: SkillReach.AllySkill,
                Element: 0, MpCost: 0, BCards: Cards, CastTime: 2));
        }

        private void TheAllyLeavesTheMapDuringTheCast() =>
            _castDelay.Setup(d => d.WaitAsync(It.IsAny<NodaTime.Duration>()))
                .Callback(() => _ally.Character.MapInstance = World.GetBaseMap(1))
                .Returns(Task.CompletedTask);

        private void TheMonsterCannotBeStruck()
        {
            var monster = _monsters[0];
            monster.NoAttack = true;
        }

        private async Task TheCasterCastsItOnTheMonsterAsync() =>
            _accepted = await _service.Hit(_caster.Character, _monsters[0], new HitArguments { SkillId = 1 });

        [TestMethod]
        public async Task AnAllyBuffLandsOnTheChosenPlayer()
        {
            await new Spec("A skill cast on a friendly player gives that player its cards")
                .Given(TheSkillTargets_WithHitType_, (byte)2, TargetHitType.SingleTargetHit)
                .WhenAsync(TheCasterCastsItOn_, "ally")
                .Then(TheCastShouldBeAccepted_, true)
                .And(TheCardsShouldReach_, new[] { "ally" })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAllyBuffCannotBeCastOnAMonster()
        {
            await new Spec("A skill meant for a friendly player is refused on a monster")
                .Given(TheSkillTargets_WithHitType_, (byte)2, TargetHitType.SingleTargetHit)
                .WhenAsync(TheCasterCastsItOn_, "monster")
                .Then(TheCastShouldBeAccepted_, false)
                .And(TheCardsShouldReach_, Array.Empty<string>())
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATargetedSupportSkillLandsOnTheChosenPlayer()
        {
            await new Spec("A support skill aimed at a selected character, such as Healing, gives a friendly player its cards")
                .Given(TheTargetedSupportSkill)
                .WhenAsync(TheCasterCastsItOn_, "ally")
                .Then(TheCastShouldBeAccepted_, true)
                .And(TheCardsShouldReach_, new[] { "ally" })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATargetedSupportSkillChangesTheChosenPlayersBars()
        {
            await new Spec("Healing aimed at a friendly player restores that player's HP, not the caster's")
                .Given(TheTargetedSupportSkill)
                .WhenAsync(TheCasterCastsItOn_, "ally")
                .Then(TheSkillsBarsShouldChangeFor_, new[] { "ally" })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATargetedSupportSkillCannotBeCastOnAMonster()
        {
            await new Spec("A support skill aimed at a selected character is refused on a monster")
                .Given(TheTargetedSupportSkill)
                .WhenAsync(TheCasterCastsItOn_, "monster")
                .Then(TheCastShouldBeAccepted_, false)
                .And(TheCardsShouldReach_, Array.Empty<string>())
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGroupBuffLandsOnTheFriendlyPlayersAround()
        {
            await new Spec("A skill buffing everyone around reaches the caster and the friendly players in its range")
                .Given(TheSkillTargets_WithHitType_, (byte)1, TargetHitType.SingleAoeTargetHit)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(TheCardsShouldReach_, new[] { "caster", "ally" })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGroupBuffLeavesOutAPlayerOutOfRange()
        {
            await new Spec("A friendly player outside the range is not buffed")
                .Given(TheSkillTargets_WithHitType_, (byte)1, TargetHitType.SingleAoeTargetHit)
                .And(TheAllyWalksAway)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(TheCardsShouldReach_, new[] { "caster" })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGroupBuffLandsOnThePetsOutAround()
        {
            await new Spec("A skill buffing everyone around also reaches the pets the caster and the ally have out")
                .Given(TheSkillTargets_WithHitType_, (byte)1, TargetHitType.SingleAoeTargetHit)
                .AndAsync(TheCasterAndTheAllyHaveAPetOutAt_, (short)11)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(TheCardsShouldReach_, new[] { "caster", "ally", "caster's pet", "ally's pet" })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGroupBuffLeavesOutAPetOutOfRange()
        {
            await new Spec("A pet outside the range is not buffed")
                .Given(TheSkillTargets_WithHitType_, (byte)1, TargetHitType.SingleAoeTargetHit)
                .AndAsync(TheCasterAndTheAllyHaveAPetOutAt_, (short)30)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(TheCardsShouldReach_, new[] { "caster", "ally" })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGroupBuffShowsTheSkillLandingOnEachFriendAround()
        {
            await new Spec("Every friend a group buff reaches besides the caster sees the skill land on them")
                .Given(TheSkillTargets_WithHitType_, (byte)1, TargetHitType.SingleAoeTargetHit)
                .AndAsync(TheCasterAndTheAllyHaveAPetOutAt_, (short)11)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(TheSkillShouldBeShownLandingOn_, new[] { "ally", "caster's pet", "ally's pet" })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGroupBuffRefreshesTheBarsOfEachPetItReaches()
        {
            await new Spec("Each owner gets their buffed pet's bars again, so the new buff shows under it")
                .Given(TheSkillTargets_WithHitType_, (byte)1, TargetHitType.SingleAoeTargetHit)
                .AndAsync(TheCasterAndTheAllyHaveAPetOutAt_, (short)11)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(_ShouldGetTheBarsOf_, "caster", "caster's pet")
                .And(_ShouldGetTheBarsOf_, "ally", "ally's pet")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAttackAroundTheCasterHitsTheEnemiesAround()
        {
            await new Spec("A skill hitting around the caster strikes each enemy in its area and buffs nobody")
                .Given(TheSkillTargets_WithHitType_, (byte)1, TargetHitType.SingleTargetHitCombo)
                .And(TwoMonstersStandAroundTheCaster)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(TheCastShouldBeAccepted_, true)
                .And(_HitsShouldBeSent, 2)
                .And(TheCardsShouldReach_, Array.Empty<string>())
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAttackAroundAHiddenCasterCarriesItsAmbushAndRevealsTheCaster()
        {
            await new Spec("A hidden caster striking all around adds the skill's ambush damage to every blow, then shows up")
                .Given(TheSkillAroundTheCasterCarriesAnAmbushOf_, 300)
                .And(TwoMonstersStandAroundTheCaster)
                .And(TheCasterIsHidden)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(EveryBlowShouldCarryAnAmbushOf_, 300)
                .And(TheCasterShouldBeRevealed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillThatRevealsHiddenEnemiesShowsTheHiddenOnesInItsRange()
        {
            await new Spec("A skill revealing hidden enemies within its range shows the hidden one and leaves the other alone")
                .Given(TheSkillAroundTheCasterRevealsHiddenEnemiesWithin_Cells, 10)
                .And(TwoMonstersStandAroundTheCaster)
                .And(TwoEnemiesStandWithin_CellsAndOneIsHidden, 10)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(OnlyTheHiddenEnemyShouldBeRevealed)
                .ExecuteAsync();
        }

        private IAliveEntity? _hiddenEnemy;
        private IAliveEntity? _visibleEnemy;

        private void TheSkillAroundTheCasterRevealsHiddenEnemiesWithin_Cells(int range)
        {
            IAliveEntity caster = _caster.Character;
            _skillResolver.Setup(r => r.Resolve(caster, 1L)).Returns(new SkillInfo(
                SkillVnum: 207, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                Type: 0, HitType: TargetHitType.SingleTargetHitCombo, Range: 0, TargetRange: 4, TargetType: 1,
                Element: 0, MpCost: 0, BCards: new[]
                {
                    new BCardDto
                    {
                        Type = BCardEffect.RevealsHiddenEnemy.Type(),
                        SubType = BCardEffect.RevealsHiddenEnemy.SubType(),
                        FirstData = range,
                    },
                }));
        }

        private void TwoEnemiesStandWithin_CellsAndOneIsHidden(int range)
        {
            _hiddenEnemy = World.SpawnMonster(map: _map);
            _visibleEnemy = World.SpawnMonster(map: _map);
            IAliveEntity caster = _caster.Character;
            _targetResolver.Setup(r => r.ResolveAround(caster, _map, range)).Returns(new[] { _hiddenEnemy, _visibleEnemy });
            _buffService.Setup(b => b.HasEffect(_hiddenEnemy, BCardEffect.SpecialActionsHide)).Returns(true);
        }

        private void OnlyTheHiddenEnemyShouldBeRevealed()
        {
            _buffService.Verify(b => b.RemoveEffectAsync(It.Is<IAliveEntity>(e => ReferenceEquals(e, _hiddenEnemy)), BCardEffect.SpecialActionsHide), Times.Once);
            _buffService.Verify(b => b.RemoveEffectAsync(It.Is<IAliveEntity>(e => ReferenceEquals(e, _visibleEnemy)), It.IsAny<BCardEffect>()), Times.Never);
        }

        [TestMethod]
        public async Task APetsBasicAttackStrikesTheMonster()
        {
            await new Spec("A pet with no skill of its own still lands its basic attack on a monster")
                .GivenAsync(ThePetOfTheCasterOnlyHasABasicAttack)
                .WhenAsync(ThePetAttacksAMonster)
                .Then(TheCastShouldBeAccepted_, true)
                .And(_HitsShouldBeSent, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATeamBuffReachesTheCastersNosMatesWhereverTheyStand()
        {
            await new Spec("A skill for the caster's NosMate team buffs the caster and its pets, not the ally or the ally's pet")
                .Given(TheSkillTargets_WithHitType_, (byte)1, TargetHitType.ZoneHit)
                .AndAsync(TheCasterAndTheAllyHaveAPetOutAt_, (short)30)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(TheCardsShouldReach_, new[] { "caster", "caster's pet" })
                .And(TheSkillShouldBeShownLandingOn_, new[] { "caster's pet" })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APetsTeamBuffAlsoReachesItsOwner()
        {
            await new Spec("A NosMate's team skill buffs the NosMate and the player it belongs to")
                .GivenAsync(ThePetOfTheCasterHasATeamSkill)
                .WhenAsync(ThePetCastsItOnItself)
                .Then(TheCardsShouldReach_, new[] { "caster's pet", "caster" })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APetsGroupBuffLandsOnThePetOnce()
        {
            await new Spec("A NosMate's skill buffing everyone around lands once on the NosMate and once on each friend in range")
                .GivenAsync(ThePetOfTheCasterHasAGroupSkill)
                .WhenAsync(ThePetCastsItOnItself)
                .Then(TheCardsShouldReach_, new[] { "caster's pet", "caster", "ally" })
                .And(TheSkillShouldBeShownLandingOn_, new[] { "caster", "ally" })
                .ExecuteAsync();
        }

        private async Task ThePetOfTheCasterHasAGroupSkill()
        {
            await ThePetOfTheCasterHasATeamSkill();
            IAliveEntity caster = _pet;
            _skillResolver.Setup(r => r.Resolve(caster, It.IsAny<long>())).Returns(new SkillInfo(
                SkillVnum: 754, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                Type: 0, HitType: TargetHitType.SingleAoeTargetHit, Range: 0, TargetRange: 30, TargetType: 1,
                Element: 0, MpCost: 0, BCards: Cards));
        }

        private async Task ThePetOfTheCasterHasATeamSkill()
        {
            var pet = TestMates.Pet(_caster.Character.CharacterId);
            _caster.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(_caster.Character, _map, 30, 10, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            _pet = pet.Entity ?? throw new InvalidOperationException();
            _pets["caster's pet"] = pet.MateTransportId;
            IAliveEntity caster = _pet;
            _skillResolver.Setup(r => r.Resolve(caster, It.IsAny<long>())).Returns(new SkillInfo(
                SkillVnum: 1604, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                Type: 0, HitType: TargetHitType.ZoneHit, Range: 0, TargetRange: 5, TargetType: 1,
                Element: 0, MpCost: 0, BCards: Cards));
            _map.LastPackets.Clear();
        }

        private async Task ThePetCastsItOnItself() => _accepted = await _service.Hit(_pet, _pet, new HitArguments { SkillId = 1 });

        private MateComponentBundle _pet;
        private readonly Dictionary<string, long> _pets = new();

        private async Task TheCasterAndTheAllyHaveAPetOutAt_(short x)
        {
            foreach (var (name, owner) in new[] { ("caster's pet", _caster), ("ally's pet", _ally) })
            {
                var pet = TestMates.Pet(owner.Character.CharacterId);
                owner.Character.Mates[pet.MateTransportId] = pet;
                await pet.SpawnAsync(owner.Character, _map, x, 10, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
                _pets[name] = pet.MateTransportId;
            }

            _map.LastPackets.Clear();
        }

        private long VisualIdOf(string who) => who switch
        {
            "caster" => _caster.Character.VisualId,
            "ally" => _ally.Character.VisualId,
            _ => _pets[who],
        };

        private void _ShouldGetTheBarsOf_(string owner, string pet)
        {
            var session = owner == "caster" ? _caster : _ally;
            Assert.IsTrue(session.LastPackets.OfType<PstPacket>().Any(p => p.VisualId == _pets[pet]));
        }

        private void TheSkillShouldBeShownLandingOn_(string[] who)
        {
            var landed = _map.LastPackets.OfType<SuPacket>()
                .Where(su => su.HitMode == SuPacketHitMode.AttackedInAoe)
                .Select(su => su.TargetId)
                .ToList();
            CollectionAssert.AreEquivalent(who.Select(VisualIdOf).ToList(), landed);
        }

        private async Task ThePetOfTheCasterOnlyHasABasicAttack()
        {
            var pet = TestMates.Pet(_caster.Character.CharacterId);
            await pet.SpawnAsync(_caster.Character, _map, 11, 10, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
            _pet = pet.Entity ?? throw new InvalidOperationException();
            IAliveEntity attacker = _pet;
            _skillResolver.Setup(r => r.Resolve(attacker, It.IsAny<long>())).Returns(new SkillInfo(
                SkillVnum: 0, CastId: 0, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 1, TargetRange: 0, TargetType: 1,
                Element: 0, MpCost: 0, BCards: Array.Empty<BCardDto>()));
        }

        private async Task ThePetAttacksAMonster()
        {
            IAliveEntity monster = World.SpawnMonster(map: _map);
            IAliveEntity attacker = _pet;
            _targetResolver.Setup(r => r.Resolve(attacker, monster, It.IsAny<SkillInfo>())).Returns(new[] { monster });
            _accepted = await _service.Hit(_pet, monster, new HitArguments());
        }

        [TestMethod]
        public async Task APartnerSkillCardForSelfAndOwnerAlsoReachesTheOwner()
        {
            await new Spec("A skill card meant for the NosMate and its owner goes on the owner as well")
                .GivenAsync(ThePetOfTheCasterHasASkillWithASelfAndOwnerCard)
                .WhenAsync(ThePetAttacksAMonster)
                .Then(TheSelfAndOwnerCardShouldGoOnTheCaster)
                .ExecuteAsync();
        }

        private static readonly BCardDto SelfAndOwnerCard = new()
        {
            Type = BCardEffect.TriggerOnSelfAndOwnerChance.Type(), SubType = BCardEffect.TriggerOnSelfAndOwnerChance.SubType(),
            FirstData = 100, SecondData = 3063, AppliesToCaster = true
        };

        private async Task ThePetOfTheCasterHasASkillWithASelfAndOwnerCard()
        {
            await ThePetOfTheCasterOnlyHasABasicAttack();
            IAliveEntity attacker = _pet;
            _skillResolver.Setup(r => r.Resolve(attacker, It.IsAny<long>())).Returns(new SkillInfo(
                SkillVnum: 1880, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 1, TargetRange: 0, TargetType: 1,
                Element: 0, MpCost: 0, BCards: new[] { SelfAndOwnerCard }));
        }

        private bool IsTheCaster(IAliveEntity entity) =>
            entity is PlayerComponentBundle player && player.CharacterId == _caster.Character.CharacterId;

        private void TheSelfAndOwnerCardShouldGoOnTheCaster() =>
            _buffService.Verify(b => b.InflictCasterCardsAsync(
                It.Is<IAliveEntity>(e => IsTheCaster(e)),
                It.Is<IReadOnlyList<BCardDto>>(c => c.Count == 1 && c[0].SecondData == 3063)), Times.Once);

        [TestMethod]
        public async Task ATeleportSkillJumpsItsRadiusTheWayTheCasterFaces()
        {
            await new Spec("A teleport skill moves the caster its radius in the direction it faces")
                .Given(TheCasterStandsAt_Facing_, (short)0, (short)7, (byte)1)
                .And(TheSkillTeleportsWithinARadiusOf_, 5)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(TheCasterShouldStandAt_, (short)5, (short)7)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQuickForwardTeleportJumpsItsFieldsTheWayTheCasterFaces()
        {
            await new Spec("Type 83 subtype 3 moves the caster its fields in the direction it faces")
                .Given(TheCasterStandsAt_Facing_, (short)0, (short)7, (byte)1)
                .And(TheSkillTeleports_FieldsForward, 4)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(TheCasterShouldStandAt_, (short)4, (short)7)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADiagonalTeleportCountsEachCellAsTheDiagonalOfOne()
        {
            await new Spec("Facing a diagonal, a radius of 8 fields is 6 cells")
                .Given(TheCasterStandsAt_Facing_, (short)0, (short)7, (byte)5)
                .And(TheSkillTeleportsWithinARadiusOf_, 8)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(TheCasterShouldStandAt_, (short)6, (short)1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATeleportPassesOverAWall()
        {
            await new Spec("A teleport lands beyond a wall in its way")
                .Given(TheCasterStandsAt_Facing_, (short)0, (short)2, (byte)1)
                .And(TheSkillTeleportsWithinARadiusOf_, 4)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(TheCasterShouldStandAt_, (short)4, (short)2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATeleportStopsShortOfAWallOrTheMapEdge()
        {
            await new Spec("A teleport whose landing cells are walls or off the map lands on the farthest walkable one")
                .Given(TheCasterStandsAt_Facing_, (short)0, (short)2, (byte)1)
                .And(TheSkillTeleportsWithinARadiusOf_, 3)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(TheCasterShouldStandAt_, (short)0, (short)2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATeleportNeverLeavesTheMap()
        {
            await new Spec("A teleport towards the edge of the map stops at the edge")
                .Given(TheCasterStandsAt_Facing_, (short)2, (short)7, (byte)3)
                .And(TheSkillTeleportsWithinARadiusOf_, 8)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(TheCasterShouldStandAt_, (short)0, (short)7)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonsterTeleportingRandomlyLandsOnAWalkableCell()
        {
            await new Spec("A monster's random teleport skips the walls it rolls and lands on the first walkable cell")
                .Given(AMonsterAt_, (short)10, (short)12)
                .And(TheMonstersSkillTargets_WithHitType_, TargetHitType.SingleTargetHit, RandomTeleport)
                .And(TheMapRollsTheCells_, new short[] { 1, 2, 5, 7 })
                .WhenAsync(TheFirstMonsterCastsItOnTheCasterAsync)
                .Then(TheFirstMonsterShouldStandAt_, (short)5, (short)7)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonstersRandomTeleportIsShownBeforeItsSkill()
        {
            await new Spec("A monster's random teleport reaches the map before the skill's result, so the skill plays where it landed")
                .Given(AMonsterAt_, (short)10, (short)12)
                .And(TheMonstersSkillTargets_WithHitType_, TargetHitType.SingleTargetHit, RandomTeleport)
                .And(TheMapRollsTheCells_, new short[] { 5, 7 })
                .WhenAsync(TheFirstMonsterCastsItOnTheCasterAsync)
                .Then(TheTeleportShouldBeSentBeforeTheSkillResult)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonstersRandomTeleportDoesNotStrikeItsTarget()
        {
            await new Spec("A monster's skill that only teleports it lands on the monster itself and strikes nobody")
                .Given(AMonsterAt_, (short)10, (short)12)
                .And(TheMonstersSkillTargets_WithHitType_, TargetHitType.SingleTargetHit, RandomTeleport)
                .And(TheMapRollsTheCells_, new short[] { 5, 7 })
                .WhenAsync(TheFirstMonsterCastsItOnTheCasterAsync)
                .Then(TheCastShouldBeAccepted_, true)
                .And(NothingShouldBeHit)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonsterWithoutARandomTeleportStaysWhereItIs()
        {
            await new Spec("A monster's skill without a random teleport leaves it where it stands")
                .Given(AMonsterAt_, (short)10, (short)12)
                .And(TheMonstersSkillTargets_WithHitType_, TargetHitType.SingleTargetHit, Cards)
                .And(TheMapRollsTheCells_, new short[] { 5, 7 })
                .WhenAsync(TheFirstMonsterCastsItOnTheCasterAsync)
                .Then(TheFirstMonsterShouldStandAt_, (short)10, (short)12)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheFirstMassTeleportStoresTheCell()
        {
            await new Spec("The first cast of a saved-location teleport stores the caster's cell and leaves the caster there")
                .Given(TheCasterStandsAt_Facing_, (short)10, (short)10, (byte)0)
                .And(TheSkillTeleportsTheGroupToTheSavedLocation)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(TheCastShouldBeAccepted_, true)
                .And(TheCasterShouldStandAt_, (short)10, (short)10)
                .And(TheCasterShouldHaveAMarkAt_, (short)10, (short)10)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASecondMassTeleportWhileTheCardLastsReturnsToTheCell()
        {
            await new Spec("A cast while the marking card lasts takes the caster back to the stored cell and uses the card up")
                .Given(TheCasterStandsAt_Facing_, (short)10, (short)10, (byte)0)
                .And(TheSkillTeleportsTheGroupToTheSavedLocation)
                .AndAsync(TheCasterCastsItOn_, "caster")
                .And(TheCasterStandsAt_Facing_, (short)20, (short)18, (byte)0)
                .And(TheCasterCarriesTheMarkingCard)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(TheCasterShouldStandAt_, (short)10, (short)10)
                .And(TheCastersWayHomeShouldBe_, (short)10, (short)10)
                .And(TheCasterShouldHaveNoMark)
                .And(TheMarkingCardShouldBeRemoved)
                .And(TheMarkingCardShouldBeGivenOnlyOnce)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMassTeleportAfterTheCardEndedStoresTheNewCell()
        {
            await new Spec("Once the marking card has ended, the next cast stores the caster's new cell instead of returning")
                .Given(TheCasterStandsAt_Facing_, (short)10, (short)10, (byte)0)
                .And(TheSkillTeleportsTheGroupToTheSavedLocation)
                .AndAsync(TheCasterCastsItOn_, "caster")
                .And(TheCasterStandsAt_Facing_, (short)20, (short)18, (byte)0)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(TheCasterShouldStandAt_, (short)20, (short)18)
                .And(TheCasterShouldHaveAMarkAt_, (short)20, (short)18)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMassTeleportBringsTheGroupAndItsPetsAlong()
        {
            await new Spec("The return takes the party members around the caster to the stored cell, with the pets of both")
                .Given(TheAllyIsInTheCastersGroup)
                .And(TheCasterStandsAt_Facing_, (short)10, (short)10, (byte)0)
                .And(TheSkillTeleportsTheGroupToTheSavedLocation)
                .AndAsync(TheCasterCastsItOn_, "caster")
                .And(TheCasterStandsAt_Facing_, (short)14, (short)12, (byte)0)
                .AndAsync(TheCasterAndTheAllyHaveAPetOutAt_, (short)13)
                .And(TheCasterCarriesTheMarkingCard)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(Everyone_ShouldStandAt_, new[] { "caster", "ally", "caster's pet", "ally's pet" }, (short)10, (short)10)
                .And(EachPetShouldBeTakenAwayAndShownAgain)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMassTeleportLeavesAGroupMemberOutOfRange()
        {
            await new Spec("A party member further from the caster than the skill reaches stays where they are, and so does their pet")
                .Given(TheAllyIsInTheCastersGroup)
                .And(TheCasterStandsAt_Facing_, (short)10, (short)10, (byte)0)
                .And(TheSkillTeleportsTheGroupToTheSavedLocation)
                .AndAsync(TheCasterCastsItOn_, "caster")
                .And(TheCasterStandsAt_Facing_, (short)20, (short)10, (byte)0)
                .AndAsync(TheCasterAndTheAllyHaveAPetOutAt_, (short)13)
                .And(TheCasterCarriesTheMarkingCard)
                .WhenAsync(TheCasterCastsItOn_, "caster")
                .Then(Everyone_ShouldStandAt_, new[] { "caster", "caster's pet" }, (short)10, (short)10)
                .And(Everyone_ShouldStandAt_, new[] { "ally" }, (short)12, (short)10)
                .And(Everyone_ShouldStandAt_, new[] { "ally's pet" }, (short)13, (short)10)
                .ExecuteAsync();
        }

        private void TheAllyIsInTheCastersGroup()
        {
            var group = new GameObject.Services.GroupService.Group(GroupType.Group, World.SessionGroupFactory);
            group.JoinGroup(_caster.Character);
            group.JoinGroup(_ally.Character);
            _caster.Character.Group = group;
            _ally.Character.Group = group;
        }

        private void Everyone_ShouldStandAt_(string[] who, short x, short y)
        {
            foreach (var name in who)
            {
                var at = PositionOf(name);
                Assert.AreEqual((x, y), (at.PositionX, at.PositionY), name);
            }
        }

        private IAliveEntity PositionOf(string who) => who switch
        {
            "caster" => _caster.Character,
            "ally" => _ally.Character,
            _ => new[] { _caster, _ally }.SelectMany(s => s.Character.Mates.Values)
                .Single(m => m.MateTransportId == _pets[who]).Entity.NotNull(),
        };

        private void EachPetShouldBeTakenAwayAndShownAgain()
        {
            foreach (var pet in _pets.Values)
            {
                var shown = _map.LastPackets.Where(p => p is OutPacket { VisualType: VisualType.Npc } o && o.VisualId == pet
                    || p is InPacket { VisualType: VisualType.Npc } i && i.VisualId == pet).ToList();
                Assert.IsInstanceOfType<OutPacket>(shown[0]);
                var back = (InPacket)shown[1];
                Assert.AreEqual(((short)10, (short)10), (back.PositionX, back.PositionY));
            }
        }

        private const short MarkingCard = 620;

        private void TheCastersWayHomeShouldBe_(short x, short y) =>
            Assert.AreEqual((x, y), (_caster.Character.MapX, _caster.Character.MapY));

        private void TheSkillTeleportsTheGroupToTheSavedLocation()
        {
            IAliveEntity caster = _caster.Character;
            _skillResolver.Setup(r => r.Resolve(caster, 1L)).Returns(new SkillInfo(
                SkillVnum: 1330, CastId: 1, Cooldown: 10, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                Type: 0, HitType: TargetHitType.SingleAoeTargetHit, Range: 0, TargetRange: 5, TargetType: 1,
                Element: 0, MpCost: 0, BCards: new[]
                {
                    new BCardDto
                    {
                        Type = BCardEffect.BuffChanceCausing.Type(), SubType = BCardEffect.BuffChanceCausing.SubType(),
                        FirstData = 100, SecondData = MarkingCard, AppliesToCaster = true,
                    },
                    new BCardDto
                    {
                        Type = BCardEffect.MeteoriteTeleportTeleportYouAndGroupToSavedLocation.Type(),
                        SubType = BCardEffect.MeteoriteTeleportTeleportYouAndGroupToSavedLocation.SubType(),
                    },
                }));
        }

        private void TheCasterCarriesTheMarkingCard() =>
            _buffService.Setup(b => b.HasBuff(It.IsAny<IAliveEntity>(), MarkingCard)).Returns(true);

        private void TheCasterShouldHaveAMarkAt_(short x, short y)
        {
            Assert.IsTrue(_caster.Character.HasTeleportMark);
            Assert.AreEqual(x, _caster.Character.TeleportMarkX);
            Assert.AreEqual(y, _caster.Character.TeleportMarkY);
        }

        private void TheCasterShouldHaveNoMark() => Assert.IsFalse(_caster.Character.HasTeleportMark);

        private void TheMarkingCardShouldBeRemoved() =>
            _buffService.Verify(b => b.RemoveAsync(It.IsAny<IAliveEntity>(), MarkingCard), Times.Once);

        private void TheMarkingCardShouldBeGivenOnlyOnce() => Assert.AreEqual(1, _buffService.Invocations
            .Where(i => i.Method.Name == nameof(IBuffService.InflictCasterCardsAsync))
            .Count(i => i.Arguments[1] is IReadOnlyList<BCardDto> cards && cards.Any(card => card.SecondData == MarkingCard)));

        private static readonly IReadOnlyList<BCardDto> RandomTeleport = new[]
        {
            new BCardDto
            {
                Type = BCardEffect.SpecialBehaviourTeleportRandom.Type(),
                SubType = BCardEffect.SpecialBehaviourTeleportRandom.SubType(),
            },
        };

        private void TheMapRollsTheCells_(short[] coordinates)
        {
            var rolls = new Queue<short>(coordinates);
            _random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns(() => rolls.Count > 0 ? rolls.Dequeue() : 1);
        }

        private void TheTeleportShouldBeSentBeforeTheSkillResult()
        {
            var packets = _map.LastPackets.ToList();
            var teleport = packets.FindIndex(p => p is TpPacket);
            var result = packets.FindIndex(p => p is SuPacket);
            Assert.IsTrue(teleport >= 0 && result >= 0 && teleport < result);
        }

        private void TheFirstMonsterShouldStandAt_(short x, short y)
        {
            Assert.AreEqual(x, _monsters[0].PositionX);
            Assert.AreEqual(y, _monsters[0].PositionY);
        }

        private void TheCasterStandsAt_Facing_(short x, short y, byte direction)
        {
            _caster.Character.PositionX = x;
            _caster.Character.PositionY = y;
            _caster.Character.Direction = direction;
        }

        private void TheSkillTeleportsWithinARadiusOf_(int radius)
        {
            IAliveEntity caster = _caster.Character;
            _skillResolver.Setup(r => r.Resolve(caster, 1L)).Returns(new SkillInfo(
                SkillVnum: 277, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0, TargetType: 1,
                Element: 0, MpCost: 0, BCards: new[]
                {
                    new BCardDto
                    {
                        Type = BCardEffect.SpecialEffects2TeleportInRadius.Type(),
                        SubType = BCardEffect.SpecialEffects2TeleportInRadius.SubType(),
                        FirstData = radius,
                    },
                }));
        }

        private void TheSkillTeleports_FieldsForward(int fields)
        {
            IAliveEntity caster = _caster.Character;
            _skillResolver.Setup(r => r.Resolve(caster, 1L)).Returns(new SkillInfo(
                SkillVnum: 1194, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0, TargetType: 1,
                Element: 0, MpCost: 0, BCards: new[]
                {
                    new BCardDto
                    {
                        Type = BCardEffect.MeteoriteTeleportTeleportForward.Type(),
                        SubType = BCardEffect.MeteoriteTeleportTeleportForward.SubType(),
                        FirstData = fields,
                    },
                }));
        }

        private void TheCasterShouldStandAt_(short x, short y)
        {
            Assert.AreEqual(x, _caster.Character.PositionX);
            Assert.AreEqual(y, _caster.Character.PositionY);
        }

        private void TheSkillTargets_WithHitType_(byte targetType, TargetHitType hitType)
        {
            IAliveEntity caster = _caster.Character;
            _skillResolver.Setup(r => r.Resolve(caster, 1L)).Returns(new SkillInfo(
                SkillVnum: 207, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                Type: 0, HitType: hitType, Range: 0, TargetRange: 4, TargetType: targetType,
                Element: 0, MpCost: 0, BCards: Cards));
        }

        private void ASelfSkillWithAnimation_ThatHoldsItsPose_(short animation, bool holdsPose)
        {
            IAliveEntity caster = _caster.Character;
            _skillResolver.Setup(r => r.Resolve(caster, 1L)).Returns(new SkillInfo(
                SkillVnum: 896, CastId: 1, Cooldown: 0, AttackAnimation: animation, CastEffect: 0, Effect: 0,
                Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0, TargetType: 1,
                Element: 0, MpCost: 0, BCards: Cards, Kind: SkillKind.Support, HoldsPose: holdsPose));
        }

        private void TheMapShouldBeToldToHoldAnimation_(uint? animation)
        {
            var pose = _map.LastPackets.OfType<GuriPacket>().SingleOrDefault(p => p.Type == GuriPacketType.CharacterAnimation);
            if (animation == null)
            {
                Assert.IsNull(pose);
                return;
            }

            PacketAssert.AreEqual(new GuriPacket
            {
                Type = GuriPacketType.CharacterAnimation, Argument = (uint)VisualType.Player, EntityId = _caster.Character.VisualId,
                Value = animation, SecondValue = 1,
            }, pose);
        }

        private void TheTargetedSupportSkill()
        {
            IAliveEntity caster = _caster.Character;
            _skillResolver.Setup(r => r.Resolve(caster, 1L)).Returns(new SkillInfo(
                SkillVnum: 867, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                Type: 2, HitType: TargetHitType.SingleTargetHit, Range: 10, TargetRange: 0, TargetType: 0,
                Element: 0, MpCost: 0, BCards: Cards, Kind: SkillKind.Support));
        }

        private void TheSkillAroundTheCasterCarriesAnAmbushOf_(int damage)
        {
            IAliveEntity caster = _caster.Character;
            _skillResolver.Setup(r => r.Resolve(caster, 1L)).Returns(new SkillInfo(
                SkillVnum: 207, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                Type: 0, HitType: TargetHitType.SingleTargetHitCombo, Range: 0, TargetRange: 4, TargetType: 1,
                Element: 0, MpCost: 0, BCards: new[]
                {
                    new BCardDto
                    {
                        Type = BCardEffect.LightAndShadowAdditionalDamageWhenHidden.Type(),
                        SubType = BCardEffect.LightAndShadowAdditionalDamageWhenHidden.SubType(),
                        FirstData = (short)damage,
                    },
                }));
        }

        private void TheCasterIsHidden()
        {
            IAliveEntity caster = _caster.Character;
            _buffService.Setup(b => b.HasEffect(caster, BCardEffect.SpecialActionsHide)).Returns(true);
        }

        private void EveryBlowShouldCarryAnAmbushOf_(int damage)
        {
            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Skill.AmbushDamage == damage)), Times.Exactly(2));
            _hitQueue.Verify(q => q.EnqueueAsync(It.Is<HitRequest>(h => h.Skill.AmbushDamage != damage)), Times.Never);
        }

        private void TheCasterShouldBeRevealed()
        {
            IAliveEntity caster = _caster.Character;
            _buffService.Verify(b => b.RemoveEffectAsync(caster, BCardEffect.SpecialActionsHide), Times.Once);
        }

        private void TheAllyWalksAway()
        {
            _ally.Character.PositionX = 30;
        }

        private void TwoMonstersStandAroundTheCaster()
        {
            var monsters = new List<IAliveEntity>
            {
                World.SpawnMonster(map: _map),
                World.SpawnMonster(map: _map),
            };
            IAliveEntity caster = _caster.Character;
            _targetResolver.Setup(r => r.ResolveArea(caster, _map, 10, 10, It.IsAny<SkillInfo>())).Returns(monsters);
        }

        private async Task TheCasterCastsItOn_(string who)
        {
            IAliveEntity target = who switch
            {
                "caster" => _caster.Character,
                "ally" => _ally.Character,
                _ => World.SpawnMonster(map: _map),
            };
            _accepted = await _service.Hit(_caster.Character, target, new HitArguments { SkillId = 1 });
        }

        private void TheCastShouldBeAccepted_(bool accepted) => Assert.AreEqual(accepted, _accepted);

        private void TheCardsShouldReach_(string[] who)
        {
            var expected = who.Select(VisualIdOf).ToList();
            var reached = _buffService.Invocations
                .Where(i => i.Method.Name == nameof(IBuffService.InflictCardsAsync))
                .Select(i => i.Arguments[0] is IAliveEntity entity ? entity.VisualId : -1)
                .ToList();
            CollectionAssert.AreEquivalent(expected, reached);
        }

        private void TheSkillsBarsShouldChangeFor_(string[] who)
        {
            var reached = _buffService.Invocations
                .Where(i => i.Method.Name == nameof(IBuffService.ChangeBarsBySkillAsync) && i.Arguments[3] is false)
                .Select(i => i.Arguments[0] is IAliveEntity entity ? entity.VisualId : -1)
                .ToList();
            CollectionAssert.AreEquivalent(who.Select(VisualIdOf).ToList(), reached);
        }

        private void NothingShouldBeHit() => Assert.AreEqual(0, _hitEntities.Count);

        private void _HitsShouldBeSent(int count) => Assert.AreEqual(count, _hitEntities.Count);
    }
}
