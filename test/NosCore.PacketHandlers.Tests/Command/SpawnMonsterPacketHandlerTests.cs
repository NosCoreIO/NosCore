//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.CommandPackets;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.PacketHandlers.Command;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.PacketHandlers.Tests.Command
{
    [TestClass]
    public class SpawnMonsterPacketHandlerTests
    {
        private TestWorld World;
        private SpawnMonsterPacketHandler Handler;
        private ClientSession Session;
        private Mock<INpcMonsterCatalog> Catalog;
        private HashSet<long> ExistingBefore;
        private int RequestedCount;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Catalog = World.Freeze<Mock<INpcMonsterCatalog>>();
            Handler = World.Create<SpawnMonsterPacketHandler>();
            ExistingBefore = Session.Character.MapInstance.EnumerateMonsters()
                .Select(m => (long)m.VisualId).ToHashSet();
        }

        [TestMethod]
        public async Task TheRequestedAmountOfMonstersIsSpawned()
        {
            await new Spec("The requested amount of monsters is spawned")
                .Given(TheTemplateExists)
                .And(TheRequestedCountIs_, 5)
                .WhenAsync(Spawning)
                .Then(NewMonstersShouldBeOnTheMap_, 5)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SpawnedMonstersDoNotRespawn()
        {
            await new Spec("Spawned monsters do not respawn once killed")
                .Given(TheTemplateExists)
                .And(TheRequestedCountIs_, 3)
                .WhenAsync(Spawning)
                .Then(TheNewMonstersShouldNotRespawn)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SpawnedMonstersStandAroundTheCharacter()
        {
            await new Spec("Spawned monsters stand around the character")
                .Given(TheTemplateExists)
                .And(TheRequestedCountIs_, 5)
                .WhenAsync(Spawning)
                .Then(TheNewMonstersShouldBeAroundTheCharacter)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnknownVNumSpawnsNothing()
        {
            await new Spec("An unknown VNum spawns nothing")
                .Given(TheRequestedCountIs_, 5)
                .WhenAsync(Spawning)
                .Then(NewMonstersShouldBeOnTheMap_, 0)
                .And(TheGameMasterShouldBeToldItIsNotFound)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheHandlerSpawnsAtMostTwentyMonsters()
        {
            await new Spec("The handler spawns at most twenty monsters")
                .Given(TheTemplateExists)
                .And(TheRequestedCountIs_, 50)
                .WhenAsync(Spawning)
                .Then(NewMonstersShouldBeOnTheMap_, 20)
                .ExecuteAsync();
        }

        [TestMethod]
        public void TheCommandRequiresAGameMaster()
        {
            var header = typeof(SpawnMonsterPacket).GetCustomAttribute<CommandPacketHeaderAttribute>();
            Assert.IsNotNull(header);
            Assert.AreEqual(AuthorityType.GameMaster, header.Authority);
        }

        private static NpcMonsterDto Template() => new()
        {
            NpcMonsterVNum = 1,
            MaxHp = 100,
            MaxMp = 10,
            Level = 1,
            Speed = 5,
        };

        private void TheGameMasterShouldBeToldItIsNotFound() =>
            Assert.AreEqual(Game18NConstString.CanNotFind, Session.LastPackets.OfType<Infoi2Packet>().Single().Message);

        private void TheTemplateExists() =>
            Catalog.Setup(c => c.GetNpcMonster(It.IsAny<int>())).Returns(Template());

        private void TheRequestedCountIs_(int count) => RequestedCount = count;

        private Task Spawning() =>
            Handler.ExecuteAsync(new SpawnMonsterPacket { VNum = 1, Count = (byte)RequestedCount }, Session);

        private List<NosCore.GameObject.Ecs.MonsterComponentBundle> NewMonsters() =>
            Session.Character.MapInstance.EnumerateMonsters()
                .Where(m => !ExistingBefore.Contains((long)m.VisualId)).ToList();

        private void NewMonstersShouldBeOnTheMap_(int expected) =>
            Assert.AreEqual(expected, NewMonsters().Count);

        private void TheNewMonstersShouldNotRespawn()
        {
            var spawned = NewMonsters();
            Assert.AreNotEqual(0, spawned.Count);
            Assert.IsTrue(spawned.All(m => !m.Respawns));
        }

        private void TheNewMonstersShouldBeAroundTheCharacter()
        {
            var character = Session.Character;
            var spawned = NewMonsters();
            Assert.AreNotEqual(0, spawned.Count);
            foreach (var monster in spawned)
            {
                Assert.IsTrue(Math.Abs(monster.PositionX - character.PositionX) <= 2);
                Assert.IsTrue(Math.Abs(monster.PositionY - character.PositionY) <= 1);
            }
        }
    }
}