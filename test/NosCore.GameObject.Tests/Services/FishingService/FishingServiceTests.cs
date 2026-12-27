//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Battle;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Ecs.Lifecycles;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BroadcastService;
using NosCore.GameObject.Services.CharacterService.Parts;
using NosCore.GameObject.Services.ExperienceService;
using NosCore.GameObject.Services.FishingService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MailService;
using NosCore.GameObject.Services.QuestService;
using NosCore.Packets;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;

namespace NosCore.GameObject.Tests.Services.FishingService
{
    [TestClass]
    public class FishingServiceTests
    {
        private const short Goby = 10400;
        private const short Legend = 10477;
        private const short Chest = 9500;
        private const short GroundTitle = 9409;
        private const short EveryFishTitle = 9408;
        private const short AnglersBible = 2485;
        private const short Bait = 2614;
        private const short Line = 2615;
        private const short AnglerCard = 4099;
        private const short FishingBuff = 850;
        private static readonly Duration TimeInTheWater = Duration.FromSeconds(20);

        private static readonly SkillDto CastLine = new() { SkillVNum = 797, Trigger = SkillTrigger.CastLine, ItemVNum = Bait };
        private static readonly SkillDto CovertFishing = new() { SkillVNum = 970 };
        private static readonly SkillDto ReelIn = new() { SkillVNum = 798, Trigger = SkillTrigger.ReelIn };

        private TestWorld World;
        private ClientSession Session;
        private Mock<IQuestService> Quests;
        private Mock<IParcelPostService> Post;
        private Mock<ISessionRegistry> Registry;
        private Mock<IExperienceProgressionService> Experience;
        private GameObject.Services.FishingService.FishingService Fishing;
        private readonly List<BCardDto> SkillEffects = [Effect(BCardEffect.BuffChanceCausing, 100, FishingBuff)];
        private readonly List<FishingCatchDto> Catches = [new() { FishingCatchId = 1, ItemVNum = Goby, Chance = 100_000 }];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            World.ItemList.AddRange(new[] { Goby, Legend, Chest, GroundTitle, EveryFishTitle, AnglersBible, Bait, Line }
                .Select(vNum => new ItemDto { VNum = vNum, Type = NoscorePocketType.Etc }));
            World.WorldConfiguration.Value.BackpackSize = 48;
            Session = await World.CreateSessionAsync();
            World.UseReal<IItemDeliveryService, ItemDeliveryService>();
            Post = World.Freeze<Mock<IParcelPostService>>();
            Registry = World.Freeze<Mock<ISessionRegistry>>();
            Quests = World.Freeze<Mock<IQuestService>>();
            Experience = World.Freeze<Mock<IExperienceProgressionService>>();
            World.Freeze<Mock<INpcCombatCatalog>>().Setup(c => c.GetSkillBCards(It.IsAny<short>())).Returns(() => SkillEffects);
            World.Freeze<Mock<ICardCatalog>>().Setup(c => c.GetCard(FishingBuff))
                .Returns(new CardDto { CardId = FishingBuff, Duration = (int)(TimeInTheWater.TotalMilliseconds / 100) });
            SetTheGround();
        }

        [TestMethod]
        public Task FishingNeedsAFishingSpot() => RefusedCastSays(Game18NConstString.CanNotFishHere, () => Session.Character.PositionX = 2);

        [TestMethod]
        public Task FishingNeedsAnAnglerCardOfTheGroundsLevel() => RefusedCastSays(Game18NConstString.FishingLevelTooLow, () => Card().SpLevel = 4);

        [TestMethod]
        public Task FishingNeedsBait() => RefusedCastSays(Game18NConstString.NoBaitForFishing, () => Lose(Bait));

        [TestMethod]
        public Task FishingNeedsALine() => RefusedCastSays(Game18NConstString.NoFishingLine, () => Lose(Line));

        [TestMethod]
        public Task FishingNeedsRoomForTheFish() => RefusedCastSays(Game18NConstString.NotEnoughSpace, () =>
        {
            while (World.InventoryService.AddItemToPocket(Session.Character, InventoryItemInstance.Create(
                World.GenerateItemProvider().Create(Chest, 999), Session.Character.CharacterId)) is { Count: > 0 })
            {
            }
        });

