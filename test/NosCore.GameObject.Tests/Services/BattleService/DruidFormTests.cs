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
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    [TestClass]
    public class DruidFormTests
    {
        private const short BrownBearEnergy = 1;
        private const short RedLeopardEnergy = 2;
        private const short OtherBuff = 3;

        private TestWorld World;
        private ClientSession _session;
        private BuffService _buffs;
        private readonly Dictionary<short, CardDto> _cards = new();
        private readonly Dictionary<short, List<BCardDto>> _lines = new();

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            var catalog = World.Freeze<Mock<ICardCatalog>>();
            catalog.Setup(c => c.GetCard(It.IsAny<short>())).Returns((short id) => _cards.GetValueOrDefault(id));
            catalog.Setup(c => c.GetCardBCards(It.IsAny<short>())).Returns((short id) => _lines.GetValueOrDefault(id) ?? []);
            World.UseRealHandlersOf<BCardLandedEvent>();
            _buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(_buffs);
            await ApplyAsync(BrownBearEnergy, Effect(BCardEffect.SummonSkillTransformIntoBrownBear));
            await ApplyAsync(RedLeopardEnergy);
            await ApplyAsync(OtherBuff);
        }

        private Task ApplyAsync(short id, params BCardDto[] lines)
        {
            var card = new CardDto { CardId = id, BuffType = BuffType.Good, Level = 1, Duration = 600 };
            _cards[id] = card;
            _lines[id] = lines.ToList();
            return _buffs.ApplyAsync(_session.Character, card, lines, null);
        }

        private static BCardDto Effect(BCardEffect effect, int first = 0) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = first };

        private short[] Active() => _buffs.GetActiveBuffs(_session.Character).Select(b => b.CardId).OrderBy(i => i).ToArray();

        [TestMethod]
        public async Task TurningBackIntoADruidTakesOffTheCardThatHoldsTheBearForm()
        {
            await _buffs.InflictCardsAsync(_session.Character, null, [Effect(BCardEffect.SummonSkillTransformBackIntoDruid, 1)]);

            CollectionAssert.AreEqual(new[] { RedLeopardEnergy, OtherBuff }, Active());
        }
    }
}
