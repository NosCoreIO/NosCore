//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.SkillService;
using NosCore.GameObject.Services.TattooSwitchService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using NosCore.Tests.Shared.BDD;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.TattooSwitchService
{
    [TestClass]
    public class TattooSwitchServiceTests : SpecBase
    {
        private const short BearCast = 40;
        private const short LionCast = 41;

        private static readonly SkillDto SpikyLeather = Tattoo(671, BearCast);
        private static readonly SkillDto Cower = Tattoo(686, BearCast);
        private static readonly SkillDto MalleablePelt = Tattoo(687, BearCast);
        private static readonly SkillDto AttackStance = Tattoo(694, LionCast);
        private static readonly SkillDto LionClaws = Tattoo(695, LionCast);

        private static readonly Item Crystal = Switch(9578, ItemEffectType.LoaSwitchCrystal);
        private static readonly Item Scroll = Switch(9579, ItemEffectType.TattooSwitchScroll);
        private static readonly Item RandomScroll = Switch(9580, ItemEffectType.RandomTattooSwitchScroll);

        private NosCore.GameObject.Services.TattooSwitchService.TattooSwitchService _service;
        private Mock<IRandomProvider> _random;
        private IReadOnlyList<IPacket> _result = Array.Empty<IPacket>();
        private int _nextSlot;

        [TestInitialize]
        public override async Task SetupAsync()
        {
            await base.SetupAsync();
            World.Inject(new List<SkillDto> { SpikyLeather, Cower, MalleablePelt, AttackStance, LionClaws });
            World.UseReal<ISkillService, NosCore.GameObject.Services.SkillService.SkillService>();
            _random = World.Freeze<Mock<IRandomProvider>>();
            _random.Setup(r => r.Next(0, It.IsAny<int>())).Returns(0);
            _service = World.Create<NosCore.GameObject.Services.TattooSwitchService.TattooSwitchService>();
        }

        [TestMethod]
        public async Task ACrystalMovesTheTattooToTheChosenLoaAtItsLevel()
        {
            await new Spec("A Loa Switch Crystal on a +4 bear tattoo gives a lion tattoo at +4 and is used up")
                .GivenAsync(TheCharacterWears_AtLevel_, SpikyLeather, (byte)4)
                .And(TheCharacterHas_, Crystal)
                .WhenAsync(Switching_To_, TattooChangeType.Loa, (short?)LionCast)
                .Then(TheCharacterShouldWear_AtLevel_, AttackStance, (byte)4)
                .And(TheCharacterShouldNotWear_, SpikyLeather)
                .And(TheSwitchedMessageShouldName_, AttackStance.SkillVNum)
                .And(_Left, Crystal, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AScrollGivesThePickedSkillOfTheSameLoa()
        {
            await new Spec("A Tattoo Switch Scroll gives the bear skill picked in its window, at the old level")
                .GivenAsync(TheCharacterWears_AtLevel_, SpikyLeather, (byte)2)
                .And(TheCharacterHas_, Scroll)
                .WhenAsync(Switching_To_, TattooChangeType.Skill, (short?)MalleablePelt.SkillVNum)
                .Then(TheCharacterShouldWear_AtLevel_, MalleablePelt, (byte)2)
                .And(_Left, Scroll, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AScrollRefusesASkillOfAnotherLoa()
        {
            await new Spec("A Tattoo Switch Scroll cannot pick a lion skill for a bear tattoo")
                .GivenAsync(TheCharacterWears_AtLevel_, SpikyLeather, (byte)2)
                .And(TheCharacterHas_, Scroll)
                .WhenAsync(Switching_To_, TattooChangeType.Skill, (short?)LionClaws.SkillVNum)
                .Then(TheCharacterShouldWear_AtLevel_, SpikyLeather, (byte)2)
                .And(NothingShouldBeSent)
                .And(_Left, Scroll, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARandomScrollNeverGivesTheSameSkillBack()
        {
            await new Spec("The random scroll picks among the other bear skills only")
                .GivenAsync(TheCharacterWears_AtLevel_, SpikyLeather, (byte)1)
                .And(TheCharacterHas_, RandomScroll)
                .WhenAsync(Switching_To_, TattooChangeType.RandomSkill, (short?)null)
                .Then(TheCharacterShouldWear_AtLevel_, Cower, (byte)1)
                .And(TheCharacterShouldNotWear_, SpikyLeather)
                .And(_Left, RandomScroll, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACrystalCannotGiveALoaAlreadyWorn()
        {
            await new Spec("With a lion tattoo already worn, the bear tattoo cannot move to the lion loa")
                .GivenAsync(TheCharacterWears_AtLevel_, SpikyLeather, (byte)1)
                .AndAsync(TheCharacterWears_AtLevel_, LionClaws, (byte)0)
                .And(TheCharacterHas_, Crystal)
                .WhenAsync(Switching_To_, TattooChangeType.Loa, (short?)LionCast)
                .Then(TheMessageShouldBe_, Game18NConstString.AlreadyHaveTatooType)
                .And(TheCharacterShouldWear_AtLevel_, SpikyLeather, (byte)1)
                .And(_Left, Crystal, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NothingSwitchesWhileASkillCoolsDown()
        {
            await new Spec("A character whose skill is cooling down keeps the tattoo and the crystal")
                .GivenAsync(TheCharacterWears_AtLevel_, SpikyLeather, (byte)1)
                .And(TheCharacterHas_, Crystal)
                .And(ASkillIsCoolingDown)
                .WhenAsync(Switching_To_, TattooChangeType.Loa, (short?)LionCast)
                .Then(TheMessageShouldBe_, Game18NConstString.SkillNeedToBeOffToChangeTattoo)
                .And(TheCharacterShouldWear_AtLevel_, SpikyLeather, (byte)1)
                .And(_Left, Crystal, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NothingSwitchesWhileTransformed()
        {
            await new Spec("A character transformed into a specialist keeps the tattoo and the scroll")
                .GivenAsync(TheCharacterWears_AtLevel_, SpikyLeather, (byte)1)
                .And(TheCharacterHas_, RandomScroll)
                .And(TheCharacterIsTransformed)
                .WhenAsync(Switching_To_, TattooChangeType.RandomSkill, (short?)null)
                .Then(TheMessageShouldBe_, Game18NConstString.CannotUseThisItemWhileTransformed)
                .And(TheCharacterShouldWear_AtLevel_, SpikyLeather, (byte)1)
                .And(_Left, RandomScroll, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NothingSwitchesWithoutTheItem()
        {
            await new Spec("Without the switch item nothing happens")
                .GivenAsync(TheCharacterWears_AtLevel_, SpikyLeather, (byte)1)
                .WhenAsync(Switching_To_, TattooChangeType.Loa, (short?)LionCast)
                .Then(NothingShouldBeSent)
                .And(TheCharacterShouldWear_AtLevel_, SpikyLeather, (byte)1)
                .ExecuteAsync();
        }

        private static SkillDto Tattoo(short vnum, short castId) =>
            new() { SkillVNum = vnum, SkillType = 1, Class = 27, CastId = castId };

        private static Item Switch(short vnum, ItemEffectType effect) =>
            new() { VNum = vnum, Type = NoscorePocketType.Main, Effect = effect };

        private async Task TheCharacterWears_AtLevel_(SkillDto tattoo, byte level)
        {
            var skillService = World.Create<NosCore.GameObject.Services.SkillService.SkillService>();
            await skillService.LearnTattooAsync(Session.Character, tattoo);
            await skillService.SetTattooLevelAsync(Session.Character.Skills[tattoo.SkillVNum], level);
        }

        private void TheCharacterHas_(Item item)
        {
            var inst = InventoryItemInstance.Create(new ItemInstance(item) { Amount = 1 }, Session.Character.CharacterId);
            inst.Slot = (short)_nextSlot++;
            inst.Type = item.Type;
            Session.Character.InventoryService[inst.ItemInstanceId] = inst;
        }

        private void ASkillIsCoolingDown() =>
            Session.Character.PendingResets[1] = World.Clock.GetCurrentInstant() + Duration.FromSeconds(5);

        private void TheCharacterIsTransformed() => Session.Character.UseSp = true;

        private async Task Switching_To_(TattooChangeType type, short? choice) =>
            _result = await _service.SwitchAsync(Session.Character, type, SpikyLeather.SkillVNum, choice);

        private void TheCharacterShouldWear_AtLevel_(SkillDto tattoo, byte level) =>
            Assert.AreEqual(level, Session.Character.Skills[tattoo.SkillVNum].Level);

        private void TheCharacterShouldNotWear_(SkillDto tattoo) =>
            Assert.IsFalse(Session.Character.Skills.ContainsKey(tattoo.SkillVNum));

        private void TheSwitchedMessageShouldName_(short vnum)
        {
            var message = _result.OfType<MsgiPacket>().Single();
            Assert.AreEqual(Game18NConstString.SwitchedToTattoo, message.Message);
            Assert.AreEqual(vnum, message.Game18NArguments[0]);
        }

        private void TheMessageShouldBe_(Game18NConstString message) =>
            Assert.AreEqual(message, _result.OfType<MsgiPacket>().Single().Message);

        private void _Left(Item item, int amount) =>
            Assert.AreEqual(amount, Session.Character.InventoryService.CountItem(item.VNum));

        private void NothingShouldBeSent() => Assert.AreEqual(0, _result.Count);
    }
}
