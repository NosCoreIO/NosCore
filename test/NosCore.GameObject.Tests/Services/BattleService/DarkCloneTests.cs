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
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.SkillService;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // Super Abracadabra carries type 80 subtype 1: up to four dark clones, all of a different kind.
    [TestClass]
    public class DarkCloneTests
    {
        private const short SuperAbracadabra = 1138;
        private static readonly short[] Clones = [2112, 2113, 2114, 2115];

        private TestWorld World;
        private ClientSession _session;
        private MapInstance _map;
        private Mock<IRandomProvider> _random;
        private MonsterComponentBundle _target;

        private PlayerComponentBundle Player => _session.Character;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _map = Player.MapInstance;
            _target = _map.SpawnMonster(new NpcMonsterDto { NpcMonsterVNum = 2, MaxHp = 1000 }, 1, 1, false);

            World.Inject(Clones.Select(vnum => new NpcMonsterDto
            {
                NpcMonsterVNum = vnum, MaxHp = 25, Level = 1, IsHostile = true, NoticeRange = 20,
                DisappearAfterHitting = true, DisappearAfterSeconds = true,
            }).ToList());
            World.UseReal<INpcMonsterCatalog, NpcMonsterCatalog>();
            World.Inject(Clones.Select((vnum, i) => new SkillSummonDto
            {
                SkillSummonId = i + 1, SkillVNum = SuperAbracadabra, NpcMonsterVNum = vnum, Weight = 1,
            }).ToList());
            _random = World.Freeze<Mock<IRandomProvider>>();
            _random.Setup(r => r.Next(1, 3)).Returns(2);
            World.UseReal<IAggroService, AggroService>();
            World.UseReal<ISummonService, SummonService>();
        }

        [TestMethod]
        [DataRow(3)]
        [DataRow(4)]
        public async Task TheClonesAreAllDifferent(int count)
        {
            await new Spec("The skill calls all four clones or three of them, each of its own kind, on the caster's side")
                .Given(TheCountRollIs_, count)
                .WhenAsync(ThePlayerCastsTheSkill)
                .Then(_DifferentClonesShouldStandBesideThePlayer, count)
                .And(TheClonesShouldFightForThePlayer)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheClonesGoForTheSkillsTarget()
        {
            await new Spec("Each clone turns on the monster the skill was cast on, whatever stands closer")
                .Given(TheCountRollIs_, 4)
                .WhenAsync(ThePlayerCastsTheSkill)
                .Then(EveryCloneShouldBeAfterTheTarget)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASkillWithoutTheCardCallsNoClone()
        {
            await new Spec("A skill without the clone card calls nothing")
                .Given(TheCountRollIs_, 4)
                .WhenAsync(ThePlayerCastsASkillWithoutTheCard)
                .Then(_DifferentClonesShouldStandBesideThePlayer, 0)
                .ExecuteAsync();
        }

        private void TheCountRollIs_(int count) => _random.Setup(r => r.Next(3, 5)).Returns(count);

        private Task ThePlayerCastsTheSkill()
        {
            _map.LastPackets.Clear();
            return World.Create<ISummonService>().SummonClonesAsync(Player, _target, SuperAbracadabra,
                [new BCardDto { Type = BCardType.CardType.DarkCloneSummon, SubType = 11, FirstData = 100, SecondData = 4 }]);
        }

        private Task ThePlayerCastsASkillWithoutTheCard() =>
            World.Create<ISummonService>().SummonClonesAsync(Player, _target, SuperAbracadabra, []);

        private List<MonsterComponentBundle> StandingClones() =>
            _map.EnumerateMonsters().Where(m => Clones.Contains(m.VNum)).ToList();

        private void _DifferentClonesShouldStandBesideThePlayer(int count)
        {
            var clones = StandingClones();
            Assert.AreEqual(count, clones.Select(c => c.VNum).Distinct().Count());
            Assert.AreEqual(count, clones.Count);
            Assert.IsTrue(clones.TrueForAll(c => Math.Abs(c.PositionX - Player.PositionX) <= 2
                && Math.Abs(c.PositionY - Player.PositionY) <= 2));
            CollectionAssert.AreEquivalent(clones.Select(c => c.VisualId).ToList(),
                _map.LastPackets.OfType<InPacket>().Select(i => i.VisualId).ToList());
        }

        private void TheClonesShouldFightForThePlayer() => Assert.IsTrue(StandingClones().TrueForAll(c =>
            c.FightsForPlayers() && c.CreditedHandle() == Player.Entity && c.Level == Player.Level));

        private void EveryCloneShouldBeAfterTheTarget()
        {
            var aggro = World.Create<IAggroService>();
            Assert.IsTrue(StandingClones().TrueForAll(c => aggro.Current(c).TargetVisualId == _target.VisualId));
        }
    }
}
