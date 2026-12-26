//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Networking
{
    [TestClass]
    public class SessionNewsTests
    {
        private TestWorld World;
        private ClientSession Session;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync(isLoadingIn: true);
        }

        [TestMethod]
        public async Task NewsForAPlayerStillLoadingComesInOrderOnceTheirMapIsOnScreen()
        {
            await Session.SendPacketAsync(News(1));
            Session.Life.TryFire(SessionTrigger.StartGame);
            await Session.SendPacketsAsync([News(2), News(3)]);
            Assert.IsEmpty(Heard());

            Session.Life.TryFire(SessionTrigger.ShowMap);
            await Session.ArriveAsync();
            await Session.SendPacketAsync(News(4));

            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, Heard());
            Assert.IsTrue(Session.IsInGame);
        }

        [TestMethod]
        public async Task WhatAScheduledJobTellsAPlayerStillLoadingWaitsToo()
        {
            using (await Session.PacketLock.AcquireAsync())
            {
                await Session.SendPacketAsync(News(1));
            }

            Assert.IsEmpty(Heard());
        }

        [TestMethod]
        public async Task TheEntryItselfIsSentWhileOthersWait()
        {
            Session.Life.TryFire(SessionTrigger.StartGame);
            var fromElsewhere = new TaskCompletionSource();
            var other = SendAfterAsync(fromElsewhere.Task, News(2));
            using (await Session.PacketLock.AcquireAsync())
            {
                await Session.SendPacketAsync(News(1));
                fromElsewhere.SetResult();
                await other;
                CollectionAssert.AreEqual(new[] { 1 }, Heard());

                Session.Life.TryFire(SessionTrigger.ShowMap);
                await Session.ArriveAsync();
            }

            CollectionAssert.AreEqual(new[] { 1, 2 }, Heard());
        }

        [TestMethod]
        public async Task NewsSentWhileThePlayerArrivesIsNeitherLostNorOvertaken()
        {
            const int amount = 45;
            Session.Life.TryFire(SessionTrigger.StartGame);
            var sending = Task.Run(async () =>
            {
                for (var i = 0; i < amount; i++)
                {
                    await Session.SendPacketAsync(News(i));
                    await Task.Yield();
                }
            });

            Session.Life.TryFire(SessionTrigger.ShowMap);
            await Session.ArriveAsync();
            await sending;

            CollectionAssert.AreEqual(Enumerable.Range(0, amount).ToList(), Heard());
        }

        [TestMethod]
        public async Task APlayerWhoLeavesWhileLoadingHearsNothing()
        {
            await Session.SendPacketAsync(News(1));
            Session.Life.TryFire(SessionTrigger.StartGame);
            Session.Life.TryFire(SessionTrigger.HandOver);

            Session.Life.TryFire(SessionTrigger.ShowMap);
            await Session.ArriveAsync();

            Assert.IsEmpty(Heard());
            Assert.IsTrue(Session.IsHandedOver);
        }

        [TestMethod]
        public async Task ABroadcastSkipsTheCharacterScreen()
        {
            var choosing = World.SignInAgain(await World.CreateSessionAsync());

            await World.SessionRegistry.BroadcastPacketAsync(News(1));

            Assert.IsEmpty(choosing.LastPackets);
        }

        [TestMethod]
        public async Task APlayerWhoSeesTheirMapIsInTheGameWhileNewsWaitsForTheLists()
        {
            Session.Life.TryFire(SessionTrigger.StartGame);
            Session.Life.TryFire(SessionTrigger.ShowMap);

            await Session.SendPacketAsync(News(1));

            Assert.IsTrue(Session.IsInGame);
            Assert.IsEmpty(Heard());
        }

        private async Task SendAfterAsync(Task signal, MsgiPacket packet)
        {
            await signal;
            await Session.SendPacketAsync(packet);
        }

        private static MsgiPacket News(int number) => new() { ArgumentType = (byte)number };

        private List<int> Heard() => Session.LastPackets.OfType<MsgiPacket>().Select(p => (int)p.ArgumentType).ToList();
    }
}
