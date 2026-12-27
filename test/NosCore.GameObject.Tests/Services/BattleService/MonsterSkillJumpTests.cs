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
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class MonsterSkillJumpTests
    {
        private const short King = 388;
        private const short Start = 4;
        private const short JumpReach = 7;

        private static readonly NpcMonsterDto Kind = new() { NpcMonsterVNum = King, Level = 65, MaxHp = 1000, MaxMp = 100 };
        private static readonly SkillDto Landing = new() { SkillVNum = 464, TargetType = SkillReach.SelfSkill, TargetRange = 5 };
        private static readonly SkillDto Blow = new() { SkillVNum = 465, TargetType = SkillReach.SelfSkill, TargetRange = 5 };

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
            World.Inject(new List<NpcMonsterDto> { Kind });
            World.UseReal<INpcMonsterCatalog, NpcMonsterCatalog>();
            World.Inject(_skills.Object);
            foreach (var skill in new[] { Landing, Blow })
            {
                _skills.Setup(s => s.Describe(skill, It.IsAny<SpPartnerRank>())).Returns(new SkillInfo(
                    SkillVnum: skill.SkillVNum, CastId: 0, Cooldown: 0, AttackAnimation: 0, CastEffect: 0, Effect: 0,
                    Type: 0, HitType: TargetHitType.SingleTargetHitCombo, Range: 50, TargetRange: 5, TargetType: SkillReach.SelfSkill,
                    Element: 0, MpCost: 0, BCards: []));
            }

            _king = _map.SummonMonster(Kind, Start, Start, true);
            _king.Jumps = new SkillJumps(JumpReach, [Landing.SkillVNum]);
        }

        [TestMethod]
        public Task AStrikeItJumpsWithIsStruckFromWhereItLands() =>
            new Spec("The king jumps within reach, then strikes from there")
                .WhenAsync(TheKingCasts_Async, Landing)
                .Then(TheKingShouldHaveJumpedWithinReachBeforeStriking)
                .ExecuteAsync();

        [TestMethod]
        public Task AnyOtherSkillIsStruckOnTheSpot() =>
            new Spec("The king stays put for a skill he does not jump with")
                .WhenAsync(TheKingCasts_Async, Blow)
                .Then(TheKingShouldHaveStruckWithoutMoving)
                .ExecuteAsync();

        private async Task TheKingCasts_Async(SkillDto skill)
        {
            _map.LastPackets.Clear();
            Assert.IsTrue(await World.Create<GameObject.Services.BattleService.BattleService>()
                .Hit(_king, _player.Character, new HitArguments { Skill = skill }));
        }

        private void TheKingShouldHaveJumpedWithinReachBeforeStriking()
        {
            var packets = _map.LastPackets.ToList();
            var jump = packets.OfType<TpPacket>().Single();
            Assert.AreEqual((_king.PositionX, _king.PositionY), (jump.X, jump.Y));
            Assert.IsTrue(System.Math.Max(System.Math.Abs(jump.X - Start), System.Math.Abs(jump.Y - Start)) <= JumpReach);
            Assert.IsTrue(packets.IndexOf(jump) < packets.FindIndex(packet => packet is SuPacket));
        }

        private void TheKingShouldHaveStruckWithoutMoving()
        {
            Assert.IsFalse(_map.LastPackets.OfType<TpPacket>().Any());
            Assert.IsTrue(_map.LastPackets.OfType<SuPacket>().Any());
            Assert.AreEqual((Start, Start), (_king.PositionX, _king.PositionY));
        }
    }
}
