//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class CardSideEffectTests
    {
        private static readonly CardDto DeadlyPoison = new() { CardId = 25, BuffType = BuffType.Bad, Duration = 200, Delay = 100 };

        private static readonly CardDto PowerOfTheVolcano = new() { CardId = 512, BuffType = BuffType.Good, Duration = 2400, Delay = 4 };

        private TestWorld World;
        private ClientSession _session;
        private BuffService _buffs;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _buffs = World.Create<BuffService>();
        }

        private static BCardDto[] DeadlyPoisonBCards() =>
        [
            new() { CardId = 25, Type = BCardType.CardType.Target, SubType = 12, FirstData = 10 },
            new() { CardId = 25, Type = BCardType.CardType.HealingBurningAndCasting, SubType = 12, FirstData = 5, IsLevelScaled = true, IsSideEffect = true },
        ];

        private static BCardDto[] PowerOfTheVolcanoBCards() =>
        [
            new() { CardId = 512, Type = BCardType.CardType.FairyElementAndFishing, SubType = 11, FirstData = 10, IsSideEffect = true },
        ];

        private BuffInstance Buff() => _buffs.GetActiveBuffs(_session.Character).Single(b => b.CardId == 25);

        [TestMethod]
        public async Task ASideEffectWaitsForTheCardsDelay()
        {
            var character = _session.Character;
            character.Hp = character.MaxHp;
            await _buffs.ApplyAsync(character, DeadlyPoison, DeadlyPoisonBCards(), null);

            World.Clock.Advance(Duration.FromSeconds(9));
            await _buffs.TickAsync(character);

            Assert.AreEqual(character.MaxHp, character.Hp);
            Assert.AreEqual(1, Buff().BCards.Count);
        }

        [TestMethod]
        public async Task AOneOffSideEffectLandsOnceWhenTheDelayEnds()
        {
            var character = _session.Character;
            character.Hp = character.MaxHp;
            await _buffs.ApplyAsync(character, DeadlyPoison, DeadlyPoisonBCards(), null);

            World.Clock.Advance(Duration.FromSeconds(10));
            await _buffs.TickAsync(character);
            World.Clock.Advance(Duration.FromSeconds(4));
            await _buffs.TickAsync(character);

            Assert.AreEqual(character.MaxHp - character.Level * 5, character.Hp);
            Assert.AreEqual(2, Buff().BCards.Count);
        }

        [TestMethod]
        public async Task ASideEffectDueJustBeforeTheCardEndsStillLands()
        {
            var character = _session.Character;
            character.Hp = character.MaxHp;
            await _buffs.ApplyAsync(character, new CardDto { CardId = 25, Duration = 102, Delay = 100 }, DeadlyPoisonBCards(), null);

            World.Clock.Advance(Duration.FromMilliseconds(9900));
            await _buffs.TickAsync(character);
            World.Clock.Advance(Duration.FromMilliseconds(400));
            await _buffs.TickAsync(character);

            Assert.AreEqual(character.MaxHp - character.Level * 5, character.Hp);
            Assert.IsEmpty(_buffs.GetActiveBuffs(character));
        }

        [TestMethod]
        public async Task SideEffectsOfACardWithoutDelayStartAtOnce()
        {
            await _buffs.ApplyAsync(_session.Character, new CardDto { CardId = 25, Duration = 200 }, DeadlyPoisonBCards(), null);

            Assert.AreEqual(2, Buff().BCards.Count);
        }

        [TestMethod]
        public async Task ALastingSideEffectRunsOnWhenItsCardIsAppliedAgain()
        {
            var character = _session.Character;
            await _buffs.ApplyAsync(character, PowerOfTheVolcano, PowerOfTheVolcanoBCards(), null);
            World.Clock.Advance(Duration.FromMilliseconds(500));
            await _buffs.TickAsync(character);
            World.Clock.Advance(Duration.FromSeconds(10));
            _session.LastPackets.Clear();

            await _buffs.ApplyAsync(character, PowerOfTheVolcano, PowerOfTheVolcanoBCards(), null);
            var refreshed = _buffs.GetActiveBuffs(character).Single();
            World.Clock.Advance(Duration.FromMilliseconds(500));
            await _buffs.TickAsync(character);

            Assert.IsEmpty(refreshed.PendingSideEffects);
            Assert.AreEqual(1, refreshed.BCards.Count);
            Assert.IsEmpty(_session.LastPackets.OfType<PairyPacket>());
            Assert.IsEmpty(_session.LastPackets.OfType<SayiPacket>());
        }

        [TestMethod]
        public async Task AOneOffSideEffectWaitsAgainWhenItsCardIsAppliedAgain()
        {
            var character = _session.Character;
            character.Hp = character.MaxHp;
            await _buffs.ApplyAsync(character, DeadlyPoison, DeadlyPoisonBCards(), null);
            World.Clock.Advance(Duration.FromSeconds(10));
            await _buffs.TickAsync(character);

            await _buffs.ApplyAsync(character, DeadlyPoison, DeadlyPoisonBCards(), null);

            Assert.AreEqual(1, Buff().PendingSideEffects.Count);
        }
    }
}
