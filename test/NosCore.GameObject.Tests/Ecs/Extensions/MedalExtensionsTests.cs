//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Ecs.Extensions
{
    [TestClass]
    public class MedalExtensionsTests
    {
        private const short MimisMedalVNum = 1187;
        private TestWorld World;
        private ClientSession Session;
        private ExperienceBonus Bonus;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            World.ItemList.Add(new ItemDto { VNum = MimisMedalVNum, ItemType = ItemType.Special, Effect = ItemEffectType.MimisMedal });
            var cards = World.Freeze<Mock<ICardCatalog>>();
            cards.Setup(c => c.GetItemBCards(MimisMedalVNum)).Returns(new List<BCardDto>
            {
                new()
                {
                    ItemVNum = MimisMedalVNum,
                    Type = BCardEffect.ItemExpIncreased.Type(),
                    SubType = BCardEffect.ItemExpIncreased.SubType(),
                    FirstData = 30,
                },
            });
        }

        [TestMethod]
        public void ARunningMedalRaisesExperience()
        {
            new Spec("A running Mimi's Medal adds its experience bonus")
                .Given(TheCharacterHas_, StaticBonusType.MimisMedal)
                .When(ReadingTheBonus)
                .Then(TheExperienceBonusShouldBe_, 30)
                .Execute();
        }

        [TestMethod]
        public void AnotherBonusDoesNotCountAsTheMedal()
        {
            new Spec("Without the medal running, its experience bonus does not apply")
                .Given(TheCharacterHas_, StaticBonusType.BackPack)
                .When(ReadingTheBonus)
                .Then(TheExperienceBonusShouldBe_, 0)
                .Execute();
        }

        private void TheCharacterHas_(StaticBonusType type) => Session.Character.StaticBonusList.Add(new StaticBonusDto
        {
            CharacterId = Session.Character.CharacterId,
            StaticBonusType = type,
            DateEnd = World.Clock.GetCurrentInstant().Plus(Duration.FromDays(1)),
        });

        private void ReadingTheBonus() => Bonus = World.Create<ExperienceBonusService>().GetBonus(Session.Character);

        private void TheExperienceBonusShouldBe_(int percent) => Assert.AreEqual(percent, Bonus.Experience);
    }
}
