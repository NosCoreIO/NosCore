//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem;

[TestClass]
public class CookedDishHandlerTests
{
    private const short Dish = 2550;
    private TestWorld World;
    private ClientSession Session;
    private InventoryItemInstance Meal;
    private Mock<ICardCatalog> Cards;
    private Mock<IRandomProvider> Random;
    private IBuffService Buffs;

    [TestInitialize]
    public async Task SetUpAsync()
    {
        World = await TestWorld.CreateAsync();
        Session = await World.CreateSessionAsync();
        Cards = World.Freeze<Mock<ICardCatalog>>();
        foreach (var trigger in new[] { CardTrigger.FullBellyI, CardTrigger.FullBellyII, CardTrigger.FullBellyIII })
        {
            Cards.Setup(c => c.GetTriggeredCard(trigger)).Returns(new CardDto { Trigger = trigger });
        }
        Random = World.Freeze<Mock<IRandomProvider>>();
        World.UseReal<IBuffService, BuffService>();
        Buffs = World.Create<IBuffService>();
        var item = new Item { VNum = Dish, Type = NoscorePocketType.Etc, ItemType = ItemType.Food };
        Meal = Session.Character.Hold(new ItemInstance(item) { Amount = 2 }, NoscorePocketType.Etc, 0);
    }

    [TestMethod]
    [DataRow(0, 16_000, 1, 16_000)]
    [DataRow(13_898, 12_000, 1, 25_000)]
    [DataRow(24_986, 12_000, 1, 25_000)]
    [DataRow(24_804, 14_000, 2, 38_804)]
    [DataRow(66_300, 14_000, 2, 75_000)]
    [DataRow(74_664, 9_500, 3, 84_164)]
    [DataRow(499_990, 9_500, 3, 500_000)]
    public async Task ADishFillsOnlyTheRoomLeftForItsTier(int before, int amount, int tier, int after)
    {
        await new Spec("The dish is eaten standing and the player sees only the points gained")
            .Given(FullnessIs_, before)
            .And(TheDishAdds_AtTier_, amount, tier)
            .WhenAsync(Eating)
            .Then(TheTotalIs_, after)
            .And(TheMessageShows_, after - before)
            .And(TheStackHas_, 1)
            .ExecuteAsync();
        Assert.IsFalse(Session.Character.IsSitting);
        Assert.IsTrue(Session.Character.MapInstance.LastPackets.OfType<EffectPacket>().Any(e => e.Id == 6000));
    }

    [TestMethod]
    [DataRow(25_000, 1)]
    [DataRow(38_804, 1)]
    [DataRow(75_000, 2)]
    [DataRow(500_000, 3)]
    public async Task ARefusedDishStaysInTheBagAndGivesNoEffects(int before, int tier)
    {
        FullnessIs_(before);
        Session.Character.Hp = 10;
        Effects(Line(BCardEffect.FairyXpIncreaseFullnessIncreased, 400, tier),
            Line(BCardEffect.HealingBurningAndCastingRestoreHp, 1_500));

        await Eating();

        TheStackHas_(2);
        Assert.AreEqual(before, Session.Character.Fullness);
        Assert.AreEqual(10, Session.Character.Hp);
        Assert.IsFalse(Session.Character.MapInstance.LastPackets.OfType<EffectPacket>().Any(e => e.Id == 6000));
        Assert.IsFalse(Session.LastPackets.OfType<FoodPacket>().Any());
        var refusal = Session.LastPackets.OfType<SayiPacket>().Single();
        Assert.AreEqual(Game18NConstString.ItemCannotBeUsedCurrentSasiety, refusal.Message);
        Assert.AreEqual(SayColorType.BubbleOnly, refusal.Type);
        Assert.AreEqual(tier, refusal.Game18NArguments.Single());
    }

