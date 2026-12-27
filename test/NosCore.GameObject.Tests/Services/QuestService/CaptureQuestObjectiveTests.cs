//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Algorithm.LoyaltyService;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Algorithm.CaptureRateService;
using NosCore.Algorithm.MateExperienceService;
using NosCore.Core.Services.IdService;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Buff;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Quest;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.BattleService.Model;
using NosCore.GameObject.Services.QuestService;
using NosCore.GameObject.Services.QuestService.Handlers;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.Quest;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using Mate = NosCore.GameObject.Services.MateService.Mate;
using MateStatsService = NosCore.GameObject.Services.MateService.MateStatsService;
using MateServiceImpl = NosCore.GameObject.Services.MateService.MateService;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Tests.Services.QuestService
{
    [TestClass]
    public class CaptureQuestObjectiveTests
    {
        private TestWorld World;
        private const short ChickenVNum = 333;
        private const short DanderVNum = 24;
        private const short MothVNum = 398;

        private static readonly SkillInfo CaptureSkill = new(209, 16, 150, 15, -1, 0, 0, default, 1, 0, 0, 0, 0,
            new List<BCardDto>
            {
                new() { Type = BCardEffect.CaptureCaptureAnimal.Type(), SubType = BCardEffect.CaptureCaptureAnimal.SubType() }
            });

        private static SkillInfo TamingSkill(int starRating) => CaptureSkill with
        {
            BCards = [new BCardDto { Type = BCardEffect.TameStarPetChance.Type(), SubType = BCardEffect.TameStarPetChance.SubType(), FirstData = starRating, SecondData = 100 }]
        };

        private ClientSession Session;
        private CaptureService Captures;
        private InlineGameEvents<EntityCapturedEvent> GameEvents;
        private CharacterQuest TrackedQuest;
        private readonly Dictionary<short, NpcMonsterDto> Creatures = new()
        {
            [ChickenVNum] = new NpcMonsterDto { NpcMonsterVNum = ChickenVNum, Level = 1, MaxHp = 100, MaxMp = 10, Name = Named("Chicken"), CanCatch = true, BaseStarRating = 1 },
            [DanderVNum] = new NpcMonsterDto { NpcMonsterVNum = DanderVNum, Level = 1, MaxHp = 100, MaxMp = 10, Name = Named("Baby Dander"), CanCatch = true },
            [MothVNum] = new NpcMonsterDto { NpcMonsterVNum = MothVNum, Level = 1, MaxHp = 100, MaxMp = 10, Name = Named("Moth"), BaseStarRating = 2 },
        };
        private int _nextMonsterId = 9001;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            Session.Character.Level = 10;
            Session.Character.Quests = new ConcurrentDictionary<Guid, CharacterQuest>();

            var questService = new GameObject.Services.QuestService.QuestService(
                new List<ScriptDto>(),
                new GameObject.Services.QuestService.QuestCatalog(new List<QuestDto>(), new List<QuestObjectiveDto>()),
                NullLogger<GameObject.Services.QuestService.QuestService>.Instance,
                World.Clock,
                World.LogLanguageLocalizer,
                new IQuestTypeHandler[] { World.Create<CaptureQuestHandler>(), World.Create<CaptureWithoutGettingTheMonsterQuestHandler>(), World.Create<TamePetsQuestHandler>() },
                new Mock<IGameEventDispatcher>().Object,
                new Mock<IQuestRewardService>().Object,
                new Mock<NosCore.GameObject.Services.BattleService.IRandomProvider>().Object);
            var capturedHandler = new OnEntityCapturedHandler(questService);
            GameEvents = new InlineGameEvents<EntityCapturedEvent>(capturedHandler.Handle);

            var random = new Mock<IRandomProvider>();
            random.Setup(r => r.Next(0, 100)).Returns(0);
            var mateService = new MateServiceImpl(World.MateDao, new NpcMonsterCatalog(Creatures.Values.ToList()),
                new IdService<Mate>(2000000), World.Create<MateStatsService>(), NullLogger<MateServiceImpl>.Instance, TestLocalizers.Log,
                new NosCore.GameObject.Services.MateService.PartnerSkillCatalog(new()), new LoyaltyService(), GameEvents.Object, World.Create<NosCore.GameObject.Services.MateService.TeamPresenceService>(), World.Create<ICardCatalog>());
            Captures = new CaptureService(mateService, GameEvents.Object,
                World.Clock, random.Object, World.DistanceCalculator,
                World.Create<NosCore.GameObject.Services.MateService.PartnerSkillCatalog>(), new CaptureRateService(), new LoyaltyService(), World.Create<NosCore.GameObject.Services.MateService.TeamPresenceService>());
        }

        [TestMethod]
        public async Task CapturingTheNamedMonsterRecordsProgress()
        {
            await new Spec("Capturing the named monster records progress on a Capture quest")
                .Given(CharacterHasQuest_Needing_Of_, QuestType.Capture, 2, ChickenVNum)
                .WhenAsync(Capturing_, ChickenVNum)
                .Then(ObjectiveShouldBeAt_, 1)
                .And(QuestShouldBeOpen)
                .And(TheQuestWindowShouldBeRefreshed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CapturingTheLastMonsterCompletesTheQuest()
        {
            await new Spec("Capturing the last monster needed completes a Capture quest")
                .Given(CharacterHasQuest_Needing_Of_, QuestType.Capture, 2, ChickenVNum)
                .AndAsync(Capturing_, ChickenVNum)
                .WhenAsync(Capturing_, ChickenVNum)
                .Then(ObjectiveShouldBeAt_, 2)
                .And(QuestShouldBeComplete)
                .And(QuestCompleteShouldBeSaid)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CapturingAnotherMonsterIsIgnored()
        {
            await new Spec("Capturing a monster the quest does not name is ignored")
                .Given(CharacterHasQuest_Needing_Of_, QuestType.Capture, 2, ChickenVNum)
                .AndAsync(Capturing_, DanderVNum)
                .WhenAsync(Capturing_, ChickenVNum)
                .Then(ObjectiveShouldBeAt_, 1)
                .And(QuestShouldBeOpen)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACaptureQuestKeepsThePet()
        {
            await new Spec("A Capture quest leaves the captured monster as a pet")
                .Given(CharacterHasQuest_Needing_Of_, QuestType.Capture, 1, ChickenVNum)
                .WhenAsync(Capturing_, ChickenVNum)
                .Then(QuestShouldBeComplete)
                .And(CharacterShouldHave_PetsOf_, 1, ChickenVNum)
                .And(TheCaptureShouldBeAnnouncedAs_, Game18NConstString.CaptureSuccessful)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACaptureWithoutGettingTheMonsterQuestMakesNoPet()
        {
            await new Spec("A CaptureWithoutGettingTheMonster quest takes the monster and makes no pet")
                .Given(CharacterHasQuest_Needing_Of_, QuestType.CaptureWithoutGettingTheMonster, 1, ChickenVNum)
                .WhenAsync(Capturing_, ChickenVNum)
                .Then(QuestShouldBeComplete)
                .And(CharacterShouldHave_PetsOf_, 0, ChickenVNum)
                .And(TheCaptureShouldBeAnnouncedAs_, Game18NConstString.CaptureSuccessfulQuest)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACaptureWithoutGettingTheMonsterQuestRecordsProgress()
        {
            await new Spec("A CaptureWithoutGettingTheMonster quest records each capture without making a pet")
                .Given(CharacterHasQuest_Needing_Of_, QuestType.CaptureWithoutGettingTheMonster, 2, ChickenVNum)
                .WhenAsync(Capturing_, ChickenVNum)
                .Then(ObjectiveShouldBeAt_, 1)
                .And(QuestShouldBeOpen)
                .And(CharacterShouldHave_PetsOf_, 0, ChickenVNum)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnotherMonsterStillBecomesAPetDuringACaptureWithoutGettingTheMonsterQuest()
        {
            await new Spec("A monster the CaptureWithoutGettingTheMonster quest does not name still becomes a pet")
                .Given(CharacterHasQuest_Needing_Of_, QuestType.CaptureWithoutGettingTheMonster, 2, ChickenVNum)
                .AndAsync(Capturing_, DanderVNum)
                .WhenAsync(Capturing_, ChickenVNum)
                .Then(ObjectiveShouldBeAt_, 1)
                .And(CharacterShouldHave_PetsOf_, 1, DanderVNum)
                .And(CharacterShouldHave_PetsOf_, 0, ChickenVNum)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task CapturesBeyondTheObjectiveBecomePets()
        {
            await new Spec("Once the CaptureWithoutGettingTheMonster objective is met, the next capture becomes a pet")
                .Given(CharacterHasQuest_Needing_Of_, QuestType.CaptureWithoutGettingTheMonster, 1, ChickenVNum)
                .AndAsync(Capturing_, ChickenVNum)
                .WhenAsync(Capturing_, ChickenVNum)
                .Then(ObjectiveShouldBeAt_, 1)
                .And(CharacterShouldHave_PetsOf_, 1, ChickenVNum)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACaptureForTheQuestEndsTheCastLikeTheRecording()
        {
            await new Spec("A CaptureWithoutGettingTheMonster capture tells its progress, then the message, then cancels the cast")
                .Given(CharacterHasQuest_Needing_Of_, QuestType.CaptureWithoutGettingTheMonster, 2, ChickenVNum)
                .WhenAsync(Capturing_, ChickenVNum)
                .Then(TheOwnerShouldGet_, new[] { nameof(Sayi2Packet), nameof(QstiPacket), nameof(MsgiPacket), nameof(CancelPacket) })
                .And(TheCastShouldBeCancelledWithTheSkill)
                .And(TheMonsterShouldLeaveWithoutTheCatchAnimation)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheLastCaptureForTheQuestCompletesItBeforeTheMessage()
        {
            await new Spec("The last CaptureWithoutGettingTheMonster capture completes the quest before the capture message")
                .Given(CharacterHasQuest_Needing_Of_, QuestType.CaptureWithoutGettingTheMonster, 1, ChickenVNum)
                .WhenAsync(Capturing_, ChickenVNum)
                .Then(TheOwnerShouldBeTold_, new[] { Game18NConstString.QuestComplete, Game18NConstString.CaptureSuccessfulQuest })
                .And(TheChatShouldSay_, Game18NConstString.Captured2, "1/1")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACaptureForTheQuestIsCountedInTheChat()
        {
            await new Spec("A CaptureWithoutGettingTheMonster capture is counted in the chat")
                .Given(CharacterHasQuest_Needing_Of_, QuestType.CaptureWithoutGettingTheMonster, 2, ChickenVNum)
                .WhenAsync(Capturing_, ChickenVNum)
                .Then(TheChatShouldSay_, Game18NConstString.Captured2, "1/2")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ACaptureQuestCaptureIsCountedInTheChatAfterTheMessage()
        {
            await new Spec("A Capture quest capture is counted in the chat after the capture message")
                .Given(CharacterHasQuest_Needing_Of_, QuestType.Capture, 2, ChickenVNum)
                .WhenAsync(Capturing_, ChickenVNum)
                .Then(TheChatShouldSay_, Game18NConstString.CurrentlyCaptured, "1/2")
                .And(TheOwnerShouldGet_, new[] { nameof(MsgiPacket), nameof(Sayi2Packet), nameof(QstiPacket) })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TamingAPetOfTheStarRatingCountsForATamingQuest()
        {
            await new Spec("Taming a pet of the star rating a taming quest asks for counts and keeps the pet")
                .Given(CharacterHasQuest_Needing_Of_, QuestType.TamePets, 2, OneStar)
                .WhenAsync(Taming_With_, ChickenVNum, 1)
                .Then(ObjectiveShouldBeAt_, 1)
                .And(QuestShouldBeOpen)
                .And(TheQuestWindowShouldCount_Of_, 1, 2)
                .And(CharacterShouldHave_PetsOf_, 1, ChickenVNum)
                .And(TheCaptureShouldBeAnnouncedAs_, Game18NConstString.TamingSuccessful)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TamingTheLastPetCompletesATamingQuest()
        {
            await new Spec("Taming the last pet completes a taming quest")
                .Given(CharacterHasQuest_Needing_Of_, QuestType.TamePets, 1, TwoStars)
                .WhenAsync(Taming_With_, MothVNum, 2)
                .Then(QuestShouldBeComplete)
                .And(CharacterShouldHave_PetsOf_, 1, MothVNum)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATamingQuestIgnoresAnotherStarRating()
        {
            await new Spec("A taming quest ignores a pet of another star rating")
                .Given(CharacterHasQuest_Needing_Of_, QuestType.TamePets, 2, OneStar)
                .WhenAsync(Taming_With_, MothVNum, 2)
                .Then(ObjectiveShouldBeAt_, 0)
                .And(CharacterShouldHave_PetsOf_, 1, MothVNum)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnOrdinaryCaptureDoesNotCountForATamingQuest()
        {
            await new Spec("Only a Pet Trainer's taming counts for a taming quest, not the capture skill")
                .Given(CharacterHasQuest_Needing_Of_, QuestType.TamePets, 2, OneStar)
                .WhenAsync(Capturing_, ChickenVNum)
                .Then(ObjectiveShouldBeAt_, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(MothVNum, 1)]
        [DataRow(ChickenVNum, 2)]
        [DataRow(DanderVNum, 1)]
        public async Task ATamingSkillOnlyTamesItsOwnStarRating(short monsterVNum, int skillStars)
        {
            await new Spec("A taming skill refuses a monster of another star rating")
                .WhenAsync(Taming_With_, monsterVNum, skillStars)
                .Then(CharacterShouldHave_PetsOf_, 0, monsterVNum)
                .And(TheCaptureShouldBeAnnouncedAs_, Game18NConstString.MonstersCannotBeTamed)
                .ExecuteAsync();
        }

        private const short OneStar = 1;
        private const short TwoStars = 2;

        private Task Taming_With_(short monsterVNum, int skillStars) => CatchingWith(TamingSkill(skillStars), monsterVNum);

        private void TheQuestWindowShouldCount_Of_(int current, int required)
        {
            var shown = Session.LastPackets.OfType<QstiPacket>().Last().QuestSubPacket.NotNull();
            Assert.AreEqual((current, required), (shown.Objective1Current, shown.Objective1Required));
        }

        private static I18NString Named(string name)
        {
            var text = new I18NString();
            text[RegionType.EN] = name;
            return text;
        }

        private void CharacterHasQuest_Needing_Of_(QuestType type, int amount, short monsterVNum)
        {
            const short questId = 1501;
            var objective = new QuestObjectiveDto
            {
                QuestObjectiveId = Guid.NewGuid(),
                QuestId = questId,
                FirstData = monsterVNum,
                SecondData = amount,
                ThirdData = amount
            };
            TrackedQuest = new CharacterQuest
            {
                Id = Guid.NewGuid(),
                QuestId = questId,
                Quest = new Quest { QuestId = questId, QuestType = type, QuestObjectives = new List<QuestObjectiveDto> { objective } }
            };
            Session.Character.Quests.TryAdd(TrackedQuest.Id, TrackedQuest);
        }

        private Task Capturing_(short monsterVNum) => CatchingWith(CaptureSkill, monsterVNum);

        private async Task CatchingWith(SkillInfo skill, short monsterVNum)
        {
            var map = Session.Character.MapInstance;
            var monster = new MonsterComponentBundle(
                map.EcsWorld.CreateMonster(_nextMonsterId++, Creatures[monsterVNum], map, 12, 14, 2, 12, 14, false, true, false),
                map.EcsWorld) { Hp = 40 };
            Session.Character.PositionX = 12;
            Session.Character.PositionY = 13;
            Session.LastPackets.Clear();
            map.LastPackets.Clear();

            await Captures.TryCaptureAsync(Session.Character, monster, skill);
        }

        private void ObjectiveShouldBeAt_(int expected)
        {
            var objective = TrackedQuest.Quest.QuestObjectives.Single();
            Assert.AreEqual(expected, TrackedQuest.ObjectiveProgress.GetValueOrDefault(objective.QuestObjectiveId));
        }

        private void QuestShouldBeOpen()
        {
            Assert.IsNull(TrackedQuest.ObjectivesCompletedOn);
            Assert.IsNull(TrackedQuest.CompletedOn);
        }

        private void QuestShouldBeComplete()
        {
            Assert.IsNotNull(TrackedQuest.ObjectivesCompletedOn);
        }

        private void TheQuestWindowShouldBeRefreshed()
        {
            Assert.IsTrue(Session.LastPackets.OfType<QstiPacket>().Any(p => p.QuestSubPacket?.QuestId == TrackedQuest.QuestId));
        }

        private void QuestCompleteShouldBeSaid()
        {
            Assert.IsTrue(Session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == Game18NConstString.QuestComplete));
        }

        private void CharacterShouldHave_PetsOf_(int expected, short monsterVNum)
        {
            Assert.AreEqual(expected, Session.Character.Mates.Values.Count(m => m.VNum == monsterVNum));
        }

        private void TheOwnerShouldGet_(string[] expected)
        {
            var sent = Session.LastPackets
                .Where(p => p is Sayi2Packet or QstiPacket or MsgiPacket or CancelPacket)
                .Select(p => p.NotNull().GetType().Name)
                .ToArray();
            CollectionAssert.AreEqual(expected, sent);
        }

        private void TheOwnerShouldBeTold_(Game18NConstString[] expected) =>
            CollectionAssert.AreEqual(expected, Session.LastPackets.OfType<MsgiPacket>().Select(p => p.Message).ToArray());

        private void TheChatShouldSay_(Game18NConstString message, string count)
        {
            var said = Session.LastPackets.OfType<Sayi2Packet>().Single();
            Assert.AreEqual(message, said.Message);
            Assert.AreEqual(ChickenVNum.ToString(), said.Game18NArguments[0]?.ToString());
            Assert.AreEqual(count, said.Game18NArguments[1]?.ToString());
        }

        private void TheCastShouldBeCancelledWithTheSkill() =>
            PacketAssert.AreEqual(new CancelPacket { Type = CancelPacketType.CancelAutoAttack, TargetId = CaptureSkill.SkillVnum },
                Session.LastPackets.OfType<CancelPacket>().Single());

        private void TheMonsterShouldLeaveWithoutTheCatchAnimation()
        {
            var map = Session.Character.MapInstance.LastPackets.ToList();
            Assert.IsTrue(map.OfType<OutPacket>().Any(p => p.VisualType == VisualType.Monster));
            Assert.IsFalse(map.OfType<SuPacket>().Any());
            Assert.IsFalse(map.OfType<EffectPacket>().Any());
        }

        private void TheCaptureShouldBeAnnouncedAs_(Game18NConstString message)
        {
            Assert.IsTrue(Session.LastPackets.OfType<MsgiPacket>().Any(p => p.Message == message));
        }
    }
}
