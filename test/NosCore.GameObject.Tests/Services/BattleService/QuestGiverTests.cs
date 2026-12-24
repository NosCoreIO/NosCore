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
using NodaTime;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.MonsterBehaviours;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // A hunt quest whose monsters live nowhere else is driven by a quest-giving monster on the quest spot:
    // a player holding the quest who stands next to it gets a wave of the hunted monster, and the next
    // wave once that one is dead.
    [TestClass]
    public class QuestGiverTests
    {
        private const short QuestId = 1560;
        private const short Giver = 870;
        private const short Hunted = 130;
        private const short GiverSkill = 458;

        private TestWorld World;
        private ClientSession _session;
        private MapInstance _map;
        private MonsterComponentBundle _giver;
        private CharacterQuest _quest;

        private PlayerComponentBundle Player => _session.Character;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _map = Player.MapInstance;
            World.Inject(new List<NpcMonsterDto>
            {
                new() { NpcMonsterVNum = Giver, MaxHp = 100, Level = 1, IsHostile = true, BasicCooldown = 20,
                    SummonsForQuestId = QuestId, SpawnMobOrColor = Hunted, QuestWaveSize = 2 },
                new() { NpcMonsterVNum = Hunted, MaxHp = 100, Level = 5, IsHostile = true },
            });
            World.UseReal<INpcMonsterCatalog, NpcMonsterCatalog>();
            World.Inject(new List<NpcMonsterSkillDto>
            {
                new() { NpcMonsterSkillId = 1, NpcMonsterVNum = Giver, SkillVNum = GiverSkill, IsBasicAttack = true },
            });
            World.UseReal<INpcCombatCatalog, NpcCombatCatalog>();
            World.Inject(new List<SkillDto> { new() { SkillVNum = GiverSkill, CastEffect = -1 } });
            World.UseReal<ISkillCatalog, SkillCatalog>();
            _giver = _map.SpawnMonster(World.Create<INpcMonsterCatalog>().GetNpcMonster(Giver).NotNull(), Player.PositionX, Player.PositionY, false);
        }

        [TestMethod]
        public async Task AHolderNextToTheGiverGetsAWave()
        {
            await new Spec("A player holding the quest next to the giver is cast on without harm and gets a wave of two")
                .Given(ThePlayerHoldsTheQuest)
                .WhenAsync(TheGiverTakesItsTurn)
                .Then(_HuntedMonstersShouldBeOnTheMap, 2)
                .And(TheGiverShouldHaveCastOnThePlayerWithoutHarm)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerWithoutTheQuestGetsNothing()
        {
            await new Spec("A player without the quest standing next to the giver gets nothing")
                .WhenAsync(TheGiverTakesItsTurn)
                .Then(_HuntedMonstersShouldBeOnTheMap, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APlayerTooFarGetsNothing()
        {
            await new Spec("A holder three cells away gets nothing")
                .Given(ThePlayerHoldsTheQuest)
                .And(ThePlayerStands_CellsAway, 3)
                .WhenAsync(TheGiverTakesItsTurn)
                .Then(_HuntedMonstersShouldBeOnTheMap, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFinishedHuntGetsNothing()
        {
            await new Spec("A holder who has killed enough gets no more waves")
                .Given(ThePlayerHoldsTheQuest)
                .And(TheHuntIsDone)
                .WhenAsync(TheGiverTakesItsTurn)
                .Then(_HuntedMonstersShouldBeOnTheMap, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALivingWaveHoldsBackTheNext()
        {
            await new Spec("Once its cooldown is over the giver calls no new wave while the last one lives")
                .Given(ThePlayerHoldsTheQuest)
                .AndAsync(TheGiverTakesItsTurn)
                .And(_MillisecondsPass, 4000)
                .WhenAsync(TheGiverTakesItsTurn)
                .Then(_HuntedMonstersShouldBeOnTheMap, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADeadWaveIsFollowedByTheNextOnceTheCooldownIsOver()
        {
            await new Spec("When the wave is dead, the next comes once the four second cooldown is over")
                .Given(ThePlayerHoldsTheQuest)
                .AndAsync(TheGiverTakesItsTurn)
                .And(TheWaveDies)
                .And(_MillisecondsPass, 3000)
                .AndAsync(TheGiverTakesItsTurn)
                .And(_LivingHuntedMonstersShouldBeOnTheMap, 0)
                .And(_MillisecondsPass, 1000)
                .WhenAsync(TheGiverTakesItsTurn)
                .Then(_LivingHuntedMonstersShouldBeOnTheMap, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAreaSkillHitsTheWaveAndLeavesTheGiverAlone()
        {
            await new Spec("An area skill cast on the wave next to the giver strikes the wave and not the giver, which a direct attack can still hit")
                .Given(ThePlayerHoldsTheQuest)
                .WhenAsync(TheGiverTakesItsTurn)
                .Then(AnAreaSkillShouldStrikeOnlyTheWave)
                .And(TheGiverCanStillBeAttackedDirectly)
                .ExecuteAsync();
        }

        private void ThePlayerHoldsTheQuest()
        {
            _quest = new CharacterQuest
            {
                Id = Guid.NewGuid(),
                CharacterId = Player.CharacterId,
                QuestId = QuestId,
                Quest = new GameObject.Services.QuestService.Quest
                {
                    QuestId = QuestId,
                    QuestType = QuestType.Hunt,
                    QuestObjectives = new List<QuestObjectiveDto>
                    {
                        new() { QuestObjectiveId = Guid.NewGuid(), QuestId = QuestId, FirstData = Hunted, SecondData = 1 },
                    },
                },
            };
            Player.Quests.TryAdd(_quest.Id, _quest);
        }

        private void TheHuntIsDone() => _quest.ObjectiveProgress[_quest.Quest.QuestObjectives.Single().QuestObjectiveId] = 1;

        private void ThePlayerStands_CellsAway(int cells)
        {
            var player = Player;
            player.PositionX = (short)(_giver.PositionX + cells);
        }

        private void _MillisecondsPass(int ms) => World.Clock.Advance(Duration.FromMilliseconds(ms));

        private void TheWaveDies()
        {
            foreach (var monster in Hunted_())
            {
                monster.IsAlive = false;
            }
        }

        private Task TheGiverTakesItsTurn() => World.Create<QuestGiverBehaviour>().RunAsync(_giver, null).AsTask();

        private List<MonsterComponentBundle> Hunted_() =>
            _map.EnumerateMonsters().Where(m => m.NpcMonster.NpcMonsterVNum == Hunted).ToList();

        private void _HuntedMonstersShouldBeOnTheMap(int count)
        {
            var hunted = Hunted_();
            Assert.AreEqual(count, hunted.Count);
            Assert.IsTrue(hunted.All(m => _map.EcsWorld.TryGetComponent<QuestWaveComponent>(m.Entity)?.CharacterId == Player.CharacterId));
        }

        private void AnAreaSkillShouldStrikeOnlyTheWave()
        {
            var struck = World.Create<TargetResolver>().ResolveAround(Player, _map, 5);
            CollectionAssert.AreEquivalent(Hunted_().Select(m => m.VisualId).ToList(), struck.Select(t => t.VisualId).ToList());
        }

        private void TheGiverCanStillBeAttackedDirectly() => Assert.IsTrue(Hostility.CanAttack(Player, _giver));

        private void _LivingHuntedMonstersShouldBeOnTheMap(int count) => Assert.AreEqual(count, Hunted_().Count(m => m.IsAlive));

        private void TheGiverShouldHaveCastOnThePlayerWithoutHarm()
        {
            var cast = _map.LastPackets.OfType<SuPacket>().Single();
            Assert.AreEqual(GiverSkill, cast.SkillVnum);
            Assert.AreEqual(Player.VisualId, cast.TargetId);
            Assert.AreEqual(0u, cast.Damage);
            Assert.AreEqual(SuPacketHitMode.NoDamageSuccess, cast.HitMode);
        }
    }
}
