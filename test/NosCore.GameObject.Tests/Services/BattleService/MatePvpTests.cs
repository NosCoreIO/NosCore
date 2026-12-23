//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Arch.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Quest;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.KillRewards;
using NosCore.GameObject.Services.MateService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // Pets and partners take their owner's side against other players.
    [TestClass]
    public class MatePvpTests
    {
        private TestWorld World;
        private ClientSession _one;
        private ClientSession _other;
        private MapInstance _map;
        private Mate _pet;
        private Mate _otherPartner;

        private MateComponentBundle Pet => _pet.Entity.NotNull();

        private MateComponentBundle OtherPartner => _otherPartner.Entity.NotNull();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _one = await World.CreateSessionAsync();
            _other = await World.CreateSessionAsync();
            _map = _one.Character.MapInstance;
            _other.Character.MapInstance = _map;
            _pet = TestMates.Pet(_one.Character.CharacterId);
            _otherPartner = TestMates.Partner(_other.Character.CharacterId);
            await BringOutAsync(_one, _pet);
            await BringOutAsync(_other, _otherPartner);
        }

        private Task BringOutAsync(ClientSession owner, Mate mate)
        {
            owner.Character.Mates[mate.MateTransportId] = mate;
            return mate.SpawnAsync(owner.Character, _map, 5, 5, World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>());
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task MatesFightTheirOwnersOpponents(bool pvpMap)
        {
            await new Spec("On a PvP map a mate, its owner's opponent and the opponent's mate can all strike each other; elsewhere none can")
                .Given(TheMapIsAPvpMap_, pvpMap)
                .Then(TheyShouldFightEachOther_, pvpMap)
                .And(ABlowBetweenThemShouldBeAPvpBlow)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMateStillFightsAfterComingAlongToAnotherMap()
        {
            await new Spec("A mate that walked over to a PvP map with its owner fights there")
                .Given(BothSidesMoveToAnotherMap)
                .And(TheMapIsAPvpMap_, true)
                .Then(TheyShouldFightEachOther_, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MatesFollowTheFactionWar()
        {
            await new Spec("In Glacernon mates of the two factions fight, and mates of one faction do not")
                .Given(BothStandInGlacernonAs_, FactionType.Angel, FactionType.Demon)
                .Then(TheyShouldFightEachOther_, true)
                .Given(BothStandInGlacernonAs_, FactionType.Angel, FactionType.Angel)
                .Then(TheyShouldFightEachOther_, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMateNeverFightsItsOwnSide()
        {
            await new Spec("On a PvP map a mate and its owner cannot strike each other")
                .Given(TheMapIsAPvpMap_, true)
                .Then(TheOwnerAndTheirMateShouldNotFight)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFallenMateIsWorthNothing()
        {
            await new Spec("Knocking out another player's mate gives no experience and advances no quest")
                .WhenAsync(TheOtherPartnerIsKnockedOut)
                .Then(NothingShouldBeEarned)
                .ExecuteAsync();
        }

        private void TheMapIsAPvpMap_(bool pvpMap) => _map.IsPvp = pvpMap;

        private void BothSidesMoveToAnotherMap()
        {
            var arena = World.GetBaseMap(TestWorld.ShopMapId);
            foreach (var (session, mate) in new[] { (_one, _pet), (_other, _otherPartner) })
            {
                Assert.IsTrue(GameObject.Services.MapChangeService.MapChangeService.MovePlayer(session, _map, arena, 6, 6, [(mate, 5, 5)]));
            }

            _map = arena;
        }

        private void BothStandInGlacernonAs_(FactionType one, FactionType other)
        {
            _map.IsAct4 = true;
            _one.Character.Faction = one;
            _other.Character.Faction = other;
        }

        private void TheyShouldFightEachOther_(bool expected)
        {
            foreach (var (attacker, target) in Pairs())
            {
                Assert.AreEqual(expected, Hostility.CanAttack(attacker, target), $"{attacker.GetType().Name} on {target.GetType().Name}");
                Assert.AreEqual(expected, Hostility.CanAttack(target, attacker), $"{target.GetType().Name} on {attacker.GetType().Name}");
            }
        }

        private void ABlowBetweenThemShouldBeAPvpBlow()
        {
            foreach (var (attacker, target) in Pairs())
            {
                Assert.IsTrue(Hostility.IsPvp(attacker, target));
                Assert.IsTrue(Hostility.IsPvp(target, attacker));
            }
        }

        private void TheOwnerAndTheirMateShouldNotFight()
        {
            Assert.IsFalse(Hostility.CanAttack(_one.Character, Pet));
            Assert.IsFalse(Hostility.CanAttack(Pet, _one.Character));
        }

        private async Task TheOtherPartnerIsKnockedOut()
        {
            _otherPartner.NpcMonster.Level = 50;
            var hits = new Dictionary<Entity, int> { [_one.Character.Entity] = 100 };
            await World.Create<RewardService>().DistributeAsync(OtherPartner, _one.Character, hits, _one.Character.CharacterId);
            await World.Create<OnEntityDiedHandler>().Handle(new EntityDiedEvent(OtherPartner, _one.Character, hits));
        }

        private void NothingShouldBeEarned()
        {
            World.Freeze<Mock<IKillExperienceService>>().Verify(e => e.AwardAsync(It.IsAny<MonsterKill>()), Times.Never);
            World.Freeze<Mock<IQuestService>>().Verify(q => q.OnMonsterKilledAsync(It.IsAny<PlayerComponentBundle>(), It.IsAny<NpcMonsterDto>()), Times.Never);
        }

        private IEnumerable<(IAliveEntity Attacker, IAliveEntity Target)> Pairs() =>
            [(Pet, _other.Character), (_one.Character, OtherPartner), (Pet, OtherPartner)];
    }
}
