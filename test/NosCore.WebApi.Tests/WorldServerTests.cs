//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.InterChannelCommunication.Hubs.MailHub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Networking.ClientSession.DisconnectHandlers;
using NosCore.GameObject.Services.Act4RaidService;
using NosCore.GameObject.Services.FactionWarService;
using NosCore.GameObject.Services.MailService;
using NosCore.GameObject.Services.SaveService;
using NosCore.Tests.Shared;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NosCore.WebApi.Tests
{
    [TestClass]
    public class WorldServerTests
    {
        [TestMethod]
        [DataRow(false, false)]
        [DataRow(false, true)]
        [DataRow(true, false)]
        [DataRow(true, true)]
        public async Task ADeferredRefundRequiresTheOriginalCharactersSave(bool retried, bool finalSave)
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync();
            session.Account.PlaySessionId = Guid.NewGuid();
            var save = world.Freeze<Mock<ISaveService>>();
            var parcels = world.Create<IParcelPostService>();
            world.Inject(parcels);
            using var server = world.Create<WorldServer.WorldServer>();
            var reward = world.GenerateItemProvider().Create(1012, 1);
            var map = world.GetBaseMap(1);
            save.Setup(s => s.SaveAsync(session, It.IsAny<Func<Task<bool>>>()))
                .Returns(async (ClientSession _, Func<Task<bool>> store) =>
                {
                    await map.Executor.RunAsync(() => parcels.RefundAsync(session.Character, reward, 1));
                    return await store();
                });
            await parcels.SendAsync(session.Character, reward, 1);
            Assert.AreEqual(1, parcels.Held.Count);

            if (retried)
            {
                save.Setup(s => s.SaveAsync(session, It.IsAny<Func<Task<bool>>>())).ReturnsAsync(false);
                await parcels.RetryAsync();
                Assert.AreEqual(1, parcels.Held.Count);
            }

            save.Setup(s => s.SaveAsync(session)).ReturnsAsync(finalSave);
            var armed = world.Clock.ArmedTimers;
            var leaving = world.Create<SaveDisconnectHandler>().HandleDisconnectAsync(session);
            if (!finalSave)
            {
                foreach (var seconds in new[] { 1, 2, 4 })
                {
                    await world.Clock.WhenArmedAsync(armed).WaitAsync(TimeSpan.FromSeconds(5));
                    world.Clock.AdvanceSeconds(seconds);
                }
            }

            await leaving.WaitAsync(TimeSpan.FromSeconds(5));
            world.SessionRegistry.Unregister(session.ConnectedChannel.Id);
            await server.StopAsync(CancellationToken.None);
            await parcels.RetryAsync();

            Assert.AreEqual(finalSave ? 2 : 1, (await world.MailDao.LoadAllAsync()).Count());
        }

        [TestMethod]
        public async Task ABlockedParcelCannotCostTheWorldItsFactionStateOrRaidWinsAtShutdown()
        {
            var world = await TestWorld.CreateAsync();
            var faction = world.Freeze<Mock<IFactionWarService>>();
            var raids = world.Freeze<Mock<IAct4RaidService>>();
            var retrying = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var stored = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            world.Freeze<Mock<IParcelPostService>>().Setup(s => s.RetryAsync(true))
                .Callback(() => retrying.SetResult()).Returns(stored.Task);
            using var server = world.Create<WorldServer.WorldServer>();
            using var stopping = new CancellationTokenSource();

            var stop = server.StopAsync(stopping.Token);
            try
            {
                await retrying.Task.WaitAsync(TimeSpan.FromSeconds(5));
                await stopping.CancelAsync();
                await Assert.ThrowsAsync<OperationCanceledException>(() => stop.WaitAsync(TimeSpan.FromSeconds(5)));
                faction.Verify(s => s.SaveAsync(), Times.Once);
                raids.Verify(s => s.StoreWinsAsync(), Times.Once);
            }
            finally
            {
                stored.SetResult();
            }
        }

        [TestMethod]
        public async Task StoppingDoesNotSendARefundWhoseCharacterSaveFailed()
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync();
            var save = world.Freeze<Mock<ISaveService>>();
            save.Setup(s => s.SaveAsync(session, It.IsAny<Func<Task<bool>>>())).ReturnsAsync(false);
            var parcels = world.Create<IParcelPostService>();
            world.Inject(parcels);
            using var server = world.Create<WorldServer.WorldServer>();

            await parcels.RefundAsync(session.Character, world.GenerateItemProvider().Create(1012, 5), 5);
            Assert.AreEqual(1, parcels.Held.Count);
            world.SessionRegistry.Unregister(session.ConnectedChannel.Id);
            await server.StopAsync(CancellationToken.None);
            await parcels.RetryAsync();

            Assert.IsEmpty(await world.MailDao.LoadAllAsync());
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task StoppingBeforeTheNextRetryStoresTheRefundThatWaitedForAnotherSave(bool factionSaveFails)
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync();
            session.Account.PlaySessionId = Guid.NewGuid();
            var save = world.Freeze<Mock<ISaveService>>();
            var mail = world.Freeze<Mock<IMailHub>>();
            mail.Setup(h => h.ShowStoredMailAsync(It.IsAny<long>())).ReturnsAsync(true);
            var parcels = world.Create<IParcelPostService>();
            world.Inject(parcels);
            if (factionSaveFails)
            {
                world.Freeze<Mock<IFactionWarService>>().Setup(s => s.SaveAsync()).ThrowsAsync(new InvalidOperationException());
            }

            using var server = world.Create<WorldServer.WorldServer>();
            var reward = world.GenerateItemProvider().Create(1012, 1);
            var map = world.GetBaseMap(1);
            save.Setup(s => s.SaveAsync(session, It.IsAny<Func<Task<bool>>>()))
                .Returns(async (ClientSession _, Func<Task<bool>> store) =>
                {
                    await map.Executor.RunAsync(() => parcels.RefundAsync(session.Character, reward, 1));
                    return await store();
                });

            await parcels.SendAsync(session.Character, reward, 1);
            Assert.AreEqual(1, parcels.Held.Count);
            save.Setup(s => s.SaveAsync(session)).ReturnsAsync(true);
            await world.Create<SaveDisconnectHandler>().HandleDisconnectAsync(session);
            world.SessionRegistry.Unregister(session.ConnectedChannel.Id);
            if (factionSaveFails)
            {
                await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => server.StopAsync(CancellationToken.None));
            }
            else
            {
                await server.StopAsync(CancellationToken.None);
            }

            Assert.IsEmpty(parcels.Held);
            var stored = (await world.MailDao.LoadAllAsync()).ToList();
            Assert.AreEqual(2, stored.Count);
            Assert.IsTrue(stored.All(m => m.BoxNumber == null));
            mail.Verify(h => h.ShowStoredMailAsync(It.IsAny<long>()), Times.Once);
        }
    }
}
