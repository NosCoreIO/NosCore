//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MateService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class TargetResolverTests
    {
        private TestWorld World;
        private ClientSession _caster;
        private ClientSession _bystander;
        private MapInstance _map;
        private TargetResolver _resolver;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _caster = await World.CreateSessionAsync();
            _bystander = await World.CreateSessionAsync();
            _map = World.GetBaseMap(0);
            _caster.Character.MapInstance = _map;
            _bystander.Character.MapInstance = _map;
            _caster.Character.PositionX = 0;
            _caster.Character.PositionY = 0;
            _bystander.Character.PositionX = 5;
            _bystander.Character.PositionY = 5;
            _resolver = new TargetResolver(World.SessionRegistry);
        }

        private static SkillInfo AreaSkill() => new(
            SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
            Type: 0, HitType: TargetHitType.AoeTargetHit, Range: 0, TargetRange: 3, TargetType: 0,
            Element: 0, MpCost: 0, BCards: Array.Empty<BCardDto>());

        private IReadOnlyList<MonsterComponentBundle> SpawnMonsters(params (short X, short Y)[] cells)
        {
            var template = new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 100, MaxMp = 50, Level = 5 };
            _map.LoadMonsters(
                cells.Select((cell, i) => new MapMonsterDto { MapMonsterId = 200 + i, MapId = 0, MapX = cell.X, MapY = cell.Y, VNum = 1 }).ToList(),
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(new List<NpcMonsterDto> { template }));
            return _map.EnumerateMonsters().OrderBy(m => m.VisualId).ToList();
        }

        [TestMethod]
        public void APlayersAreaSkillHitsTheMonstersAroundTheTarget()
        {
            var monsters = SpawnMonsters((5, 5), (5, 4), (0, 5));

            var targets = _resolver.Resolve(_caster.Character, monsters[0], AreaSkill());

            CollectionAssert.AreEquivalent(
                new[] { monsters[0].VisualId, monsters[1].VisualId },
                targets.Where(t => t.VisualType == VisualType.Monster).Select(t => t.VisualId).ToArray());
        }

        [TestMethod]
        [DataRow(1, 1, 1, 0, true)]
        [DataRow(2, 2, 1, 0, true)]
        [DataRow(2, 2, 2, 0, false)]
        [DataRow(3, 3, 2, 0, true)]
        [DataRow(3, 3, 3, 0, false)]
        [DataRow(4, 4, 3, 0, true)]
        [DataRow(4, 4, 4, 0, false)]
        [DataRow(5, 5, 2, 0, true)]
        [DataRow(5, 5, 3, 0, false)]
        [DataRow(5, 4, 4, 0, false)]
        [DataRow(1, 2, 1, 0, false)]
        [DataRow(1, 2, 1, 1, true)]
        [DataRow(1, 2, 2, 1, false)]
        [DataRow(0, 1, 0, 0, false)]
        [DataRow(0, 1, 1, 1, true)]
        public void AnAreaIsASquareWithCutCornersThatWidensWithTheMonstersSize(int area, int dx, int dy, int size, bool struck)
        {
            var monster = _map.SummonMonster(new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 100, Level = 5, CellSize = (byte)size },
                (short)(1 + dx), (short)(1 + dy), true);

            var targets = _resolver.ResolveArea(_caster.Character, _map, 1, 1, AreaSkill() with { TargetRange = (short)area });

            Assert.AreEqual(struck, targets.Any(t => t.VisualType == VisualType.Monster && t.VisualId == monster.VisualId));
        }

        [TestMethod]
        public void AMonstersAlliesAreTheMonstersAroundIt()
        {
            var monsters = SpawnMonsters((5, 5), (5, 7), (5, 15));

            var allies = _resolver.ResolveAlliesAround(monsters[0], _map, 5);

            CollectionAssert.AreEquivalent(new[] { monsters[1].VisualId },
                allies.Where(a => a.VisualType == VisualType.Monster).Select(a => a.VisualId).ToArray());
            Assert.IsFalse(allies.Any(a => a.VisualType == VisualType.Player));
        }

        [TestMethod]
        public void APlayersAlliesAreTheOtherPlayersAroundIt()
        {
            SpawnMonsters((1, 1));

            var allies = _resolver.ResolveAlliesAround(_caster.Character, _map, 7);

            CollectionAssert.AreEquivalent(new[] { _bystander.Character.VisualId },
                allies.Select(a => a.VisualId).ToArray());
        }

        [TestMethod]
        public void APlayersSummonHasThePlayersFriendsForAllies()
        {
            var summon = SummonedByTheCaster();

            var allies = _resolver.ResolveAlliesAround(summon, _map, 10);

            CollectionAssert.Contains(allies.Select(a => a.VisualId).ToArray(), _bystander.Character.VisualId);
        }

        [TestMethod]
        public void APlayersSummonLeavesThePlayersEnemiesOutOfItsAllies()
        {
            _map.IsPvp = true;
            var summon = SummonedByTheCaster();

            var allies = _resolver.ResolveAlliesAround(summon, _map, 10);

            Assert.IsFalse(allies.Any(a => a.VisualType == VisualType.Player && a.VisualId == _bystander.Character.VisualId));
            CollectionAssert.Contains(allies.Select(a => a.VisualId).ToArray(), _caster.Character.VisualId);
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void APlayersSummonStrikesThePlayersItsOwnerFights(bool pvp)
        {
            _map.IsPvp = pvp;
            var summon = SummonedByTheCaster();

            var struck = _resolver.ResolveAround(summon, _map, 10);

            CollectionAssert.AreEqual(pvp ? new[] { _bystander.Character.VisualId } : [],
                struck.Where(e => e.VisualType == VisualType.Player).Select(e => e.VisualId).ToArray());
            Assert.IsFalse(Hostility.CanAttack(summon, _caster.Character));
            Assert.IsTrue(Hostility.IsPvp(summon, _bystander.Character));
        }

        [TestMethod]
        public async Task APetsAlliesLeaveItsOwnersEnemiesOut()
        {
            _map.IsPvp = true;
            var pet = await PetOfAsync(_caster, 1, 1);

            var allies = _resolver.ResolveAlliesAround(pet, _map, 10);

            CollectionAssert.AreEquivalent(new[] { _caster.Character.VisualId }, allies.Select(a => a.VisualId).ToArray());
        }

        [TestMethod]
        public async Task APetsGroupSkillLeavesItsOwnersEnemiesAndTheirMatesOut()
        {
            _map.IsPvp = true;
            var pet = await PetOfAsync(_caster, 1, 1);
            await PetOfAsync(_bystander, 2, 2);

            var helped = _resolver.ResolveSupported(pet, pet, _map, GroupSkill());

            CollectionAssert.AreEqual(
                new[] { (VisualType.Npc, pet.VisualId), (VisualType.Player, _caster.Character.VisualId) },
                helped.Select(e => (e.VisualType, e.VisualId)).ToArray());
        }

        [TestMethod]
        public async Task APetMayNotSupportItsOwnersEnemy()
        {
            var pet = await PetOfAsync(_caster, 1, 1);
            Assert.IsTrue(_resolver.CanSupport(pet, _bystander.Character));

            _map.IsPvp = true;

            Assert.IsFalse(_resolver.CanSupport(pet, _bystander.Character));
        }

        [TestMethod]
        public void AnEnemyStaysOneWhileTheHelperCannotFight()
        {
            _map.IsPvp = true;
            _caster.Character.NoAttack = true;

            Assert.IsFalse(_resolver.CanSupport(_caster.Character, _bystander.Character));
            Assert.AreEqual(1, _resolver.ResolveSupported(_caster.Character, _caster.Character, _map, GroupSkill()).Count);
        }

        [TestMethod]
        public void APlayersGroupSkillReachesTheNpcsThatFightOrWalkAbout()
        {
            var person = new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 100, Level = 1 };
            _map.SummonNpc(person, 1, 1);
            var walker = _map.SummonNpc(person, 1, 2, isMoving: true);
            var soldier = _map.SummonNpc(person, 1, 3);
            soldier.IsHostile = true;
            var escort = _map.SummonNpc(person, 1, 4);
            escort.IsEscort = true;

            var helped = _resolver.ResolveSupported(_caster.Character, _caster.Character, _map, GroupSkill());

            CollectionAssert.AreEquivalent(new[] { walker.VisualId, soldier.VisualId, escort.VisualId },
                helped.OfType<NpcComponentBundle>().Select(n => n.VisualId).ToArray());
        }

        [TestMethod]
        public void MonstersOfDifferentFactionsDoNotShareTheirCards()
        {
            var monsters = SpawnMonsters((5, 5), (5, 6), (5, 7)).ToArray();
            monsters[0].Faction = FactionType.Angel;
            monsters[1].Faction = FactionType.Angel;
            monsters[2].Faction = FactionType.Demon;

            var allies = _resolver.ResolveAlliesAround(monsters[0], _map, 3);

            Assert.IsTrue(allies.Any(a => a.VisualId == monsters[1].VisualId));
            Assert.IsFalse(allies.Any(a => a.VisualId == monsters[2].VisualId));
        }

        private static SkillInfo GroupSkill() =>
            AreaSkill() with { TargetType = SkillReach.SelfSkill, HitType = TargetHitType.SingleAoeTargetHit, TargetRange = 10 };

        private async Task<MateComponentBundle> PetOfAsync(ClientSession owner, short x, short y)
        {
            var pet = TestMates.Pet(owner.Character.CharacterId);
            owner.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(owner.Character, _map, x, y, World.Create<PartnerSkillCatalog>());
            return pet.Entity.NotNull();
        }

        private MonsterComponentBundle SummonedByTheCaster()
        {
            var summon = SpawnMonsters((1, 1))[0];
            summon.World.AddComponent(summon.Entity, new SummonerComponent(_caster.Character.Entity, true, null));
            return summon;
        }

        [TestMethod]
        public void CellsAroundTheCasterReachTowardsTheTarget()
        {
            var monsters = SpawnMonsters((0, 5), (0, 1), (0, 6));

            var targets = _resolver.Resolve(_caster.Character, monsters[0],
                AreaSkill() with { CellPattern = "0,-1" });

            CollectionAssert.AreEquivalent(
                new[] { monsters[0].VisualId, monsters[1].VisualId },
                targets.Select(t => t.VisualId).ToArray());
        }

        [TestMethod]
        public void CellsAroundTheTargetReachAwayFromTheCaster()
        {
            var monsters = SpawnMonsters((0, 5), (0, 1), (0, 6));

            var targets = _resolver.Resolve(_caster.Character, monsters[0],
                AreaSkill() with { CellPattern = "0,-1", CellsAroundTarget = true });

            CollectionAssert.AreEquivalent(
                new[] { monsters[0].VisualId, monsters[2].VisualId },
                targets.Select(t => t.VisualId).ToArray());
        }

        [TestMethod]
        public void APlayersAreaSkillNeverHitsAnotherPlayerStandingInTheArea()
        {
            var monsters = SpawnMonsters((5, 5));

            var targets = _resolver.Resolve(_caster.Character, monsters[0], AreaSkill());

            Assert.IsFalse(targets.Any(t => t.VisualType == VisualType.Player));
        }

        [TestMethod]
        public void AMonstersAreaSkillHitsEveryPlayerInTheArea()
        {
            var monsters = SpawnMonsters((5, 5));

            var targets = _resolver.Resolve(monsters[0], _bystander.Character, AreaSkill());

            CollectionAssert.AreEquivalent(
                new[] { _bystander.Character.VisualId },
                targets.Where(t => t.VisualType == VisualType.Player).Select(t => t.VisualId).ToArray());
        }

        [TestMethod]
        public async Task AMonstersAreaSkillHitsThePetsAndPartnersInTheArea()
        {
            var monsters = SpawnMonsters((5, 5));
            var pet = TestMates.Pet(_bystander.Character.CharacterId);
            _bystander.Character.Mates[pet.MateTransportId] = pet;
            await pet.SpawnAsync(_bystander.Character, _map, 6, 6, World.Create<PartnerSkillCatalog>());

            var targets = _resolver.Resolve(monsters[0], _bystander.Character, AreaSkill());

            Assert.IsTrue(targets.Any(t => t is MateComponentBundle));
        }

        [TestMethod]
        public void AMonstersAreaSkillHitsTheNpcsInTheArea()
        {
            var monsters = SpawnMonsters((5, 5));
            _map.LoadNpcs(new List<MapNpcDto> { new() { MapNpcId = 300, MapId = 0, VNum = 2, MapX = 4, MapY = 4 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(
                    new List<NpcMonsterDto> { new() { NpcMonsterVNum = 2, MaxHp = 100, Level = 5 } }));

            var targets = _resolver.Resolve(monsters[0], _bystander.Character, AreaSkill());

            Assert.IsTrue(targets.Any(t => t.VisualType == VisualType.Npc && t.VisualId == 300));
        }

        [TestMethod]
        public void AMonstersAreaSkillSparesTheStatuesAndTreesInTheArea()
        {
            var monsters = SpawnMonsters((5, 5));
            _map.LoadNpcs(new List<MapNpcDto> { new() { MapNpcId = 300, MapId = 0, VNum = 2, MapX = 4, MapY = 4 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(
                    new List<NpcMonsterDto> { new() { NpcMonsterVNum = 2, MaxHp = 7, Race = (byte)MonsterRace.Object } }));

            var targets = _resolver.Resolve(monsters[0], _bystander.Character, AreaSkill());

            Assert.IsFalse(targets.Any(t => t.VisualType == VisualType.Npc));
        }

        [TestMethod]
        public void APlayersAreaSkillNeverHitsAnNpc()
        {
            var monsters = SpawnMonsters((5, 5));
            _map.LoadNpcs(new List<MapNpcDto> { new() { MapNpcId = 300, MapId = 0, VNum = 2, MapX = 5, MapY = 6 } },
                new NosCore.GameObject.Services.BattleService.NpcMonsterCatalog(
                    new List<NpcMonsterDto> { new() { NpcMonsterVNum = 2, MaxHp = 100, Level = 5 } }));

            var targets = _resolver.Resolve(_caster.Character, monsters[0], AreaSkill());

            Assert.IsFalse(targets.Any(t => t.VisualType == VisualType.Npc));
        }

        [TestMethod]
        public void AMonstersAreaSkillSparesItselfAndTheMonstersAroundIt()
        {
            var monsters = SpawnMonsters((5, 5), (5, 6), (6, 5));
            var aroundCaster = AreaSkill() with { TargetType = 1 };

            var targets = _resolver.Resolve(monsters[0], _bystander.Character, aroundCaster);

            CollectionAssert.AreEquivalent(
                new[] { (VisualType.Player, _bystander.Character.VisualId) },
                targets.Select(t => (t.VisualType, t.VisualId)).ToArray());
        }

        [TestMethod]
        public void ACasterCentredAreaSkillHitsAroundTheCasterNotTheTarget()
        {
            var monsters = SpawnMonsters((2, 2), (2, 1), (5, 5), (5, 4));
            var aroundCaster = AreaSkill() with { TargetType = 1 };

            var targets = _resolver.Resolve(_caster.Character, monsters[0], aroundCaster);

            CollectionAssert.AreEquivalent(
                new[] { monsters[0].VisualId, monsters[1].VisualId },
                targets.Where(t => t.VisualType == VisualType.Monster).Select(t => t.VisualId).ToArray());
        }

        [TestMethod]
        public void ASingleTargetSkillOnlyHitsItsTarget()
        {
            var monsters = SpawnMonsters((5, 5), (5, 4));
            var single = AreaSkill() with { HitType = TargetHitType.SingleTargetHit };

            var targets = _resolver.Resolve(_caster.Character, monsters[0], single);

            Assert.AreEqual(1, targets.Count);
        }

        [TestMethod]
        public void FalconsAstutenessPicksOnlyTheWeakestEnemyInItsArea()
        {
            var monsters = SpawnMonsters((5, 5), (5, 4), (4, 5));
            var weakest = monsters[1];
            weakest.Hp = 10;
            var skill = AreaSkill() with
            {
                BCards = new[] { new BCardDto { Type = NosCore.Data.Enumerations.Buff.BCardType.CardType.FalconSkill, SubType = 51 } }
            };

            var targets = _resolver.ResolveArea(_caster.Character, _map, 5, 5, skill);

            Assert.AreEqual(1, targets.Count);
            Assert.AreEqual(weakest.VisualId, targets[0].VisualId);
        }

        [TestMethod]
        public void AnAreaSkillWithoutItHitsEveryEnemyInItsArea()
        {
            SpawnMonsters((5, 5), (5, 4), (4, 5));

            var targets = _resolver.ResolveArea(_caster.Character, _map, 5, 5, AreaSkill());

            Assert.AreEqual(3, targets.Count(t => t.VisualType == VisualType.Monster));
        }
    }
}
