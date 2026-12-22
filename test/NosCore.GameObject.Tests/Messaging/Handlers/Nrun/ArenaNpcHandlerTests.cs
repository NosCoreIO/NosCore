//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.RainbowBattleService;
using NosCore.GameObject.Services.TalentArenaService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Arena;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD.Steps;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Nrun
{
    [TestClass]
    public class ArenaNpcHandlerTests
    {
        private TestWorld World;
        private ClientSession _session;
        private NpcComponentBundle _npc;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.WalkTo(1, 1);
            _npc = _session.WithNpcAt(100, 1, 1);
            _session.LastPackets.Clear();
        }

        private Task RunAsync(INrunEventHandler handler, NrunRunnerType runner)
        {
            Assert.IsTrue(handler.Handles(runner));
            Assert.AreEqual(NrunOrigin.DialogLine, handler.Origin);
            return handler.HandleAsync(_session, _npc, new NrunPacket
            {
                Runner = runner,
                Type = 0,
                VisualType = VisualType.Npc,
                VisualId = _npc.VisualId,
            });
        }

        [TestMethod]
        public async Task TheTalentArenaClerkSignsUpForTheTalentArena()
        {
            var arena = World.Freeze<Mock<ITalentArenaService>>();

            await RunAsync(World.Create<TalentArenaRegisterHandler>(), NrunRunnerType.ArenaRegisterTalent);

            arena.Verify(a => a.RegisterAsync(_session, _npc), Times.Once);
            arena.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task TheMasterArenaClerkSignsUpForTheArenaOfMasters()
        {
            var arena = World.Freeze<Mock<ITalentArenaService>>();

            await RunAsync(World.Create<MasterArenaRegisterHandler>(), NrunRunnerType.ArenaRegisterMaster);

            arena.Verify(a => a.RegisterMastersAsync(_session), Times.Once);
            arena.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task TheRainbowBattleClerkSignsUpForTheRainbowBattle()
        {
            var rainbow = World.Freeze<Mock<IRainbowBattleService>>();

            await RunAsync(World.Create<RainbowBattleRegisterHandler>(), NrunRunnerType.RainbowBattleRegistration);

            rainbow.Verify(r => r.RegisterAsync(_session), Times.Once);
            rainbow.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task TheMasterArenaRecordsShowTheRanking()
        {
            var ranking = new TARankPacket();
            World.Freeze<Mock<IMasterArenaRankingService>>().Setup(r => r.GetRankingAsync()).ReturnsAsync(ranking);

            await RunAsync(World.Create<MasterArenaRankingHandler>(), NrunRunnerType.ArenaGetRecordMaster);

            Assert.AreSame(ranking, _session.LastPackets.OfType<TARankPacket>().Single());
        }

        [TestMethod]
        public async Task TheSpectatorChoiceOpensTheMatchList()
        {
            await RunAsync(new TalentArenaSpectatorSelectionHandler(), NrunRunnerType.ArenaEnterAsSpectatorSelection);

            Assert.AreEqual(1, _session.LastPackets.OfType<TawOpenPacket>().Count());
        }
    }
}
