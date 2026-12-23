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
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.BattleService
{
    // The skill of cast id 7 brings card 676, whose line 89/11 is the dragon stance; the one of cast id 16 leaves it.
    [TestClass]
    public class StanceTests
    {
        private const short Transformation = 676;
        private const short HaetaeMorph = 29;
        private const short DragonMorph = 30;
        private const short BasicAttack = 0;
        private const short HaetaeSkill = 3;
        private const short IntoTheDragon = 7;
        private const short DragonSkill = 12;
        private const short BackToHaetae = 16;

        private TestWorld World;
        private ClientSession _session;
        private BuffService _buffs;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _session.Character.Transform();
            _session.Character.Morph = HaetaeMorph;
            foreach (var castId in new[] { BasicAttack, HaetaeSkill, IntoTheDragon, DragonSkill, BackToHaetae })
            {
                var vnum = (short)(1500 + castId);
                _session.Character.Skills[vnum] = new CharacterSkill
                {
                    SkillVNum = vnum,
                    Skill = new SkillDto { SkillVNum = vnum, CastId = castId, SkillType = 1, Class = 60 },
                };
            }

            var cards = World.Freeze<Mock<ICardCatalog>>();
            cards.Setup(c => c.GetCard(Transformation)).Returns(Card);
            cards.Setup(c => c.GetCardBCards(It.IsAny<short>())).Returns<short>(id => id == Transformation ? [Line(BCardEffect.DragonStance)] : []);
            World.Freeze<Mock<INpcCombatCatalog>>().Setup(c => c.GetSkillBCards(It.IsAny<short>()))
                .Returns<short>(vnum => vnum == 1500 + IntoTheDragon ? [Line(BCardEffect.BuffChanceCausing, 100, Transformation)] : []);
            World.UseRealHandlersOf<BCardLandedEvent>();
            World.UseRealHandlersOf<StanceChangedEvent>();
            _buffs = World.Create<BuffService>();
            World.Inject<IBuffService>(_buffs);
        }

        [TestMethod]
        public async Task TheDragonStanceShowsTheDragon()
        {
            await new Spec("The card of the dragon stance shows its bearer as a dragon to the map")
                .WhenAsync(TheDragonStanceBegins)
                .Then(TheMapShouldLastSeeMorph_, DragonMorph)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheHaetaeStanceShowsTheCardsOwnLook()
        {
            await new Spec("Leaving the dragon stance takes its card off and shows the specialist's own look, with the effect of a transformation")
                .GivenAsync(TheDragonStanceBegins)
                .WhenAsync(TheHaetaeStanceBegins)
                .Then(TheMapShouldLastSeeMorph_, HaetaeMorph)
                .And(TheTransformationEffectShouldPlay)
                .And(ThePlayerShouldBearNoCard)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheDragonStanceEndsWithItsCard()
        {
            await new Spec("The dragon stance is over once its card runs out")
                .GivenAsync(TheDragonStanceBegins)
                .WhenAsync(TheCardRunsOut)
                .Then(TheMapShouldLastSeeMorph_, HaetaeMorph)
                .ExecuteAsync();
        }

        [TestMethod]
        public void TheHaetaeStanceCastsItsOwnSkills()
        {
            new Spec("Out of the dragon stance, only the skills up to the one that opens it can be cast")
                .Then(OnlyTheseShouldBeRefused_, new[] { DragonSkill, BackToHaetae })
                .Execute();
        }

        [TestMethod]
        public async Task TheDragonStanceCastsItsOwnSkills()
        {
            await new Spec("In the dragon stance, only the basic attack and the skills after the one that opened it can be cast")
                .WhenAsync(TheDragonStanceBegins)
                .Then(OnlyTheseShouldBeRefused_, new[] { HaetaeSkill, IntoTheDragon })
                .ExecuteAsync();
        }

        private static CardDto Card => new() { CardId = Transformation, BuffType = BuffType.Good, Level = 1, Duration = 1800 };

        private static BCardDto Line(BCardEffect effect, int first = 0, int second = 0) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second };

        private Task TheDragonStanceBegins() =>
            _buffs.ApplyAsync(_session.Character, Card, [Line(BCardEffect.DragonStance)], null);

        private Task TheHaetaeStanceBegins() =>
            _buffs.InflictCardsAsync(_session.Character, null, [Line(BCardEffect.HaetaeStance, 1)]);

        private Task TheCardRunsOut()
        {
            World.Clock.Advance(Duration.FromSeconds(181));
            return _buffs.TickAsync(_session.Character);
        }

        private void TheMapShouldLastSeeMorph_(short morph) =>
            Assert.AreEqual(morph, _session.Character.MapInstance.LastPackets.OfType<CModePacket>().Last().Morph);

        private void TheTransformationEffectShouldPlay() =>
            Assert.IsTrue(_session.Character.MapInstance.LastPackets.OfType<EffectPacket>().Any(e => e.Id == 196));

        private void ThePlayerShouldBearNoCard() => Assert.AreEqual(0, _buffs.GetActiveBuffs(_session.Character).Count());

        private void OnlyTheseShouldBeRefused_(short[] refused)
        {
            var service = World.Create<StanceService>();
            CollectionAssert.AreEqual(refused, new[] { BasicAttack, HaetaeSkill, IntoTheDragon, DragonSkill, BackToHaetae }
                .Where(castId => service.Refuses(_session.Character, castId)).ToArray());
        }
    }
}
