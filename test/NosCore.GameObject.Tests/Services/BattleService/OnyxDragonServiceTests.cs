//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class OnyxDragonServiceTests
    {
        private const short OnyxVNum = 2512;
        private const short Effect = 4024;

        private TestWorld World;
        private ClientSession _session;
        private MapInstance _map;
        private MonsterComponentBundle _target;
        private List<NpcMonsterDto> _monsters;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _monsters = [new NpcMonsterDto { NpcMonsterVNum = 1, MaxHp = 1000, Level = 10 }];
            _session = await World.CreateSessionAsync();
            _map = World.GetBaseMap(1);
            _session.Character.MapInstance = _map;
            _session.Character.PositionX = 10;
            _session.Character.PositionY = 12;
            _target = _map.SpawnMonster(_monsters[0], 15, 15, false);
            _target.Hp = 600;
        }

        [TestMethod]
        public async Task TheDragonAppearsBesideTheAttackerAndStrikesTheTarget()
        {
            await new Spec("An Onyx Dragon appears beside the attacker, strikes the target, then leaves")
                .Given(TheOnyxDragonIsKnown)
                .WhenAsync(ItStrikesFor_, 250)
                .Then(TheDragonIsShownAt_And_, (short)12, (short)14)
                .And(TheDragonHitsTheTargetFor_, 250)
                .And(TheDragonLeavesTheMap)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheDragonStillLeavesWhenItsTargetIsGone()
        {
            await new Spec("An Onyx Dragon whose target is gone before the strike leaves without striking")
                .Given(TheOnyxDragonIsKnown)
                .WhenAsync(ItStrikesFor_, 250)
                .And(TheTargetIsGone)
                .Then(TheDragonLeavesWithoutStriking)
                .ExecuteAsync();
        }

        private void TheTargetIsGone() => _map.RemoveMonster(_target);

        private void TheDragonLeavesWithoutStriking()
        {
            World.Clock.AdvanceSeconds(1);
            Assert.IsTrue(SpinWait.SpinUntil(() => _map.LastPackets.OfType<OutPacket>().Any(), TimeSpan.FromSeconds(5)));
            Assert.IsFalse(_map.LastPackets.OfType<SuPacket>().Any());
            Assert.IsNull(Dragon());
        }

        [TestMethod]
        public async Task NothingHappensWithoutAnOnyxDragonMonster()
        {
            await new Spec("Without an Onyx Dragon in the monster data, nothing is shown")
                .WhenAsync(ItStrikesFor_, 250)
                .Then(NoDragonIsShown)
                .ExecuteAsync();
        }

        private void TheOnyxDragonIsKnown() =>
            _monsters.Add(new NpcMonsterDto { NpcMonsterVNum = OnyxVNum, MaxHp = 1, Role = MonsterRole.OnyxDragon });

        private Task ItStrikesFor_(int damage)
        {
            World.Inject(_monsters);
            var service = World.Create<OnyxDragonService>();
            var skill = new SkillInfo(SkillVnum: 1, CastId: 1, Cooldown: 0, AttackAnimation: 0, CastEffect: 0,
                Effect: Effect, Type: 0, HitType: TargetHitType.SingleTargetHit, Range: 0, TargetRange: 0, TargetType: 0,
                Element: 0, MpCost: 0, BCards: Array.Empty<BCardDto>());
            return service.StrikeAsync(_session.Character, _target, skill, damage);
        }

        private MonsterComponentBundle? Dragon() =>
            _map.EnumerateMonsters().Select(m => (MonsterComponentBundle?)m).FirstOrDefault(m => m?.NpcMonster.NpcMonsterVNum == OnyxVNum);

        private void TheDragonIsShownAt_And_(short x, short y)
        {
            var guri = _map.LastPackets.OfType<GuriPacket>().Single(p => p.Type == GuriPacketType.OnyxDragon);
            PacketAssert.AreEqual(new GuriPacket
            {
                Type = GuriPacketType.OnyxDragon,
                Argument = 1,
                EntityId = _session.Character.VisualId,
                Value = (uint)x,
                SecondValue = (uint)y,
            }, guri);
            Assert.IsTrue(_map.LastPackets.OfType<InPacket>().Any(p => p.VNum == OnyxVNum.ToString() && p.PositionX == x && p.PositionY == y));
        }

        private void TheDragonHitsTheTargetFor_(int damage)
        {
            World.Clock.AdvanceSeconds(1);
            Assert.IsTrue(SpinWait.SpinUntil(() => _map.LastPackets.OfType<OutPacket>().Any(), TimeSpan.FromSeconds(5)));
            var su = _map.LastPackets.OfType<SuPacket>().Single();
            Assert.AreEqual(VisualType.Monster, su.VisualType);
            Assert.AreEqual(_target.VisualId, su.TargetId);
            Assert.AreEqual((uint)damage, su.Damage);
            Assert.AreEqual(Effect, su.SkillEffect);
            Assert.AreEqual((byte)60, su.HpPercentage);
            Assert.AreEqual(SuPacketHitMode.SuccessAttack, su.HitMode);
        }

        private void TheDragonLeavesTheMap()
        {
            var su = _map.LastPackets.OfType<SuPacket>().Single();
            var outPacket = _map.LastPackets.OfType<OutPacket>().Single();
            Assert.AreEqual(su.VisualId, outPacket.VisualId);
            Assert.IsNull(Dragon());
        }

        private void NoDragonIsShown()
        {
            Assert.IsFalse(_map.LastPackets.OfType<GuriPacket>().Any());
            Assert.IsNull(Dragon());
        }
    }
}
