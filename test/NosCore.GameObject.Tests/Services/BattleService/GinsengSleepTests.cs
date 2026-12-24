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
using NodaTime;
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
    // monster.dat: Ginseng (284) sleeps in look 540 until the death cards of seven Ginseng Pots (41/51) have called him.
    [TestClass]
    public class GinsengSleepTests
    {
        private const short GinsengVnum = 284;
        private const short Asleep = 540;
        private const int CalledEffect = 9;

        private TestWorld World;
        private MapInstance _map;
        private MonsterModeService _service;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _map = (await World.CreateSessionAsync()).Character.MapInstance;
            _map.LoadMonsters(
                new List<MapMonsterDto> { new() { MapMonsterId = 200, MapId = _map.Map.MapId, MapX = 1, MapY = 1, VNum = GinsengVnum } },
                new NpcMonsterCatalog(new List<NpcMonsterDto>
                {
                    new() { NpcMonsterVNum = GinsengVnum, MaxHp = 1000, Level = 55, Speed = 5, AlwaysActive = true, RangeThreshold = 7, CModeVNum = Asleep },
                }));
            World.Freeze<Mock<INpcCombatCatalog>>().Setup(c => c.GetModeBCards(GinsengVnum)).Returns(new[]
            {
                ModeCard(BCardEffect.MoveMovementImpossible),
                ModeCard(BCardEffect.SpecialAttackNoAttack),
                ModeCard(BCardEffect.TimeCircleSkillsDisableHpConsumption),
            });
            World.Freeze<Mock<INpcCombatCatalog>>().Setup(c => c.GetNpcBCards(GinsengVnum)).Returns([]);
            World.Freeze<Mock<IBuffService>>().Setup(b => b.GetActiveBuffs(It.IsAny<IAliveEntity>())).Returns([]);
            World.Inject<ILastingEffectService>(World.Create<LastingEffectService>());
            World.Inject<ISpeedCalculationService>(World.Create<GameObject.Services.SpeedCalculationService.SpeedCalculationService>());
            _service = World.Create<MonsterModeService>();
        }

        [TestMethod]
        public async Task HeSleepsThroughSixFallenPots()
        {
            await new Spec("Ginseng stays asleep, rooted and unharmed while a pot is left")
                .WhenAsync(PotsFall_, 6)
                .Then(TheMapShouldSeeHimCalled_Times, 6)
                .And(HeShouldWearLook_, Asleep)
                .And(HisHpShouldBeLocked_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheSeventhFallenPotWakesHim()
        {
            await new Spec("The seventh pot wakes Ginseng, who then moves and can be hurt")
                .WhenAsync(PotsFall_, 7)
                .Then(TheMapShouldSeeHimCalled_Times, 7)
                .And(TheMapShouldSeeHimWake)
                .And(HeShouldWearLook_, (short)0)
                .And(HeShouldMoveAtSpeed_, (byte)5)
                .And(HisHpShouldBeLocked_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherKindIsNotCalled()
        {
            await new Spec("A call for another kind leaves Ginseng alone")
                .WhenAsync(CallFor_, (short)1403)
                .Then(TheMapShouldSeeHimCalled_Times, 0)
                .ExecuteAsync();
        }

        private static BCardDto ModeCard(BCardEffect effect) => new()
        {
            NpcMonsterVNum = GinsengVnum, Slot = BCardSlots.Mode, Type = effect.Type(), SubType = effect.SubType(), FirstData = 1,
        };

        private MonsterComponentBundle Ginseng => _map.EnumerateMonsters().Single();

        private async Task PotsFall_(int count)
        {
            for (var i = 0; i < count; i++)
            {
                await CallFor_(GinsengVnum);
            }
        }

        private async Task CallFor_(short vnum)
        {
            var call = _service.CallAfterDeathAsync(Ginseng, vnum);
            World.Clock.Advance(Duration.FromSeconds(1));
            await call;
        }

        private void TheMapShouldSeeHimCalled_Times(int times) =>
            Assert.AreEqual(times, _map.LastPackets.OfType<EffectPacket>().Count(p => p.VisualEntityId == Ginseng.VisualId && p.Id == CalledEffect));

        private void TheMapShouldSeeHimWake() => Assert.AreEqual(-1, _map.LastPackets.OfType<CModePacket>().Single().Morph);

        private void HeShouldWearLook_(short look) => Assert.AreEqual(look, Ginseng.Morph);

        private void HeShouldMoveAtSpeed_(byte speed) => Assert.AreEqual(speed, Ginseng.Speed);

        private void HisHpShouldBeLocked_(bool locked) =>
            Assert.AreEqual(locked, World.Create<BattleStatsProvider>().GetStats(Ginseng).HpLocked);
    }
}
