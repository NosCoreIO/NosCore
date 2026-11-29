//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.TalentArenaService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Nrun
{
    [TestClass]
    public class ArenaSpectatorHandlerTests
    {
        private TestWorld World;
        private ClientSession _session;
        private Mock<ITalentArenaService> _arena;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _arena = World.Freeze<Mock<ITalentArenaService>>();
        }

        [TestMethod]
        public async Task WatchingTheArenaOfTalentsPicksATalentsMatch()
        {
            await new Spec("Asking to watch the Arena of Talents only looks among its matches")
                .WhenAsync(ThePlayerAsksToWatchTheArenaOfTalentsAsync)
                .Then(ThePlayerShouldBeTakenToAMatchOf_, ArenaKind.Talents)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task WatchingTheArenaOfMastersPicksAMastersMatch()
        {
            await new Spec("Asking to watch the Arena of Masters only looks among its matches")
                .WhenAsync(ThePlayerAsksToWatchTheArenaOfMastersAsync)
                .Then(ThePlayerShouldBeTakenToAMatchOf_, ArenaKind.Masters)
                .ExecuteAsync();
        }

        private Task ThePlayerAsksToWatchTheArenaOfTalentsAsync() =>
            World.Create<TalentArenaSpectatorHandler>().HandleAsync(_session, null,
                new NrunPacket { Runner = NrunRunnerType.ArenaEnterAsSpectatorTalent });

        private Task ThePlayerAsksToWatchTheArenaOfMastersAsync() =>
            World.Create<MasterArenaSpectatorHandler>().HandleAsync(_session, null,
                new NrunPacket { Runner = NrunRunnerType.ArenaEnterAsSpectatorMaster });

        private void ThePlayerShouldBeTakenToAMatchOf_(ArenaKind kind) =>
            _arena.Verify(a => a.WatchAsync(_session, kind), Times.Once);
    }
}
