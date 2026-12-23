//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.Battle;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.Packets.ServerPackets.Player;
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
        private const short DruidMorph = 42;
        private const short BearMorph = 43;
        private const byte DruidClass = 70;
        private const byte BearClass = 71;
        private const short BasicAttack = 0;
        private const short FlameBear = 4;
        private const short FlameLeopard = 5;
        private const short BrownBearSkin = 6;
        private const short ClawSwipe = 8;
        private const short Druid = 21;
        private const int LeopardLook = 1002720;
        private static readonly short[] AllSkills = [BasicAttack, FlameBear, FlameLeopard, BrownBearSkin, ClawSwipe, Druid];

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
            World.Freeze<Mock<INpcCombatCatalog>>().Setup(c => c.GetSkillBCards(It.IsAny<short>()))
                .Returns<short>(vnum => vnum switch
                {
                    FlameBear => [Effect(BCardEffect.BuffChanceCausing, 100, BrownBearEnergy)],
                    FlameLeopard => [Effect(BCardEffect.BuffChanceCausing, 100, RedLeopardEnergy)],
                    Druid => [Effect(BCardEffect.SummonSkillTransformBackIntoDruid, 1)],
                    _ => [],
                });
            _session.Character.Transform();
            _session.Character.Morph = DruidMorph;
            foreach (var castId in AllSkills)
            {
                _session.Character.Skills[castId] = new CharacterSkill
                {
                    SkillVNum = castId,
                    Skill = new SkillDto { SkillVNum = castId, CastId = castId, SkillType = 1, Class = castId < ClawSwipe ? DruidClass : BearClass },
                };
            }

            World.UseRealHandlersOf<BCardLandedEvent>();
            World.UseRealHandlersOf<StanceChangedEvent>();
            _buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(_buffs);
            _lines[RedLeopardEnergy] = [Effect(BCardEffect.TransformChance, 100, 2720)];
            await ApplyAsync(OtherBuff);
            await TurnIntoABearAsync();
        }

        private Task ApplyAsync(short id, params BCardDto[] lines)
        {
            var card = new CardDto { CardId = id, BuffType = BuffType.Good, Level = 1, Duration = 600 };
            _cards[id] = card;
            _lines[id] = lines.ToList();
            return _buffs.ApplyAsync(_session.Character, card, lines, null);
        }

        private static BCardDto Effect(BCardEffect effect, int first = 0, int second = 0) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second };

        private short[] Active() => _buffs.GetActiveBuffs(_session.Character).Select(b => b.CardId).OrderBy(i => i).ToArray();

        [TestMethod]
        public async Task TurningBackIntoADruidTakesOffTheCardThatHoldsTheBearForm()
        {
            await TurnBackIntoADruidAsync();

            CollectionAssert.AreEqual(new[] { OtherBuff }, Active());
        }

        [TestMethod]
        public async Task TheMapSeesTheBearAndThenTheDruidAgain()
        {
            Assert.AreEqual(BearMorph, LastLook());

            await TurnBackIntoADruidAsync();

            Assert.AreEqual(DruidMorph, LastLook());
        }

        [TestMethod]
        public async Task EachFormCastsItsOwnSkills()
        {
            CollectionAssert.AreEqual(new[] { FlameBear, BrownBearSkin }, Refused());

            await TurnBackIntoADruidAsync();

            CollectionAssert.AreEqual(new[] { ClawSwipe, Druid }, Refused());
        }

        [TestMethod]
        public async Task ABearThatTurnsIntoALeopardKeepsTheBearsCard()
        {
            await TurnIntoALeopardAsync();

            Assert.AreEqual(LeopardLook, LastLook());
            CollectionAssert.AreEqual(new[] { BrownBearEnergy, RedLeopardEnergy, OtherBuff }, Active());
        }

        [TestMethod]
        public async Task ALeopardThatTurnsIntoABearLosesTheLeopardsCard()
        {
            await TurnIntoALeopardAsync();

            await TurnIntoABearAsync();

            Assert.AreEqual(BearMorph, LastLook());
            CollectionAssert.AreEqual(new[] { BrownBearEnergy, OtherBuff }, Active());
        }

        [TestMethod]
        public async Task ALeopardTurnsBackIntoADruid()
        {
            await TurnIntoALeopardAsync();
            CollectionAssert.AreEqual(new[] { ClawSwipe }, Refused());

            await TurnBackIntoADruidAsync();

            Assert.AreEqual(DruidMorph, LastLook());
            CollectionAssert.AreEqual(new[] { OtherBuff }, Active());
        }

        private async Task TurnIntoABearAsync()
        {
            await _buffs.InflictCardsAsync(_session.Character, null, [Effect(BCardEffect.SummonSkillTransformIntoBrownBear)]);
            await ApplyAsync(BrownBearEnergy, Effect(BCardEffect.SummonSkillTransformIntoBrownBear));
        }

        private Task TurnIntoALeopardAsync() => ApplyAsync(RedLeopardEnergy, [.. _lines[RedLeopardEnergy]]);

        private Task TurnBackIntoADruidAsync() =>
            _buffs.InflictCardsAsync(_session.Character, null, [Effect(BCardEffect.SummonSkillTransformBackIntoDruid, 1)]);

        private int LastLook() => _session.Character.MapInstance.LastPackets.OfType<CModePacket>().Last().Morph;

        private short[] Refused()
        {
            var service = World.Create<StanceService>();
            return AllSkills.Where(castId => service.Refuses(_session.Character, castId)).ToArray();
        }
    }
}