        [TestMethod]
        public async Task ALineInTheWaterCannotBeCastAgain()
        {
            await new Spec("Casting while already fishing is refused")
                .Given(TheAnglerIsReady)
                .AndAsync(TheLineIsCast)
                .WhenAsync(Trying_, CastLine)
                .Then(TheAnglerIsTold_, Game18NConstString.AlreadyFishing)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReelingInNeedsALineInTheWater()
        {
            await new Spec("Without a line in the water there is nothing to reel in")
                .Given(TheAnglerIsReady)
                .WhenAsync(Trying_, ReelIn)
                .Then(TheAnglerIsTold_, Game18NConstString.OnlyAvailableWhileFishing)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CovertFishingOnlyWorksAtAFishingSpot()
        {
            await new Spec("Covert Fishing hides the angler at a fishing spot and nowhere else")
                .Given(TheAnglerIsReady)
                .WhenAsync(Trying_, CovertFishing)
                .Then(TheAnglerIsToldNothing)
                .When(TheAnglerIsPushed)
                .AndAsync(Trying_, CovertFishing)
                .Then(TheAnglerIsTold_, Game18NConstString.CanNotFishHere)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFishOnTheLineBendsTheRodAndIsCaughtByReelingIn()
        {
            await new Spec("The rod bends when a fish bites, and reeling in puts the fish in the bag, the log and the quests")
                .Given(TheAnglerIsReady)
                .AndAsync(TheLineIsCast)
                .WhenAsync(TheLineIsWatched)
                .Then(TheRodShows_, 30u)
                .WhenAsync(TheLineIsReeledIn)
                .Then(TheRodShows_, 0u)
                .And(TheBagHolds_Of_, 1, Goby)
                .And(TheLogShows_Fish_OfAtMost_Cm, 3, 1, 5)
                .And(TheQuestsHearOfA_CmFish, (short)5)
                .And(TheAnglerCardGains_, 960L)
                .And(TheAnglerIsTold_, Game18NConstString.CaughtFishFirstTime)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CatchingEveryFishGivesTheTitles()
        {
            await new Spec("The last missing fish of a ground gives its title, and of all grounds the bible and the last title")
                .Given(TheAnglerIsReady)
                .AndAsync(TheLineIsCast)
                .AndAsync(TheLineIsWatched)
                .WhenAsync(TheLineIsReeledIn)
                .Then(ThePostBrings_, GroundTitle)
                .And(ThePostBrings_, EveryFishTitle)
                .And(ThePostBrings_, AnglersBible)
                .And(TheAnglerIsToldTheGroundsLevels)
                .And(EveryoneHearsOfTheMasterAngler)
                .WhenAsync(TheLineIsCast)
                .AndAsync(TheLineIsWatched)
                .AndAsync(TheLineIsReeledIn)
                .Then(TheBagHolds_Of_, 2, Goby)
                .And(ThePostBrings_, GroundTitle)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ReelingInBeforeABiteCatchesNothing()
        {
            await new Spec("Reeling in before a fish bites brings the line back empty")
                .Given(TheAnglerIsReady)
                .AndAsync(TheLineIsCast)
                .WhenAsync(TheLineIsReeledIn)
                .Then(TheBagHolds_Of_, 0, Goby)
                .And(TheAnglerIsTold_, Game18NConstString.BadLuck)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFishLeftOnTheLineEatsTheBait()
        {
            await new Spec("A fish that is not reeled in before the time is up is gone")
                .Given(TheAnglerIsReady)
                .AndAsync(TheLineIsCast)
                .AndAsync(TheLineIsWatched)
                .And(TheTimeIsUp)
                .WhenAsync(TheLineIsWatched)
                .Then(TheLineIsOut)
                .And(TheAnglerIsTold_, Game18NConstString.FishAitBait)
                .And(TheBagHolds_Of_, 0, Goby)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALegendaryFishBendsTheRodHard()
        {
            await new Spec("A legendary fish bends the rod further than any other")
                .Given(TheAnglerIsReady)
                .And(OnlyLegendsSwimHere)
                .AndAsync(TheLineIsCast)
                .WhenAsync(TheLineIsWatched)
                .Then(TheRodShows_, 31u)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAnglerWhoIsMovedLosesTheLine()
        {
            await new Spec("Being moved off the spot takes the line out of the water")
                .Given(TheAnglerIsReady)
                .AndAsync(TheLineIsCast)
                .And(TheAnglerIsPushed)
                .WhenAsync(TheLineIsWatched)
                .Then(TheLineIsOut)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EffectsMakeTheCatchBiggerAndTeachMore()
        {
            await new Spec("Size, extra fish and experience effects all count")
                .Given(TheAnglerIsReady)
                .And(TheSkillAlso_, BCardEffect.FishingFishSizeIncreasedChance, 50, 100)
                .And(TheSkillAlso_, BCardEffect.ExtraFishChance, 10, 0)
                .And(TheSkillAlso_, BCardEffect.FishingFishingExperienceIncreased, 50, 0)
                .AndAsync(TheLineIsCast)
                .AndAsync(TheLineIsWatched)
                .WhenAsync(TheLineIsReeledIn)
                .Then(TheBagHolds_Of_, 2, Goby)
                .And(TheQuestsHearOfA_CmFish, (short)10)
                .And(TheAnglerCardGains_, 1440L)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFishCanBeAsBigAsItsKindGets()
        {
            await new Spec("The biggest size of a fish can be caught without anything that makes it bigger")
                .Given(TheAnglerIsReady)
                .AndAsync(TheLineIsCast)
                .AndAsync(TheLineIsWatched)
                .And(EveryRollIsTheHighest)
                .WhenAsync(TheLineIsReeledIn)
                .Then(TheQuestsHearOfA_CmFish, (short)20)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AGroundGivesItsExtrasAndTeachesNothingAtItsHighestLevel()
        {
            await new Spec("A ground's extras come on top of the fish, and at its highest level the card learns nothing more")
                .Given(TheAnglerIsReady)
                .And(TheGroundAlsoHides_, Chest)
                .And(TheAnglerIsLevel_, (byte)50)
                .AndAsync(TheLineIsCast)
                .AndAsync(TheLineIsWatched)
                .WhenAsync(TheLineIsReeledIn)
                .Then(TheBagHolds_Of_, 1, Goby)
                .And(TheBagHolds_Of_, 1, Chest)
                .And(TheAnglerCardGainsNothing)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheFishLogIsStored()
        {
            await new Spec("What a character caught is there again after signing in")
                .Given(TheAnglerIsReady)
                .AndAsync(TheLineIsCast)
                .AndAsync(TheLineIsWatched)
                .AndAsync(TheLineIsReeledIn)
                .WhenAsync(TheLogIsSavedTwiceAndLoaded)
                .Then(TheLogShows_Fish_OfAtMost_Cm, 3, 1, 5)
                .ExecuteAsync();
        }

        private Task RefusedCastSays(Game18NConstString refusal, Action cause) => new Spec("The line cannot be cast")
            .Given(TheAnglerIsReady)
            .And(TheCastIsImpossible_, cause)
            .WhenAsync(Trying_, CastLine)
            .Then(TheAnglerIsTold_, refusal)
            .ExecuteAsync();

        private static void TheCastIsImpossible_(Action cause) => cause();

        private static BCardDto Effect(BCardEffect effect, int first, int second) =>
            new() { Type = effect.Type(), SubType = effect.SubType(), FirstData = first, SecondData = second };

        private void TheAnglerIsReady()
        {
            (Session.Character.PositionX, Session.Character.PositionY) = (1, 1);
            Session.Character.Form = FormState.Specialist;
            Session.Character.Hp = Session.Character.MaxHp = 100;
            var card = new SpecialistInstance(new Item { VNum = AnglerCard, ItemType = ItemType.Specialist, EquipmentSlot = EquipmentType.Sp }) { SpLevel = 5 };
            var worn = InventoryItemInstance.Create(card, Session.Character.CharacterId);
            worn.Slot = (short)EquipmentType.Sp;
            worn.Type = NoscorePocketType.Wear;
            Session.Character.Inventory[card.Id] = worn;
            Carry(Bait, 10);
            Carry(Line, 1);
        }

        private void Carry(short vNum, short amount) => World.InventoryService.AddItemToPocket(Session.Character,
            InventoryItemInstance.Create(World.Create<IItemGenerationService>().Create(vNum, amount), Session.Character.CharacterId));

        private SpecialistInstance Card() => Session.Character.Inventory.Values.Select(i => i.ItemInstance).OfType<SpecialistInstance>().Single();

        private void TheAnglerIsLevel_(byte level) => Card().SpLevel = level;

        private void Lose(short vNum)
        {
            foreach (var row in Session.Character.Inventory.Where(i => i.Value.ItemInstance.ItemVNum == vNum).ToList())
            {
                Session.Character.Inventory.Remove(row.Key);
            }
        }

        private void TheSkillAlso_(BCardEffect effect, int first, int second) => SkillEffects.Add(Effect(effect, first, second));

        private void TheGroundAlsoHides_(short vNum)
        {
            Catches.Add(new FishingCatchDto { FishingCatchId = 2, ItemVNum = vNum, Chance = 1, IsExtra = true });
            SetTheGround();
        }

        private void OnlyLegendsSwimHere()
        {
            Catches[0].ItemVNum = Legend;
            SetTheGround();
        }

        private void SetTheGround()
        {
            World.Inject<IFishingCatalog>(new FishingCatalog(
                [
                    new FishDto { ItemVNum = Goby, LogIndex = 3, MinimumSize = 5, MaximumSize = 20, JobExperience = 960 },
                    new FishDto { ItemVNum = Legend, LogIndex = 4, MinimumSize = 150, MaximumSize = 400, JobExperience = 64000, IsLegendary = true },
                ],
                [new FishingGroundDto { LevelMinimum = 5, LevelMaximum = 50, TitleVNum = GroundTitle }],
                [new FishingSpotDto { MapId = Session.Character.MapInstance.Map.MapId, MapX = 1, MapY = 1 }],
                Catches));
            Fishing = World.Create<GameObject.Services.FishingService.FishingService>();
        }

        private Task Trying_(SkillDto skill) => Fishing.RefusesAsync(Session.Character, skill);

        private Task TheLineIsCast() => Fishing.CastAsync(Session.Character, CastLine, () => Task.FromResult(true));

        private Task TheLineIsReeledIn()
        {
            Session.LastPackets.Clear();
            return Fishing.CastAsync(Session.Character, ReelIn, () => Task.FromResult(true));
        }

        private Task TheLineIsWatched() => Fishing.TickAsync(Session.Character, World.Clock.GetCurrentInstant());

        private void EveryRollIsTheHighest() =>
            World.Random.Setup(r => r.Next(It.IsAny<int>(), It.IsAny<int>())).Returns((int _, int max) => max - 1);

        private void TheTimeIsUp() => World.Clock.Advance(TimeInTheWater);

        private void TheAnglerIsPushed() => Session.Character.PositionX = 3;

        private void TheLineIsOut() => Assert.IsNull(Session.Character.CastLine);

        private async Task TheLogIsSavedTwiceAndLoaded()
        {
            var part = World.Create<CaughtFishPart>();
            await part.SaveAsync(Session.Character);
            await part.SaveAsync(Session.Character);
            Session.Character.CaughtFish = null;
            await part.LoadAsync(Session.Character);
            Session.LastPackets.Clear();
            await Session.SendPacketAsync(Session.Character.GenerateFishLog());
        }

        private void TheAnglerIsToldNothing() => Assert.IsFalse(Session.LastPackets.OfType<SayiPacket>().Any());

        private void TheAnglerIsTold_(Game18NConstString message) =>
            Assert.IsTrue(Session.LastPackets.OfType<SayiPacket>().Any(p => p.Message == message));

        private void TheAnglerIsToldTheGroundsLevels() => PacketAssert.AreEqual(
            Session.Character.GenerateSayi(SayColorType.Green, Game18NConstString.CaughtAllFish, 9, (byte)5, (byte)50),
            Session.LastPackets.OfType<SayiPacket>().Single(p => p.Message == Game18NConstString.CaughtAllFish));

        private void EveryoneHearsOfTheMasterAngler()
        {
            var name = Session.Character.Name;
            PacketAssert.AreEqual(
                new Msgi2Packet
                {
                    Type = MessageType.Default, Message = Game18NConstString.MasterAngler, ArgumentType = 1,
                    Game18NArguments = new Game18NArguments(1) { name },
                },
                Announced<Msgi2Packet>());
            PacketAssert.AreEqual(Session.Character.GenerateSayi2(SayColorType.Yellow, Game18NConstString.MasterAngler, 1, name),
                Announced<Sayi2Packet>());
        }

        private TPacket Announced<TPacket>() where TPacket : IPacket =>
            Registry.Invocations.Where(i => i.Method.Name == nameof(ISessionRegistry.BroadcastPacketAsync))
                .Select(i => i.Arguments[0]).OfType<TPacket>().Single();

        private void TheRodShows_(uint pose) => Assert.AreEqual(pose, Session.Character.MapInstance.LastPackets.OfType<GuriPacket>().Last().Value);

        private void TheBagHolds_Of_(int amount, short vNum) => Assert.AreEqual(amount, Session.Character.Inventory.CountItem(vNum));

        private void ThePostBrings_(short vNum) => Post.Verify(p => p.SendAsync(It.IsAny<PlayerComponentBundle>(),
            It.Is<IItemInstance>(i => i.ItemVNum == vNum), 1), Times.Once);

        private void TheLogShows_Fish_OfAtMost_Cm(int row, int amount, int size)
        {
            var shown = Session.LastPackets.OfType<NosCore.Packets.ServerPackets.Player.FishPacket>().Last().Rows?.SingleOrDefault(r => r.Index == row);
            Assert.AreEqual(((int?)amount, (int?)size), ((int?)shown?.A, (int?)shown?.B));
        }

        private void TheQuestsHearOfA_CmFish(short size) =>
            Quests.Verify(q => q.OnFishCaughtAsync(It.IsAny<PlayerComponentBundle>(), Goby, size), Times.Once);

        private void TheAnglerCardGains_(long experience) =>
            Experience.Verify(e => e.AddExperienceAsync(It.IsAny<PlayerComponentBundle>(), 0, 0, 0, experience, 0), Times.Once);

        private void TheAnglerCardGainsNothing() => Experience.VerifyNoOtherCalls();
    }
}
