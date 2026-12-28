//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Networking.ClientSession;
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
        public async Task StoppingDoesNotSendARefundWhoseCharacterSaveFailed()
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync();
            var save = world.Freeze<Mock<ISaveService>>();
            save.Setup(s => s.SaveAsync(session, It.IsAny<Func<Task<bool>>>())).ReturnsAsync(false);
            var parcels = world.Create<IParcelPostService>();
            world.Inject(parcels);
            using var server = world.Create<WorldServer.WorldServer>();

            await parcels.SendAsync(session.Character, world.GenerateItemProvider().Create(1012, 5), 5);
            Assert.AreEqual(1, parcels.Held.Count);
            world.SessionRegistry.Unregister(session.ConnectedChannel.Id);
            await server.StopAsync(CancellationToken.None);

            Assert.IsEmpty(await world.MailDao.LoadAllAsync());
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task StoppingBeforeTheNextRetryStoresTheParcelThatWaitedForAnotherSave(bool factionSaveFails)
        {
            var world = await TestWorld.CreateAsync();
            var session = await world.CreateSessionAsync();
            session.Account.PlaySessionId = Guid.NewGuid();
            var save = world.Freeze<Mock<ISaveService>>();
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
                    await map.Executor.RunAsync(() => parcels.SendAsync(session.Character, reward, 1));
                    return await store();
                });

            await parcels.SendAsync(session.Character, reward, 1);
            Assert.AreEqual(1, parcels.Held.Count);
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
            Assert.AreEqual(2, (await world.MailDao.LoadAllAsync()).Count());
        }
    }
}
