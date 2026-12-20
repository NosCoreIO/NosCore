//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Collect;
using NosCore.GameObject.Messaging.Handlers.Nrun;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CollectService;
using NosCore.GameObject.Services.NpcDialogService;
using NosCore.GameObject.Services.ProductionService;
using NosCore.Packets.ClientPackets.Npcs;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD.Steps;

namespace NosCore.GameObject.Tests.Messaging.Handlers.Nrun
{
    [TestClass]
    public class NpcWindowHandlerTests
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

        private NrunPacket Run(NrunRunnerType runner) => new()
        {
            Runner = runner,
            Type = 0,
            VisualType = VisualType.Npc,
            VisualId = _npc.VisualId,
        };

        [TestMethod]
        public async Task TheBazaarClerkOpensTheBazaarWindow()
        {
            var dialogs = World.Freeze<Mock<INpcDialogService>>();

            var character = _session.Character;

            await World.Create<BazaarHandler>().HandleAsync(_session, _npc, Run(NrunRunnerType.OpenNosBazaar));

            dialogs.Verify(d => d.Open(character, _npc, NpcDialogWindow.Bazaar), Times.Once);
            PacketAssert.AreEqual(new WopenPacket { Type = WindowType.NosBazaar, Argument = 0, Argument2 = 0, Argument3 = null },
                _session.LastPackets.OfType<WopenPacket>().Single());
        }

        [TestMethod]
        public async Task TheBazaarWindowShowsAMedalsKindAndHoursLeft()
        {
            _session.Character.StaticBonusList.Add(new StaticBonusDto
            {
                CharacterId = _session.Character.CharacterId,
                StaticBonusType = StaticBonusType.BazaarMedalGold,
                DateEnd = World.Clock.GetCurrentInstant().Plus(Duration.FromHours(30)),
            });

            await World.Create<BazaarHandler>().HandleAsync(_session, _npc, Run(NrunRunnerType.OpenNosBazaar));

            PacketAssert.AreEqual(new WopenPacket { Type = WindowType.NosBazaar, Argument = (byte)MedalType.Gold, Argument2 = 30, Argument3 = null },
                _session.LastPackets.OfType<WopenPacket>().Single());
        }

        [TestMethod]
        public async Task OnlyANpcOpensTheBazaar()
        {
            var dialogs = World.Freeze<Mock<INpcDialogService>>();

            await World.Create<BazaarHandler>().HandleAsync(_session, null, Run(NrunRunnerType.OpenNosBazaar));

            dialogs.VerifyNoOtherCalls();
            Assert.IsFalse(_session.LastPackets.OfType<WopenPacket>().Any());
        }

        [TestMethod]
        public async Task TheProductionNpcOpensItsProductionList()
        {
            var production = World.Freeze<Mock<IProductionService>>();

            await World.Create<OpenProductionHandler>().HandleAsync(_session, _npc, Run(NrunRunnerType.OpenProduction));
            await World.Create<OpenProductionHandler>().HandleAsync(_session, null, Run(NrunRunnerType.OpenProduction));

            production.Verify(p => p.OpenAsync(_session, _npc), Times.Once);
            production.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task TalkingToAnNpcStartsCollectingFromIt()
        {
            var collect = World.Freeze<Mock<ICollectService>>();

            var character = _session.Character;

            await World.Create<StartCollectHandler>().Handle(new NpcTalkedEvent(character, _npc));

            collect.Verify(c => c.StartAsync(character, _npc), Times.Once);
        }
    }
}