    [TestMethod]
    [DataRow(74_952, 99, 75_082)]
    [DataRow(75_068, 0, 74_978)]
    [DataRow(20, 0, 0)]
    public async Task ADodgyDishCanCrossABoundaryInEitherDirection(int before, int roll, int after)
    {
        FullnessIs_(before);
        Effects(Line(BCardEffect.FairyXpIncreaseFullnessChanged, 130, 90));
        Random.Setup(r => r.Next(0, 100)).Returns(roll);

        await Eating();

        TheTotalIs_(after);
        TheMessageShows_(after - before);
        TheStackHas_(1);
    }

    [TestMethod]
    public async Task TheRestOfTheDishStillHealsAndGivesItsOwnCard()
    {
        Session.Character.MaxHp = 3_000;
        Session.Character.Hp = 100;
        Cards.Setup(c => c.GetCard(881)).Returns(new CardDto { CardId = 881, Duration = 100 });
        Cards.Setup(c => c.GetCardBCards(881)).Returns([]);
        Effects(Line(BCardEffect.FairyXpIncreaseFullnessIncreased, 460, 1),
            Line(BCardEffect.HealingBurningAndCastingRestoreHp, 1_500), Line(BCardEffect.BuffChanceCausing, 100, 881));

        await Eating();

        TheTotalIs_(460);
        TheStackHas_(1);
        Assert.AreEqual(1_600, Session.Character.Hp);
        Assert.IsTrue(Buffs.HasBuff(Session.Character, 881));
    }

    [TestMethod]
    [DataRow(CardTrigger.FullBellyI)]
    [DataRow(CardTrigger.FullBellyII)]
    [DataRow(CardTrigger.FullBellyIII)]
    public async Task AnIncompleteCardImportLeavesTheDishInTheBag(CardTrigger missing)
    {
        Cards.Setup(c => c.GetTriggeredCard(missing)).Returns((CardDto?)null);
        TheDishAdds_AtTier_(9_500, 3);

        await Eating();

        TheStackHas_(2);
        Assert.AreEqual(0, Session.Character.Fullness);
        Assert.IsFalse(Session.LastPackets.OfType<FoodPacket>().Any());
        Assert.AreEqual(Game18NConstString.SorryThisIsCurrentlyUnavailable, Session.LastPackets.OfType<MsgiPacket>().Single().Message);
    }

    [TestMethod]
    public async Task AnItemAlreadyTakenGivesNoPoints()
    {
        TheDishAdds_AtTier_(400, 1);
        Assert.IsTrue(Session.Character.Inventory.TryConsume(Meal, 2));

        await Eating();

        Assert.AreEqual(0, Session.Character.Fullness);
        Assert.IsFalse(Session.LastPackets.OfType<FoodPacket>().Any());
    }

    private void FullnessIs_(int points) => Session.Character.Fullness = points;

    private void TheDishAdds_AtTier_(int amount, int tier) =>
        Effects(Line(BCardEffect.FairyXpIncreaseFullnessIncreased, amount, tier));

    private void Effects(params BCardDto[] effects) => Cards.Setup(c => c.GetItemBCards(Dish)).Returns(effects);

    private static BCardDto Line(BCardEffect effect, int first, int second = 0) => new()
    {
        ItemVNum = Dish, Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second
    };

    private Task Eating() =>
        World.Create<CookedDishHandler>().HandleRoutedAsync(ItemUse.By(Session, Meal, type: PocketType.Etc));

    private void TheTotalIs_(int points)
    {
        Assert.AreEqual(points, Session.Character.Fullness);
        PacketAssert.AreEqual(new FoodPacket { FoodValue = points }, Session.LastPackets.OfType<FoodPacket>().Single());
    }

    private void TheMessageShows_(int delta)
    {
        var line = Session.LastPackets.OfType<SayiPacket>().Single();
        Assert.AreEqual(delta < 0 ? Game18NConstString.NegativeFullNessPoints : Game18NConstString.PositiveFullnessPoints, line.Message);
        Assert.AreEqual(SayColorType.Yellow, line.Type);
        Assert.AreEqual(System.Math.Abs(delta), line.Game18NArguments.Single());
    }

    private void TheStackHas_(int count) => Assert.AreEqual(count, Session.Character.Inventory.CountItem(Dish));
}
