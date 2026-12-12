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
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class BuffShadowTests
    {
        private static readonly CardDto Shadow = new() { CardId = 93, Duration = 100 };
        private static readonly BCardDto[] ShadowLines =
        [
            new() { Type = BCardType.CardType.SpecialEffects, SubType = 51, FirstData = 3, SecondData = 150, CardId = 93 },
        ];

        private TestWorld World;
        private ClientSession _session;
        private MapInstance _map;
        private BuffService _buffs;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _map = _session.Character.MapInstance;
            World.Freeze<Mock<IGameEventDispatcher>>();
            _buffs = World.Create<BuffService>();
        }

        [TestMethod]
        public async Task AShadowCardDrawsTheAfterimagesForTheMap()
        {
            _map.LastPackets.Clear();

            await _buffs.ApplyAsync(_session.Character, Shadow, ShadowLines, null);

            PacketAssert.AreEqual(Guri(3), _map.LastPackets.OfType<GuriPacket>().Single());
        }

        [TestMethod]
        public async Task TheAfterimagesGoWhenTheCardEnds()
        {
            await _buffs.ApplyAsync(_session.Character, Shadow, ShadowLines, null);
            _map.LastPackets.Clear();

            World.Clock.Advance(Duration.FromSeconds(11));
            await _buffs.TickAsync(_session.Character);

            PacketAssert.AreEqual(Guri(0), _map.LastPackets.OfType<GuriPacket>().Single());
        }

        [TestMethod]
        public async Task AShadowAmongASideEffectsComesWithThem()
        {
            var plating = new CardDto { CardId = 525, Duration = 120, Delay = 1 };
            BCardDto[] lines = [new() { Type = BCardType.CardType.SpecialEffects, SubType = 51, FirstData = 2, SecondData = 70, CardId = 525, IsSideEffect = true }];
            await _buffs.ApplyAsync(_session.Character, plating, lines, null);
            Assert.IsFalse(_map.LastPackets.OfType<GuriPacket>().Any());

            World.Clock.Advance(Duration.FromSeconds(1));
            await _buffs.TickAsync(_session.Character);

            PacketAssert.AreEqual(Guri(2, 70), _map.LastPackets.OfType<GuriPacket>().Single());
        }

        [TestMethod]
        public async Task ACardWithoutAShadowDrawsNone()
        {
            _map.LastPackets.Clear();

            await _buffs.ApplyAsync(_session.Character, new CardDto { CardId = 56, Duration = 100 }, [], null);

            Assert.IsFalse(_map.LastPackets.OfType<GuriPacket>().Any());
        }

        [TestMethod]
        public async Task AClientThatStartsSeeingTheBearerGetsTheAfterimages()
        {
            await _buffs.ApplyAsync(_session.Character, Shadow, ShadowLines, null);

            var shadows = _session.Character.GenerateShadows(World.Clock.GetCurrentInstant()).ToList();

            PacketAssert.AreEqual(Guri(3), shadows.Single());
        }

        private GuriPacket Guri(uint count, uint length = 150) => new()
        {
            Type = GuriPacketType.Shadow,
            Argument = (uint)VisualType.Player,
            EntityId = _session.Character.VisualId,
            Value = count,
            SecondValue = length,
        };
    }
}
