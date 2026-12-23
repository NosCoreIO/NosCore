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
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // Bomber carries type 48 subtype 1: the first cast plants a bomb, the second sets it off.
    [TestClass]
    public class PlantedBombTests
    {
        private const short Bomb = 945;
        private const short Bomber = 915;
        private const short BomberCastEffect = 3608;
        private const short Blast = 515;
        private const int FuseEffect = 4628;

        private static readonly SkillInfo BomberSkill = new(Bomber, CastId: 4, Cooldown: 5, AttackAnimation: 0,
            BomberCastEffect, Effect: -1, Type: 1, TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0,
            SkillReach.SelfSkill, Element: 0, MpCost: 0,
            [new BCardDto { Type = BCardType.CardType.SecondSpCard, SubType = 11, FirstData = 1, SecondData = Bomb }]);

        private TestWorld World;
        private ClientSession _session;
        private MapInstance _map;
        private Mock<IBattleService> _battle;
        private ISummonService _summons;
        private BombBlast? _blast;

        private PlayerComponentBundle Player => _session.Character;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _map = Player.MapInstance;

            World.Inject(new List<NpcMonsterDto>
            {
                new() { NpcMonsterVNum = Bomb, MaxHp = 200, Level = 1, NoticeRange = 12, BasicRange = 100, DisappearAfterHitting = true, DisappearAfterSeconds = true },
            });
            World.UseReal<INpcMonsterCatalog, NpcMonsterCatalog>();
            World.Inject(new List<NpcMonsterSkillDto> { new() { NpcMonsterSkillId = 1, NpcMonsterVNum = Bomb, SkillVNum = Blast } });
            World.UseReal<INpcCombatCatalog, NpcCombatCatalog>();
            World.Inject(new List<SkillDto> { new() { SkillVNum = Blast, CastAnimation = -1, CastEffect = -1, TargetRange = 7 } });
            World.UseReal<ISkillCatalog, SkillCatalog>();
            World.UseReal<ISummonService, SummonService>();
            _summons = World.Create<ISummonService>();
            _battle = new Mock<IBattleService>();
        }

        [TestMethod]
        public async Task TheFirstCastPlantsOneBomb()
        {
            await new Spec("Casting Bomber without a bomb plants one beside the player, on its side")
                .WhenAsync(ThePlayerLightsTheirBomb)
                .Then(NothingShouldBlowUp)
                .WhenAsync(ThePlayerPlantsABomb)
                .Then(OneBombShouldStandBesideThePlayer)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheBombWaitsForItsPlayer()
        {
            await new Spec("A planted bomb does not strike by itself, even once hit")
                .GivenAsync(ThePlayerPlantsABomb)
                .AndAsync(AMonsterHitsTheBomb)
                .WhenAsync(TheBombTakesItsTurn)
                .Then(TheBombShouldNotHaveStruck)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSecondCastSetsTheBombOff()
        {
            await new Spec("Casting Bomber again shows the fuse and strikes with the bomb's own skill")
                .GivenAsync(ThePlayerPlantsABomb)
                .WhenAsync(ThePlayerLightsTheirBomb)
                .Then(TheBombShouldBlowUp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABombIsSetOffOnlyByItsOwnPlayer()
        {
            await new Spec("Another player's bomb is left alone")
                .GivenAsync(ThePlayerPlantsABomb)
                .WhenAsync(AnotherPlayerCastsBomber)
                .Then(NothingShouldBlowUp)
                .ExecuteAsync();
        }

        private Task ThePlayerPlantsABomb() => _summons.PlantBombAsync(Player, BomberSkill.BCards);

        private async Task ThePlayerLightsTheirBomb()
        {
            _map.LastPackets.Clear();
            _blast = await _summons.LightBombAsync(Player, BomberSkill);
        }

        private async Task AnotherPlayerCastsBomber()
        {
            var other = await World.CreateSessionAsync();
            _blast = await _summons.LightBombAsync(other.Character, BomberSkill);
        }

        private Task AMonsterHitsTheBomb()
        {
            var enemy = _map.SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 2, MaxHp = 1000 }, PlantedBomb().PositionX, PlantedBomb().PositionY, false);
            World.UseReal<IAggroService, AggroService>();
            World.Create<IAggroService>().AddThreat(PlantedBomb(), enemy, 10);
            return Task.CompletedTask;
        }

        private Task TheBombTakesItsTurn()
        {
            World.Inject(_battle.Object);
            World.UseReal<IBuffService, BuffService>()
                .UseReal<GameObject.Services.PathfindingService.IPathfindingService, GameObject.Services.PathfindingService.PathfindingService>();
            World.Inject(new Mock<IMonsterChatterService>().Object);
            return World.Create<MonsterAi>().TickAsync(PlantedBomb());
        }

        private MonsterComponentBundle PlantedBomb() => _map.EnumerateMonsters().Single(m => m.VNum == Bomb);

        private void OneBombShouldStandBesideThePlayer()
        {
            var bomb = PlantedBomb();
            Assert.IsTrue(Math.Abs(bomb.PositionX - Player.PositionX) <= 1 && Math.Abs(bomb.PositionY - Player.PositionY) <= 1);
            Assert.IsTrue(bomb.FightsForPlayers() && bomb.CreditedHandle() == Player.Entity);
        }

        private void NothingShouldBlowUp() => Assert.IsNull(_blast);

        private void TheBombShouldNotHaveStruck()
        {
            _battle.Verify(b => b.StrikeAroundItselfAsync(It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()), Times.Never);
            _battle.Verify(b => b.Hit(It.IsAny<IAliveEntity>(), It.IsAny<IAliveEntity>(), It.IsAny<HitArguments>()), Times.Never);
        }

        private void TheBombShouldBlowUp()
        {
            Assert.AreEqual(PlantedBomb().VisualId, _blast?.Bomb.VisualId);
            Assert.AreEqual(Blast, _blast?.Strike.SkillVNum);
            CollectionAssert.AreEqual(new[] { (int)BomberCastEffect, FuseEffect },
                _map.LastPackets.OfType<EffectPacket>().Select(e => e.Id).ToList());
            var strike = _map.LastPackets.OfType<CtPacket>().Single();
            Assert.AreEqual(PlantedBomb().VisualId, strike.VisualId);
            Assert.AreEqual(Blast, strike.SkillId);
        }
    }
}
