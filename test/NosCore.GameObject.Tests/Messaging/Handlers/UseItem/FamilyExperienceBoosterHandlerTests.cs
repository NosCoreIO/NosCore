//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NodaTime;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Shared.Enumerations;
using NosCore.GameObject.Services.FamilyService;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    [TestClass]
    public class FamilyExperienceBoosterHandlerTests
    {
        private const short BoosterVNum = 5740;
        private TestWorld World;
        private ClientSession _session;
        private FamilyExperienceBoosterHandler _handler;
        private InventoryItemInstance _item;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _handler = World.Create<FamilyExperienceBoosterHandler>();
        }

        [TestMethod]
        public async Task ABoosterStartsTheBonusForItsDays()
        {
            await new Spec("A 7-day FXP Booster gives the character the bonus for 7 days and is used up")
                .Given(ABoosterOf_DaysInTheBag, 7)
                .WhenAsync(UsingTheBooster)
                .Then(TheBonusShouldEndIn_Days, 7)
                .And(TheBoosterShouldBeUsedUp)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASecondBoosterAddsItsDays()
        {
            await new Spec("A 7-day booster used while 3 days are left leaves 10 days")
                .Given(ABoosterOf_DaysInTheBag, 7)
                .And(TheBonusAlreadyRunsFor_Days, 3)
                .WhenAsync(UsingTheBooster)
                .Then(TheBonusShouldEndIn_Days, 10)
                .And(TheCharacterShouldHaveOneBonus)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABoosterShowsItsHoursOnTheFamilysRewardsTab()
        {
            await new Spec("A 7-day FXP Booster used by a family member is on the Rewards tab with 168 hours")
                .Given(ABoosterOf_DaysInTheBag, 7)
                .And(TheCharacterIsInAFamily)
                .WhenAsync(UsingTheBooster)
                .Then(TheRewardsTabShouldShowTheBoosterFor_Hours, 168)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherItemIsIgnored()
        {
            await new Spec("An item with another effect gives no bonus")
                .Given(ABoosterOf_DaysInTheBag, 7)
                .And(TheItemHasAnotherEffect)
                .WhenAsync(UsingTheBooster)
                .Then(TheCharacterShouldHaveNoBonus)
                .ExecuteAsync();
        }

        private void ABoosterOf_DaysInTheBag(int days)
        {
            var item = new Item
            {
                VNum = BoosterVNum,
                Type = NoscorePocketType.Main,
                Effect = ItemEffectType.FamilyExperienceBooster,
                EffectValue = days,
            };
            var instance = new ItemInstance(item) { Amount = 1 };
            _item = _session.Character.Hold(instance, NoscorePocketType.Main, 0);
        }

        private void TheCharacterIsInAFamily() => _session.Character.Family = new Family { FamilyId = 3, Name = "Lanterns" };

        private void TheRewardsTabShouldShowTheBoosterFor_Hours(int hours) =>
            PacketAssert.AreEqual(new FmpPacket { Entries = [new FmpSubPacket { ItemVNum = 9757, Value = (short)hours }] },
                _session.LastPackets.OfType<FmpPacket>().Single());

        private void TheItemHasAnotherEffect() => _item.ItemInstance.Item.Effect = ItemEffectType.Teleport;

        private void TheBonusAlreadyRunsFor_Days(int days) =>
            _session.Character.StaticBonusList.Add(new StaticBonusDto
            {
                CharacterId = _session.Character.CharacterId,
                StaticBonusType = StaticBonusType.FamilyExperienceBooster,
                DateEnd = World.Clock.GetCurrentInstant().Plus(Duration.FromDays(days))
            });

        private Task UsingTheBooster() =>
            _handler.HandleRoutedAsync(ItemUse.By(_session, _item, mode: 1));

        private void TheBonusShouldEndIn_Days(int days) =>
            Assert.AreEqual(World.Clock.GetCurrentInstant().Plus(Duration.FromDays(days)),
                _session.Character.StaticBonusList.Single(b => b.StaticBonusType == StaticBonusType.FamilyExperienceBooster).DateEnd);

        private void TheCharacterShouldHaveOneBonus()
        {
            Assert.AreEqual(1, _session.Character.StaticBonusList.Count);
            Assert.IsTrue(_session.Character.HasFamilyExperienceBooster);
        }

        private void TheCharacterShouldHaveNoBonus() =>
            Assert.IsFalse(_session.Character.HasFamilyExperienceBooster);

        private void TheBoosterShouldBeUsedUp() =>
            Assert.AreEqual(0, _session.Character.Inventory.CountItem(BoosterVNum));
    }
}
