//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.CommandPackets;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.PacketHandlers.Command;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.PacketHandlers.Tests.Command
{
    [TestClass]
    public class KillMonstersPacketHandlerTests
    {
        private TestWorld World;
        private KillMonstersPacketHandler Handler;
        private ClientSession Session;
        private Mock<IGameEventDispatcher> GameEvents;
        private readonly List<MonsterComponentBundle> Monsters = new();
        private byte? Radius;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            GameEvents = World.Freeze<Mock<IGameEventDispatcher>>();
            Handler = World.Create<KillMonstersPacketHandler>();
        }

        [TestMethod]
        public async Task AMonsterInsideTheDefaultRadiusIsKilled()
        {
            await new Spec("A monster inside the default radius is killed")
                .Given(AMonsterIsAtDistance_, 3)
                .WhenAsync(Killing)
                .Then(TheMonsterShouldBeDead_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMonsterOutsideTheDefaultRadiusIsLeftAlone()
        {
            await new Spec("A monster outside the default radius is left alone")
                .Given(AMonsterIsAtDistance_, 10)
                .WhenAsync(Killing)
                .Then(TheMonsterShouldBeAlive_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnExplicitRadiusLimitsTheArea()
        {
            await new Spec("An explicit radius limits the area")
                .Given(AMonsterIsAtDistance_, 1)
                .And(AMonsterIsAtDistance_, 3)
                .And(TheRadiusIs_, 1)
                .WhenAsync(Killing)
                .Then(TheMonsterShouldBeDead_, 0)
                .And(TheMonsterShouldBeAlive_, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheRadiusIsCappedAtFifteen()
        {
            await new Spec("The radius is capped at fifteen")
                .Given(AMonsterIsAtDistance_, 20)
                .And(TheRadiusIs_, 255)
                .WhenAsync(Killing)
                .Then(TheMonsterShouldBeAlive_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NobodyIsCreditedForTheKill()
        {
            await new Spec("Nobody is credited for the kill")
                .Given(AMonsterIsAtDistance_, 2)
                .WhenAsync(Killing)
                .Then(TheDeathShouldBeRaisedWithoutHitsFor_Monsters, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADeadMonsterIsNotKilledAgain()
        {
            await new Spec("A dead monster is not killed again")
                .Given(AMonsterIsAtDistance_, 2)
                .WhenAsync(KillingTwice)
                .Then(TheDeathShouldBeRaisedWithoutHitsFor_Monsters, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TwoCommandsAtOnceKillEachMonsterOnce()
        {
            await new Spec("Two commands at once kill each monster once")
                .Given(AMonsterIsAtDistance_, 2)
                .And(AMonsterIsAtDistance_, 3)
                .And(ASecondCommandComesInAtTheFirstDeath)
                .WhenAsync(Killing)
                .Then(TheDeathShouldBeRaisedWithoutHitsFor_Monsters, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public void TheCommandRequiresAGameMaster()
        {
            var header = typeof(KillMonstersPacket).GetCustomAttribute<CommandPacketHeaderAttribute>();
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

        private void AMonsterIsAtDistance_(int distance)
        {
            var character = Session.Character;
            Monsters.Add(character.MapInstance.SpawnMonster(
                Template(), (short)(character.PositionX + distance), character.PositionY, false));
        }

        private void TheRadiusIs_(int radius) => Radius = (byte)radius;

        private void ASecondCommandComesInAtTheFirstDeath()
        {
            var isFirst = true;
            GameEvents.Setup(x => x.RaiseAsync(It.IsAny<EntityDiedEvent>())).Returns(() =>
            {
                if (!isFirst)
                {
                    return Task.CompletedTask;
                }

                isFirst = false;
                return Killing();
            });
        }

        private Task Killing() =>
            Handler.ExecuteAsync(new KillMonstersPacket { Radius = Radius }, Session);

        private async Task KillingTwice()
        {
            await Killing();
            await Killing();
        }

        private void TheMonsterShouldBeDead_(int index)
        {
            Assert.IsFalse(Monsters[index].IsAlive);
            Assert.AreEqual(0, Monsters[index].Hp);
        }

        private void TheMonsterShouldBeAlive_(int index) => Assert.IsTrue(Monsters[index].IsAlive);

        private void TheDeathShouldBeRaisedWithoutHitsFor_Monsters(int times)
        {
            var ours = Monsters.Select(m => (long)m.VisualId).ToHashSet();
            GameEvents.Verify(
                x => x.RaiseAsync(It.Is<EntityDiedEvent>(e => IsNobodysKill(e, ours))),
                Times.Exactly(times));
        }

        private static bool IsNobodysKill(EntityDiedEvent died, HashSet<long> ours) =>
            ours.Contains((long)died.Victim.VisualId)
            && died.Killer != null
            && died.Killer.VisualId == died.Victim.VisualId
            && died.HitSnapshot.Count == 0;
    }
}