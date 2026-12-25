//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class BuffLineTests
    {
        private static readonly CardDto Card = new() { CardId = 684, Duration = 100 };

        private TestWorld World;
        private ClientSession _session;
        private BuffService _buffs;
        private Mock<ICardCatalog> _cards;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _cards = World.Freeze<Mock<ICardCatalog>>();
            _buffs = World.Create<BuffService>();
        }

        [TestMethod]
        public async Task ACardLandingIsAnnouncedToItsBearer()
        {
            await _buffs.ApplyAsync(_session.Character, Card, [], null);

            PacketAssert.AreEqual(Line(Game18NConstString.UnderEffect), Lines().Single());
        }

        [TestMethod]
        public async Task ACardAppliedAgainWhileItRunsIsNotAnnouncedAgain()
        {
            await _buffs.ApplyAsync(_session.Character, Card, [], null);
            _session.LastPackets.Clear();

            await _buffs.ApplyAsync(_session.Character, Card, [], null);

            Assert.AreEqual(0, Lines().Count);
        }

        [TestMethod]
        public async Task ACardRunningOutIsAnnouncedToItsBearer()
        {
            await _buffs.ApplyAsync(_session.Character, Card, [], null);
            _session.LastPackets.Clear();

            World.Clock.Advance(Duration.FromSeconds(10));
            await _buffs.TickAsync(_session.Character);

            PacketAssert.AreEqual(Line(Game18NConstString.LostSideEffect), Lines().Single());
        }

        [TestMethod]
        public async Task ACardTakenOffIsAnnouncedToItsBearer()
        {
            await _buffs.ApplyAsync(_session.Character, Card, [], null);
            _session.LastPackets.Clear();

            await _buffs.RemoveAsync(_session.Character, Card.CardId);

            PacketAssert.AreEqual(Line(Game18NConstString.LostSideEffect), Lines().Single());
        }

        [TestMethod]
        public async Task ACardWithNoEndShowsItsIconUntilItIsTakenOff()
        {
            var endless = new CardDto { CardId = 635, Duration = 0 };

            await _buffs.ApplyAsync(_session.Character, endless, [], null);

            PacketAssert.AreEqual(new VbPacket { CardId = 635, IsActivated = true },
                _session.LastPackets.OfType<VbPacket>().Single());

            _session.LastPackets.Clear();
            await _buffs.RemoveAsync(_session.Character, endless.CardId);

            PacketAssert.AreEqual(new VbPacket { CardId = 635, IsActivated = false, RemainingTime = 0 },
                _session.LastPackets.OfType<VbPacket>().Single());
            Assert.AreEqual(0, Lines().Count);
        }

        [TestMethod]
        public async Task ACardWithAnEndHasItsIconInBfAlone()
        {
            await _buffs.ApplyAsync(_session.Character, Card, [], null);

            Assert.AreEqual(0, _session.LastPackets.OfType<VbPacket>().Count());
        }

        [TestMethod]
        public async Task CardsClearedByADeathGoWithoutALine()
        {
            await _buffs.ApplyAsync(_session.Character, Card, [], null);
            _session.LastPackets.Clear();

            await _buffs.ClearAsync(_session.Character);

            Assert.AreEqual(0, Lines().Count);
        }

        [TestMethod]
        public async Task ACardMakingWayForOneOfItsGroupIsAnnouncedAsLifted()
        {
            var held = new CardDto { CardId = 374, GroupId = 428, Duration = 100 };
            _cards.Setup(c => c.GetCard(held.CardId)).Returns(held);
            await _buffs.ApplyAsync(_session.Character, held, [], null);
            _session.LastPackets.Clear();

            await _buffs.ApplyAsync(_session.Character, new CardDto { CardId = 394, GroupId = 428, Duration = 100 }, [], null);

            CollectionAssert.AreEqual(new[] { Game18NConstString.BuffLifted, Game18NConstString.UnderEffect },
                Lines().Select(l => l.Message).ToArray());
        }

        [TestMethod]
        [DataRow(BuffType.Bad, SayColorType.Yellow)]
        [DataRow(BuffType.Good, SayColorType.WhiteTimeout)]
        public async Task ACardCuredOrDispelledIsAnnouncedAsLifted(BuffType type, SayColorType color)
        {
            var card = new CardDto { CardId = Card.CardId, Duration = 100, BuffType = type, Level = 2 };
            _cards.Setup(c => c.GetCard(card.CardId)).Returns(card);
            await _buffs.ApplyAsync(_session.Character, card, [], null);
            _session.LastPackets.Clear();

            await _buffs.RemoveUpToLevelAsync(_session.Character, type, 3);

            var line = Lines().Single();
            Assert.AreEqual((Game18NConstString.BuffLifted, color), (line.Message, line.Type));
        }

        [TestMethod]
        public async Task ATimedBonusRunningOutSaysSoBeforeItsIconGoes()
        {
            await _buffs.ApplyStaticAsync(_session.Character, Card, [], Duration.FromMinutes(1));
            _session.LastPackets.Clear();

            World.Clock.Advance(Duration.FromMinutes(2));
            await _buffs.TickAsync(_session.Character);

            PacketAssert.AreEqual(_session.Character.GenerateSayi(SayColorType.Red, Game18NConstString.EffectTimedOut), Lines().Single());
            var sent = _session.LastPackets.ToList();
            Assert.IsTrue(sent.IndexOf(Lines().Single()) < sent.FindIndex(p => p is VbPacket));
        }

        [TestMethod]
        public async Task SideEffectsStartingAfterTheDelayAreAnnouncedToTheBearer()
        {
            var delayed = new CardDto { CardId = Card.CardId, Duration = 200, Delay = 100 };
            BCardDto[] bCards =
            [
                new() { CardId = Card.CardId, Type = BCardType.CardType.Target, SubType = 12, FirstData = 10 },
                new() { CardId = Card.CardId, Type = BCardType.CardType.HealingBurningAndCasting, SubType = 12, FirstData = 5, IsSideEffect = true },
            ];
            await _buffs.ApplyAsync(_session.Character, delayed, bCards, null);
            _session.LastPackets.Clear();

            World.Clock.Advance(Duration.FromSeconds(9));
            await _buffs.TickAsync(_session.Character);
            Assert.AreEqual(0, Lines().Count);

            World.Clock.Advance(Duration.FromSeconds(1));
            await _buffs.TickAsync(_session.Character);

            PacketAssert.AreEqual(Line(Game18NConstString.SideEffectStarted), Lines().Single());
        }

        private List<SayiPacket> Lines() =>
            _session.LastPackets.OfType<SayiPacket>().ToList();

        private SayiPacket Line(Game18NConstString message) => new()
        {
            VisualType = VisualType.Player,
            VisualId = _session.Character.CharacterId,
            Type = SayColorType.WhiteTimeout,
            Message = message,
            ArgumentType = 3,
            Game18NArguments = { Card.CardId.ToString() },
        };
    }
}
