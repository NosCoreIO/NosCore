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
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.EquipmentService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.SpeedCalculationService;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // monster.dat: a turtle (206) below 30% HP hides in its shell (look 462) while an enemy is within 3 cells.
    [TestClass]
    public class TurtleShellTests
    {
        private const short TurtleVnum = 206;
        private const short Shell = 462;

        private TestWorld World;
        private ClientSession _session;
        private MapInstance _map;
        private MonsterModeService _service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _map = _session.Character.MapInstance;
            _map.LoadMonsters(
                new List<MapMonsterDto> { new() { MapMonsterId = 200, MapId = _map.Map.MapId, MapX = 1, MapY = 1, VNum = TurtleVnum } },
                new NpcMonsterCatalog(new List<NpcMonsterDto>
                {
                    new() { NpcMonsterVNum = TurtleVnum, MaxHp = 1000, Level = 58, Speed = 4, HpThreshold = 30, RangeThreshold = 3, CModeVNum = Shell },
                }));
            World.Freeze<Mock<INpcCombatCatalog>>().Setup(c => c.GetModeBCards(TurtleVnum)).Returns(new[]
            {
                ModeCard(BCardEffect.MoveMovementImpossible, 1),
                ModeCard(BCardEffect.SpecialAttackNoAttack, 1),
                ModeCard(BCardEffect.DamageDamageDecreased, 85),
            });
            World.Freeze<Mock<INpcCombatCatalog>>().Setup(c => c.GetNpcBCards(TurtleVnum)).Returns([]);
            World.Freeze<Mock<IBuffService>>().Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns([]);
            World.Inject<ISpeedCalculationService>(World.Create<GameObject.Services.SpeedCalculationService.SpeedCalculationService>());
            World.UseReal<ITargetResolver, TargetResolver>();
            _service = World.Create<MonsterModeService>();
        }

        [TestMethod]
        public async Task AWoundedTurtleHidesFromAnEnemyBesideIt()
        {
            await new Spec("A turtle at 20% HP with a player beside it pulls into its shell and stands still")
                .Given(TheTurtleHas_Hp, 200)
                .And(ThePlayerStands_CellsAway, (short)2)
                .WhenAsync(TheMapTicks)
                .Then(TheMapShouldSeeLook_, (int)Shell)
                .And(TheTurtleShouldMoveAtSpeed_, (byte)0)
                .And(TheShellShouldTakeOffDamage)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHealthyTurtleStaysOut()
        {
            await new Spec("A turtle at half its HP does not hide")
                .Given(TheTurtleHas_Hp, 500)
                .And(ThePlayerStands_CellsAway, (short)2)
                .WhenAsync(TheMapTicks)
                .Then(TheMapShouldSeeNoLook)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AWoundedTurtleComesOutOnceItsEnemyIsFar()
        {
            await new Spec("A hidden turtle comes out when the player is more than 3 cells away")
                .Given(TheTurtleHas_Hp, 200)
                .And(ThePlayerStands_CellsAway, (short)2)
                .AndAsync(TheMapTicks)
                .And(ThePlayerStands_CellsAway, (short)4)
                .WhenAsync(TheMapTicks)
                .Then(TheMapShouldSeeLook_, -1)
                .And(TheTurtleShouldMoveAtSpeed_, (byte)4)
                .ExecuteAsync();
        }

        private static BCardDto ModeCard(BCardEffect effect, short first) => new()
        {
            NpcMonsterVNum = TurtleVnum, Slot = BCardSlots.Mode, Type = effect.Type(), SubType = effect.SubType(), FirstData = first,
        };

        private MonsterComponentBundle Turtle => _map.EnumerateMonsters().Single();

        private void TheTurtleHas_Hp(int hp)
        {
            var turtle = Turtle;
            turtle.Hp = hp;
        }

        private void ThePlayerStands_CellsAway(short cells)
        {
            _session.Character.PositionX = (short)(1 + cells);
            _session.Character.PositionY = 1;
        }

        private Task TheMapTicks() => _service.TickAsync(_map);

        private void TheMapShouldSeeLook_(int look) =>
            Assert.AreEqual(look, _map.LastPackets.OfType<CModePacket>().Last().Morph);

        private void TheMapShouldSeeNoLook() => Assert.IsFalse(_map.LastPackets.OfType<CModePacket>().Any());

        private void TheTurtleShouldMoveAtSpeed_(byte speed) => Assert.AreEqual(speed, Turtle.Speed);

        private void TheShellShouldTakeOffDamage() =>
            Assert.IsTrue(World.Create<LastingEffectService>().Of(Turtle).Lines.Any(card => card.Effect() == BCardEffect.DamageDamageDecreased));
    }
}
