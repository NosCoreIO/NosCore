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
using NosCore.Core.Time;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.Family;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.WebApi;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Services.ChannelCommunicationService.Handlers;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.FamilyService;
using NosCore.GameObject.Services.GroupService;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Families;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using Family = NosCore.GameObject.Services.FamilyService.Family;
using Game18NConstString = NosCore.Packets.Enumerations.Game18NConstString;
using GenderType = NosCore.Packets.Enumerations.GenderType;

namespace NosCore.GameObject.Tests.Services.FamilyService
{
    [TestClass]
    public class FamilyManagementServiceTests
    {
        private const long FamilyId = 9;
        private const long DeputyId = 1001;
        private const long MemberId = 1002;
        private const string DeputyName = "Deputy";
        private const string MemberName = "Member";
        private const long CreationPrice = 200000;

        private readonly List<IMessage> _published = new();
        private readonly List<(FamilyLogType Type, object[] Arguments)> _logs = new();
        private TestWorld World;
        private ClientSession _session;
        private ClientSession _secondFounder;
        private ClientSession _thirdFounder;
        private long _sessionId;
        private long _secondFounderId;
        private long _thirdFounderId;
        private Mock<IFamilyService> _familyService;
        private Mock<IFamilyLogService> _familyLog;
        private Mock<IFamilyContributionService> _contribution;
        private FamilyManagementService _service;
        private FamilyFoundationService _foundation;
        private Family _family;
        private FamilyAuthorityChange _result;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _secondFounder = await World.CreateSessionAsync();
            _thirdFounder = await World.CreateSessionAsync();
            _sessionId = _session.Character.CharacterId;
            _secondFounderId = _secondFounder.Character.CharacterId;
            _thirdFounderId = _thirdFounder.Character.CharacterId;
            _family = new Family
            {
                FamilyId = FamilyId,
                Name = "Testers",
                MaxSize = 50,
                FamilyMessage = "old notice",
                Members = new List<FamilyCharacterDto>
                {
                    new() { CharacterId = _sessionId, Authority = FamilyAuthority.Head, Rank = FamilyMemberRank.OldUncle },
                    new() { CharacterId = DeputyId, Authority = FamilyAuthority.Assistant, Rank = FamilyMemberRank.OldUncle },
                    new() { CharacterId = MemberId, Authority = FamilyAuthority.Member }
                }
            };
            _familyService = World.Freeze<Mock<IFamilyService>>();
            _familyService.Setup(s => s.GetMemberCharactersAsync(_family)).ReturnsAsync(new List<CharacterDto>
            {
                new() { CharacterId = _sessionId, Name = _session.Character.Name },
                new() { CharacterId = DeputyId, Name = DeputyName },
                new() { CharacterId = MemberId, Name = MemberName }
            });
            _familyService.Setup(s => s.FindMemberAsync(It.IsAny<NosCore.GameObject.Services.FamilyService.Family>(), DeputyName, It.IsAny<NosCore.Shared.Enumerations.RegionType>()))
                .ReturnsAsync(new CharacterDto { CharacterId = DeputyId, Name = DeputyName });
            _familyService.Setup(s => s.FindMemberAsync(It.IsAny<NosCore.GameObject.Services.FamilyService.Family>(), MemberName, It.IsAny<NosCore.Shared.Enumerations.RegionType>()))
                .ReturnsAsync(new CharacterDto { CharacterId = MemberId, Name = MemberName });
            _familyService.Setup(s => s.UpdateAsync(FamilyId, It.IsAny<long>(), It.IsAny<FamilyChange?>(), It.IsAny<IReadOnlyList<FamilyMemberChange>>()))
                .ReturnsAsync(true);
            _familyLog = World.Freeze<Mock<IFamilyLogService>>();
            _familyLog.Setup(s => s.AddAsync(FamilyId, It.IsAny<FamilyLogType>(), It.IsAny<object[]>()))
                .Callback<long, FamilyLogType, object[]>((_, type, arguments) => _logs.Add((type, arguments)))
                .Returns(Task.CompletedTask);
            _contribution = World.Freeze<Mock<IFamilyContributionService>>();
            World.PubSubHub.Setup(s => s.SendMessageAsync(It.IsAny<IMessage>())).Callback<IMessage>(_published.Add).ReturnsAsync(true);
            World.PubSubHub.Setup(s => s.GetOnlineCharacterIdsAsync()).ReturnsAsync(new HashSet<long>());
            _service = World.Create<FamilyManagementService>();
            _foundation = World.Create<FamilyFoundationService>();
            _session.Character.Family = _family;
            foreach (var session in new[] { _session, _secondFounder, _thirdFounder })
            {
                session.LastPackets.Clear();
            }
        }

        [TestMethod]
        public async Task TheHeadAppointsADeputy()
        {
            await new Spec("The head appointing a deputy is told, logged and shared")
                .Given(TheMasterAnswers_, FamilyAuthorityChange.Changed)
                .WhenAsync(TheSessionChangesTheAuthorityOfTheDeputyTo_, FamilyAuthority.Assistant)
                .Then(TheResultShouldBe_, FamilyAuthorityChange.Changed)
                .And(TheSessionShouldBeTold_, Game18NConstString.NewFamilyDeputyAppointed)
                .And(TheAuthorityChangeShouldBeLoggedAs_, FamilyAuthority.Assistant)
                .And(TheFamilyShouldBeRefreshedFor_, new[] { DeputyId })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PassingTheHeadshipRefreshesBothHeads()
        {
            await new Spec("Handing the family over refreshes the new head and the old one")
                .Given(TheMasterAnswers_, FamilyAuthorityChange.Changed)
                .WhenAsync(TheSessionChangesTheAuthorityOfTheDeputyTo_, FamilyAuthority.Head)
                .Then(TheSessionShouldBeTold_, Game18NConstString.FamilyHeadChanged)
                .And(TheFamilyShouldBeRefreshedForTheDeputyAndTheSession)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AppointingAKeeperIsAnnounced()
        {
            await new Spec("Appointing a keeper tells the actor a keeper was appointed")
                .Given(TheMasterAnswers_, FamilyAuthorityChange.Changed)
                .WhenAsync(TheSessionChangesTheAuthorityOfTheDeputyTo_, FamilyAuthority.Manager)
                .Then(TheSessionShouldBeTold_, Game18NConstString.NewFamilyKeeperAppointed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DemotingToMemberIsSharedWithoutAMessage()
        {
            await new Spec("Making someone a plain member is shared but announces nothing")
                .Given(TheMasterAnswers_, FamilyAuthorityChange.Changed)
                .WhenAsync(TheSessionChangesTheAuthorityOfTheDeputyTo_, FamilyAuthority.Member)
                .Then(TheSessionShouldBeToldNothing)
                .And(TheFamilyShouldBeRefreshedFor_, new[] { DeputyId })
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(FamilyAuthorityChange.NotAuthorized, Game18NConstString.NotAuthorized)]
        [DataRow(FamilyAuthorityChange.OnlyAssistantCanBecomeHead, Game18NConstString.OnlyFamilyDeputyCanBecomeHEad)]
        [DataRow(FamilyAuthorityChange.TooManyAssistants, Game18NConstString.CanNotAppointMoreDeputy)]
        [DataRow(FamilyAuthorityChange.TooManyManagers, Game18NConstString.MaxFamilyKeeper)]
        public async Task ARefusedChangeIsExplained(FamilyAuthorityChange refusal, Game18NConstString message)
        {
            await new Spec("A change the rules refuse is explained and neither logged nor shared")
                .Given(TheMasterAnswers_, refusal)
                .WhenAsync(TheSessionChangesTheAuthorityOfTheDeputyTo_, FamilyAuthority.Assistant)
                .Then(TheResultShouldBe_, refusal)
                .And(TheSessionShouldBeTold_, message)
                .And(NothingShouldBeLogged)
                .And(NothingShouldBePublished)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARefusedKeeperAppointmentNamesTheKeeper()
        {
            await new Spec("A keeper appointment the rules refuse says the session may not change keepers")
                .Given(TheMasterAnswers_, FamilyAuthorityChange.NotAuthorized)
                .WhenAsync(TheSessionChangesTheAuthorityOfTheDeputyTo_, FamilyAuthority.Manager)
                .Then(TheSessionShouldBeTold_, Game18NConstString.YouAreNotAuthorizedToChangeKeeper)
                .And(NothingShouldBePublished)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AChangeTheMasterDoesNotKnowReloadsTheFamily()
        {
            await new Spec("A change the master cannot place reloads the session's family")
                .Given(TheMasterAnswers_, FamilyAuthorityChange.NotInFamily)
                .WhenAsync(TheSessionChangesTheAuthorityOfTheDeputyTo_, FamilyAuthority.Assistant)
                .Then(TheResultShouldBe_, FamilyAuthorityChange.NotInFamily)
                .And(TheSessionShouldBeToldNothing)
                .And(TheFamilyShouldBeReloadedForTheSession)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneWithoutAFamilyChangesNoAuthority()
        {
            await new Spec("Someone without a family cannot change an authority")
                .Given(TheSessionHasNoFamily)
                .WhenAsync(TheSessionChangesTheAuthorityOfTheDeputyTo_, FamilyAuthority.Assistant)
                .Then(TheResultShouldBe_, FamilyAuthorityChange.NotInFamily)
                .And(TheMasterShouldNotBeAskedToChangeAnAuthority)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAuthorityIsChangedByName()
        {
            await new Spec("Naming a member changes that member's authority")
                .Given(TheMasterAnswers_, FamilyAuthorityChange.Changed)
                .WhenAsync(TheSessionChangesTheAuthorityOf_To_, DeputyName, FamilyAuthority.Manager)
                .Then(TheSessionShouldBeTold_, Game18NConstString.NewFamilyKeeperAppointed)
                .And(NoOneShouldBeReportedMissing)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnUnknownNameIsNotFound()
        {
            await new Spec("A name no character has is reported as not found")
                .WhenAsync(TheSessionChangesTheAuthorityOf_To_, "Nobody", FamilyAuthority.Manager)
                .Then(_ShouldBeReportedMissing, "Nobody")
                .And(TheMasterShouldNotBeAskedToChangeAnAuthority)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANameOutsideTheFamilyIsNotFound()
        {
            await new Spec("A character the master finds outside the family is reported as not found")
                .Given(TheMasterAnswers_, FamilyAuthorityChange.NotInFamily)
                .WhenAsync(TheSessionChangesTheAuthorityOf_To_, DeputyName, FamilyAuthority.Manager)
                .Then(_ShouldBeReportedMissing, DeputyName)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ABlankNameChangesNothing()
        {
            await new Spec("A blank name is ignored")
                .WhenAsync(TheSessionChangesTheAuthorityOf_To_, " ", FamilyAuthority.Manager)
                .Then(TheSessionShouldReceiveNothing)
                .And(TheMasterShouldNotBeAskedToChangeAnAuthority)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow("left")]
        [DataRow("returned")]
        [DataRow("master unavailable")]
        [DataRow("returned during the check")]
        public async Task TheLatestFamilyStatusSurvivesTheMemberLookup(string outcome)
        {
            TheDeputyIsConnected();
            var members = new TaskCompletionSource<IReadOnlyList<CharacterDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
            _familyService.Setup(s => s.GetMemberCharactersAsync(_family)).Returns(members.Task);
            var notice = World.Create<FamilyMemberConnectionDataMessageChannelCommunicationMessageHandler>();
            async Task ReadMembersAsync()
            {
                using var turn = await _session.PacketLock.AcquireAsync();
                await TheSessionAsksForTheMemberList();
            }

            var refresh = ReadMembersAsync();
            Assert.IsFalse(refresh.IsCompleted);
            if (outcome == "master unavailable")
            {
                TheMasterDoesNotAnswer();
            }
            else if (outcome != "returned")
            {
                World.PubSubHub.Setup(s => s.GetOnlineCharacterIdsAsync()).Returns(async () =>
                {
                    if (outcome == "returned during the check")
                    {
                        await notice.Handle(new FamilyMemberConnectionData
                        {
                            FamilyId = FamilyId, CharacterId = DeputyId, IsConnected = true
                        });
                    }

                    return new HashSet<long> { _sessionId };
                });
            }

            var departure = notice.Handle(new FamilyMemberConnectionData
            {
                FamilyId = FamilyId, CharacterId = DeputyId, IsConnected = false
            });
            var queued = departure.IsCompletedSuccessfully;
            members.SetResult([new CharacterDto { CharacterId = DeputyId, Name = DeputyName }]);
            await Task.WhenAll(refresh, departure);
            Assert.IsTrue(queued, "A slow list held up the next family notice.");
            Assert.IsTrue(Listed(DeputyId).IsConnected);
            if (outcome == "returned")
            {
                Assert.IsEmpty(_session.LastPackets.OfType<GconPacket>());
                return;
            }

            var last = _session.LastPackets.Last(p => p is GmbrPacket or GconPacket);
            var update = Assert.IsInstanceOfType<GconPacket>(last);
            Assert.AreEqual(outcome == "returned during the check", update.Members.NotNull().Single().NotNull().IsConnected);
        }

        [TestMethod]
        public async Task TheMemberListShowsWhoIsConnected()
        {
            await new Spec("The member list shows the family and marks the connected members")
                .Given(TheDeputyIsConnected)
                .WhenAsync(TheSessionAsksForTheMemberList)
                .Then(TheMemberListShouldMarkOnlyTheSessionAndTheDeputyConnected)
                .And(TheFamilyWindowShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMemberListShowsWhoPlaysHereWhileTheMasterDoesNotAnswer()
        {
            await new Spec("While the master does not answer, the member list marks the members on this channel as connected")
                .Given(TheMasterDoesNotAnswer)
                .WhenAsync(TheSessionAsksForTheMemberList)
                .Then(TheMemberListShouldMarkOnlyTheSessionConnected)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMemberListShowsWhenEachMemberJoinedAndHowLongTheyHaveBeenAway()
        {
            await new Spec("The member list carries the hour a member joined and the hours since they were online")
                .Given(TheMemberJoinedInMarchAndLeftTwoDaysAgo)
                .WhenAsync(TheSessionAsksForTheMemberList)
                .Then(TheMemberListShouldShowTheMembersDates)
                .And(AMemberWithoutDatesShouldShowNone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMemberListShowsTheLevelOfAMemberPlayingHereRatherThanTheSavedOne()
        {
            await new Spec("A member playing on this channel is listed with the level it has now")
                .Given(TheSessionLevelledUpAndChangedClassSinceItWasSaved)
                .WhenAsync(TheSessionAsksForTheMemberList)
                .Then(TheMemberListShouldShowTheSessionsCurrentLevelsAndClass)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneWithoutAFamilyGetsNoMemberList()
        {
            await new Spec("Someone without a family is sent no member list")
                .Given(TheSessionHasNoFamily)
                .WhenAsync(TheSessionAsksForTheMemberList)
                .Then(TheSessionShouldReceiveNothing)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ThreeFoundersAreAskedForAName()
        {
            await new Spec("A party of three eligible founders is asked for the family name")
                .Given(TheSessionIsInAPartyOfThreeEligibleFounders)
                .WhenAsync(TheSessionOffersToCreateAFamily)
                .Then(TheSessionShouldBeAskedForAFamilyName)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OneCannotFoundAFamilyAlone()
        {
            await new Spec("Founding a family needs three party members")
                .Given(TheSessionHasNoFamily)
                .WhenAsync(TheSessionOffersToCreateAFamily)
                .Then(TheSessionShouldBeToldThreeMembersAreNeeded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APartyOfTwoCannotFoundAFamily()
        {
            await new Spec("A party of two is told three members are needed")
                .Given(TheSessionIsInAPartyWithTheSecondFounderOnly)
                .WhenAsync(TheSessionOffersToCreateAFamily)
                .Then(TheSessionShouldBeToldThreeMembersAreNeeded)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheFoundersAreCheckedAgainWhenTheNameIsGiven()
        {
            await new Spec("A founder who joined another family before the name was given blocks the creation")
                .Given(TheSessionIsInAPartyOfThreeEligibleFounders)
                .And(TheSessionHas_Gold, CreationPrice)
                .And(TheSecondFounderHasAFamily)
                .WhenAsync(TheSessionCreatesTheFamily_, "Testers")
                .Then(TheSessionShouldBeTold_, Game18NConstString.OneMemberAlreadyHaveAFamily)
                .And(NoFamilyShouldBeCreated)
                .And(TheSessionShouldHave_Gold, CreationPrice)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFounderAlreadyInAFamilyBlocksTheCreation()
        {
            await new Spec("No founder may already have a family")
                .Given(TheSessionIsInAPartyOfThreeEligibleFounders)
                .And(TheSecondFounderHasAFamily)
                .WhenAsync(TheSessionOffersToCreateAFamily)
                .Then(TheSessionShouldBeTold_, Game18NConstString.OneMemberAlreadyHaveAFamily)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AnAdventurerFounderBlocksTheCreation()
        {
            await new Spec("Every founder must have left the adventurer class")
                .Given(TheSessionIsInAPartyOfThreeEligibleFounders)
                .And(TheThirdFounderIsAnAdventurer)
                .WhenAsync(TheSessionOffersToCreateAFamily)
                .Then(TheSessionShouldBeTold_, Game18NConstString.OneOrMoreMemberHaveToChangeClass)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FoundingAFamily()
        {
            await new Spec("Founding a family costs the gold, is announced to everyone and shared with the founders")
                .Given(TheSessionIsInAPartyOfThreeEligibleFounders)
                .And(TheSessionHas_Gold, CreationPrice + 5)
                .And(TheMasterCreatesTheFamily)
                .WhenAsync(TheSessionCreatesTheFamily_, "Testers")
                .Then(TheFamilyShouldBeCreatedWithTheSessionAsHeadAndTheOthersAsDeputies)
                .And(TheSessionShouldHave_Gold, 5L)
                .And(TheSessionShouldBeShown_Gold, 5L)
                .And(EveryoneShouldHearThat_WasCreated, "Testers")
                .And(TheNewFamilyShouldBeSharedWithTheFounders)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FoundingAFamilyNeedsTheGold()
        {
            await new Spec("Founding a family needs 200 000 gold")
                .Given(TheSessionIsInAPartyOfThreeEligibleFounders)
                .And(TheSessionHas_Gold, CreationPrice - 1)
                .WhenAsync(TheSessionCreatesTheFamily_, "Testers")
                .Then(TheSessionShouldBeTold_, Game18NConstString.NeedMoneyForFamily)
                .And(NoFamilyShouldBeCreated)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow("ab")]
        [DataRow("abcdefghijklmno")]
        public async Task AFamilyNameIsThreeToFourteenCharacters(string name)
        {
            await new Spec("A family name has between 3 and 14 characters")
                .Given(TheSessionIsInAPartyOfThreeEligibleFounders)
                .And(TheSessionHas_Gold, CreationPrice)
                .WhenAsync(TheSessionCreatesTheFamily_, name)
                .Then(TheSessionShouldBeTold_, Game18NConstString.FamilyNameTooShortOrTooLong)
                .And(NoFamilyShouldBeCreated)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow("Two Words")]
        [DataRow("Tab\tName")]
        public async Task AFamilyNameHasNoSpace(string name)
        {
            await new Spec("A family name with a character names cannot hold is refused")
                .Given(TheSessionIsInAPartyOfThreeEligibleFounders)
                .And(TheSessionHas_Gold, CreationPrice)
                .WhenAsync(TheSessionCreatesTheFamily_, name)
                .Then(TheSessionShouldBeTold_, Game18NConstString.InvalidCharacterInName)
                .And(NoFamilyShouldBeCreated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFamilyNameIsUnique()
        {
            await new Spec("A name another family has is refused")
                .Given(TheSessionIsInAPartyOfThreeEligibleFounders)
                .And(TheSessionHas_Gold, CreationPrice)
                .And(TheName_IsTaken, "Testers")
                .WhenAsync(TheSessionCreatesTheFamily_, "Testers")
                .Then(TheSessionShouldBeTold_, Game18NConstString.FamilyAlreadyExist)
                .And(NoFamilyShouldBeCreated)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFailedCreationCostsNothing()
        {
            await new Spec("A family the master fails to create costs nothing and is shared with no one")
                .Given(TheSessionIsInAPartyOfThreeEligibleFounders)
                .And(TheSessionHas_Gold, CreationPrice)
                .WhenAsync(TheSessionCreatesTheFamily_, "Testers")
                .Then(TheSessionShouldBeTold_, Game18NConstString.FamilyCreationFailed)
                .And(TheSessionShouldHave_Gold, CreationPrice)
                .And(NothingShouldBePublished)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheHeadIsAskedToConfirmTheDisband()
        {
            await new Spec("The head offering to disband is asked to confirm")
                .WhenAsync(TheSessionOffersToDisband)
                .Then(TheSessionShouldBeAskedToConfirmTheDisband)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheHeadCanOfferToDisband()
        {
            await new Spec("A deputy offering to disband is told only the head can")
                .Given(TheSessionIs_, FamilyAuthority.Assistant)
                .WhenAsync(TheSessionOffersToDisband)
                .Then(TheSessionShouldBeTold_, Game18NConstString.OnlyHeadCanDisbandFamily)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheHeadDisbandsTheFamily()
        {
            await new Spec("A disbanded family is announced to the head and shared with every member")
                .Given(TheMasterDisbands_, true)
                .WhenAsync(TheSessionDisbands)
                .Then(TheSessionShouldBeTold_, Game18NConstString.FamilyDisbanded)
                .And(TheFamilyShouldBeRefreshedForEveryMember)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADisbandTheMasterRefusesIsReported()
        {
            await new Spec("A disband the master refuses is reported and shared with no one")
                .Given(TheMasterDisbands_, false)
                .WhenAsync(TheSessionDisbands)
                .Then(TheSessionShouldBeTold_, Game18NConstString.FailedToDisbandFamily)
                .And(NothingShouldBePublished)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneWithoutAFamilyCannotDisband()
        {
            await new Spec("Someone without a family is told only the head can disband")
                .Given(TheSessionHasNoFamily)
                .WhenAsync(TheSessionDisbands)
                .Then(TheSessionShouldBeTold_, Game18NConstString.OnlyHeadCanDisbandFamily)
                .And(TheMasterShouldNotBeAskedToDisband)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheHeadSetsTheNotice()
        {
            await new Spec("The head's notice is trimmed, stored and shared")
                .WhenAsync(TheSessionSetsTheNotice_, "  welcome  ")
                .Then(TheNoticeShouldBeStoredAs_, "welcome")
                .And(TheNoticeShouldBe_, "welcome")
                .And(TheFamilyShouldBeRefreshedForEveryone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AKeeperSetsTheNoticeWhenTheFamilyAllowsIt()
        {
            await new Spec("A keeper the family lets write the notice sets it")
                .Given(TheSessionIs_, FamilyAuthority.Manager)
                .And(KeepersMayWriteTheNotice)
                .WhenAsync(TheSessionSetsTheNotice_, "welcome")
                .Then(TheNoticeShouldBeStoredAs_, "welcome")
                .And(TheNoticeShouldBe_, "welcome")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AKeeperCannotSetTheNoticeUnlessTheFamilyAllowsIt()
        {
            await new Spec("A keeper the family does not let write the notice is told so")
                .Given(TheSessionIs_, FamilyAuthority.Manager)
                .WhenAsync(TheSessionSetsTheNotice_, "welcome")
                .Then(TheSessionShouldBeTold_, Game18NConstString.NotAuthorizedToChangeNoticed)
                .And(NothingShouldBeStored)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberCannotSetTheNotice()
        {
            await new Spec("A plain member is told they may not change the notice")
                .Given(TheSessionIs_, FamilyAuthority.Member)
                .WhenAsync(TheSessionSetsTheNotice_, "welcome")
                .Then(TheSessionShouldBeTold_, Game18NConstString.NotAuthorizedToChangeNoticed)
                .And(NothingShouldBeStored)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANoticeOverTheLimitIsIgnored()
        {
            await new Spec("A notice over 255 characters is ignored")
                .WhenAsync(TheSessionSetsTheNotice_, new string('a', 256))
                .Then(NothingShouldBeStored)
                .And(TheNoticeShouldBe_, "old notice")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANoticeTheMasterRefusesReloadsTheFamily()
        {
            await new Spec("A notice the master refuses is not shown and reloads the family")
                .Given(TheMasterRefusesEveryUpdate)
                .WhenAsync(TheSessionSetsTheNotice_, "welcome")
                .Then(TheNoticeShouldBe_, "old notice")
                .And(TheFamilyShouldBeReloadedForTheSession)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AMemberWritesTheDailyMessage()
        {
            await new Spec("A daily message is stored, logged and rewarded")
                .Given(TheSessionIs_, FamilyAuthority.Member)
                .WhenAsync(TheSessionWritesTheDailyMessage_, " hello ")
                .Then(TheSessionsDailyMessageShouldBe_, "hello")
                .And(TheDailyMessageShouldBeLoggedAs_, "hello")
                .And(TheDailyMessageShouldBeRewarded_Times, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheDailyMessageIsWrittenOncePerDay()
        {
            await new Spec("A second daily message on the same day is refused")
                .Given(TheSessionHasWrittenItsDailyMessageToday)
                .WhenAsync(TheSessionWritesTheDailyMessage_, "hello")
                .Then(TheSessionShouldBeTold_, Game18NConstString.QuotePublished)
                .And(NothingShouldBeStored)
                .And(TheDailyMessageShouldBeRewarded_Times, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADailyMessageOverTheLimitIsIgnored()
        {
            await new Spec("A daily message over 255 characters is ignored")
                .WhenAsync(TheSessionWritesTheDailyMessage_, new string('a', 256))
                .Then(NothingShouldBeStored)
                .And(NothingShouldBeLogged)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADailyMessageTheMasterRefusesReloadsTheFamily()
        {
            await new Spec("A daily message the master refuses is neither logged nor rewarded")
                .Given(TheMasterRefusesEveryUpdate)
                .WhenAsync(TheSessionWritesTheDailyMessage_, "hello")
                .Then(NothingShouldBeLogged)
                .And(TheDailyMessageShouldBeRewarded_Times, 0)
                .And(TheFamilyShouldBeReloadedForTheSession)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheHeadGivesATitle()
        {
            await new Spec("The head's title is stored, shown and shared")
                .WhenAsync(TheSessionGivesTheTitle_To_, FamilyMemberRank.Brother, DeputyName)
                .Then(TheDeputysTitleShouldBe_, FamilyMemberRank.Brother)
                .And(TheFamilyShouldBeRefreshedForEveryone)
                .And(TheDeputyShouldBeToldOfTheTitle)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheHeadGivesTitles()
        {
            await new Spec("A deputy cannot give a title")
                .Given(TheSessionIs_, FamilyAuthority.Assistant)
                .WhenAsync(TheSessionGivesTheTitle_To_, FamilyMemberRank.Brother, DeputyName)
                .Then(NothingShouldBeStored)
                .And(TheSessionShouldReceiveNothing)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATitleForSomeoneUnknownIsNotFound()
        {
            await new Spec("A title for a name no member has is reported as not found")
                .WhenAsync(TheSessionGivesTheTitle_To_, FamilyMemberRank.Brother, "Nobody")
                .Then(_ShouldBeReportedMissing, "Nobody")
                .And(NothingShouldBeStored)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ATitleTheMasterRefusesReloadsTheFamily()
        {
            await new Spec("A title the master refuses is not shown and reloads the family")
                .Given(TheMasterRefusesEveryUpdate)
                .WhenAsync(TheSessionGivesTheTitle_To_, FamilyMemberRank.Brother, DeputyName)
                .Then(TheDeputysTitleShouldBe_, FamilyMemberRank.OldUncle)
                .And(TheFamilyShouldBeReloadedForTheSession)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheHeadsGenderResetsEveryTitle()
        {
            await new Spec("Changing the head's gender stores it and clears every title")
                .WhenAsync(TheSessionSetsTheHeadGenderTo_, GenderType.Female)
                .Then(TheHeadGenderShouldBeStoredAs_WithEveryTitleCleared, GenderType.Female)
                .And(TheHeadGenderShouldBe_, GenderType.Female)
                .And(EveryTitleShouldBeCleared)
                .And(TheFamilyShouldBeRefreshedForEveryone)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyTheHeadSetsTheHeadGender()
        {
            await new Spec("A deputy cannot change the head's gender")
                .Given(TheSessionIs_, FamilyAuthority.Assistant)
                .WhenAsync(TheSessionSetsTheHeadGenderTo_, GenderType.Female)
                .Then(NothingShouldBeStored)
                .And(TheHeadGenderShouldBe_, GenderType.Male)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AHeadGenderTheMasterRefusesKeepsTheTitles()
        {
            await new Spec("A gender change the master refuses keeps the titles and reloads the family")
                .Given(TheMasterRefusesEveryUpdate)
                .WhenAsync(TheSessionSetsTheHeadGenderTo_, GenderType.Female)
                .Then(TheDeputysTitleShouldBe_, FamilyMemberRank.OldUncle)
                .And(TheHeadGenderShouldBe_, GenderType.Male)
                .And(TheFamilyShouldBeReloadedForTheSession)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DismissingAKeeperTellsTheActor()
        {
            await new Spec("Dismissing a keeper by command takes the rank back and says so")
                .Given(TheMasterAnswers_, FamilyAuthorityChange.Changed)
                .And(TheDeputyIs_Instead, FamilyAuthority.Manager)
                .WhenAsync(TheSessionDismissesTheKeeper_, DeputyName)
                .Then(TheSessionShouldBeTold_, Game18NConstString.Dismissed1)
                .And(TheAuthorityChangeShouldBeLoggedAs_, FamilyAuthority.Member)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task DismissingAKeeperLeavesADeputyAlone()
        {
            await new Spec("A deputy is not a keeper to dismiss")
                .WhenAsync(TheSessionDismissesTheKeeper_, DeputyName)
                .Then(_ShouldBeReportedMissing, DeputyName)
                .And(TheMasterShouldNotBeAskedToChangeAnAuthority)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task NamingADeputyAgainTakesTheRankBack()
        {
            await new Spec("Naming someone who is a deputy already makes them a member again")
                .Given(TheMasterAnswers_, FamilyAuthorityChange.Changed)
                .WhenAsync(TheSessionNamesTheDeputy_InsteadOf_, DeputyName, (string?)null)
                .Then(TheSessionShouldBeTold_, Game18NConstString.Dismissed1)
                .And(TheAuthorityChangeShouldBeLoggedAs_, FamilyAuthority.Member)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ANewDeputyTakesThePlaceOfTheOneNamedSecond()
        {
            await new Spec("Replacing a deputy tells the head, logs both ranks and refreshes both members")
                .Given(TheMasterReplacesTheDeputy)
                .WhenAsync(TheSessionNamesTheDeputy_InsteadOf_, MemberName, (string?)DeputyName)
                .Then(TheSessionShouldBeTold_, Game18NConstString.NewFamilyDeputyAppointed)
                .And(BothRanksShouldBeLogged)
                .And(TheFamilyShouldBeRefreshedFor_, new[] { MemberId, DeputyId })
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ADeputyCannotTakeThePlaceOfAnother()
        {
            await new Spec("Replacing a deputy with the other deputy is refused and changes nobody")
                .Given(TheMemberIsADeputyToo)
                .WhenAsync(TheSessionNamesTheDeputy_InsteadOf_, MemberName, (string?)DeputyName)
                .Then(TheSessionShouldBeTold_, Game18NConstString.CanNotAppointMoreDeputy)
                .And(NothingShouldBeLogged)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyADeputyCanBeReplaced()
        {
            await new Spec("A second name that is no deputy is refused")
                .WhenAsync(TheSessionNamesTheDeputy_InsteadOf_, DeputyName, (string?)MemberName)
                .Then(_ShouldBeReportedMissing, MemberName)
                .And(NothingShouldBeLogged)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AFounderStillWaitingStopsTheFounding()
        {
            await new Spec("Someone who left a family less than a day ago cannot found one")
                .Given(TheSessionIsInAPartyOfThreeEligibleFounders)
                .And(TheSessionHas_Gold, CreationPrice)
                .And(TheSecondFounderIsStillWaiting)
                .WhenAsync(TheSessionOffersToCreateAFamily)
                .Then(TheSessionShouldBeToldTheSecondFounderCannotFoundAFamily)
                .ExecuteAsync();
        }

        private void TheDeputyIs_Instead(FamilyAuthority authority) =>
            _family.Members.Single(s => s.CharacterId == DeputyId).Authority = authority;

        private void TheMemberIsADeputyToo() =>
            _family.Members.Single(s => s.CharacterId == MemberId).Authority = FamilyAuthority.Assistant;

        private void TheSecondFounderIsStillWaiting() =>
            _familyService.Setup(s => s.IsWaitingAsync(_secondFounderId)).ReturnsAsync(true);

        private void TheMasterReplacesTheDeputy() =>
            _familyService.Setup(s => s.ReplaceDeputyAsync(_family, _sessionId, MemberId, DeputyId))
                .ReturnsAsync(FamilyAuthorityChange.Changed);

        private Task TheSessionDismissesTheKeeper_(string name) => _service.DismissKeeperAsync(_session, name);

        private Task TheSessionNamesTheDeputy_InsteadOf_(string name, string? replacedName) =>
            _service.ChangeDeputyAsync(_session, name, replacedName);

        private void BothRanksShouldBeLogged()
        {
            Assert.AreEqual(2, _logs.Count);
            CollectionAssert.AreEqual(new object[] { _session.Character.Name, (byte)FamilyAuthority.Assistant, MemberName }, _logs[0].Arguments);
            CollectionAssert.AreEqual(new object[] { _session.Character.Name, (byte)FamilyAuthority.Member, DeputyName }, _logs[1].Arguments);
        }

        private void TheSessionShouldBeToldTheSecondFounderCannotFoundAFamily()
        {
            var refusal = _session.LastPackets.OfType<Infoi2Packet>().Single();
            Assert.AreEqual(Game18NConstString.CannotFoundFamily, refusal.Message);
            Assert.AreEqual(_secondFounder.Character.Name, refusal.Game18NArguments[0]);
            Assert.IsFalse(_session.LastPackets.OfType<InboxPacket>().Any());
        }

        private void TheMasterAnswers_(FamilyAuthorityChange answer) =>
            _familyService.Setup(s => s.ChangeAuthorityAsync(_family, _sessionId, DeputyId, It.IsAny<FamilyAuthority>()))
                .ReturnsAsync(answer);

        private void TheSessionHasNoFamily() => _session.Character.Family = null;

        private void TheSessionIs_(FamilyAuthority authority) =>
            _family.Members.Single(s => s.CharacterId == _sessionId).Authority = authority;

        private void TheMasterRefusesEveryUpdate() =>
            _familyService.Setup(s => s.UpdateAsync(FamilyId, It.IsAny<long>(), It.IsAny<FamilyChange?>(), It.IsAny<IReadOnlyList<FamilyMemberChange>>()))
                .ReturnsAsync(false);

        private void TheMasterDoesNotAnswer() =>
            World.PubSubHub.Setup(s => s.GetOnlineCharacterIdsAsync()).ThrowsAsync(new MasterUnavailableException("GetOnlineCharacterIdsRequest"));

        private void TheDeputyIsConnected() =>
            World.PubSubHub.Setup(s => s.GetOnlineCharacterIdsAsync()).ReturnsAsync(new HashSet<long> { _sessionId, DeputyId });

        private void TheSessionIsInAPartyOfThreeEligibleFounders()
        {
            var party = new Group(GroupType.Group, World.SessionGroupFactory);
            foreach (var founder in new[] { _session, _secondFounder, _thirdFounder })
            {
                founder.Character.Family = null;
                founder.Character.Class = CharacterClassType.Swordsman;
                founder.Character.JoinGroup(party);
            }
        }

        private void TheSessionIsInAPartyWithTheSecondFounderOnly()
        {
            var party = new Group(GroupType.Group, World.SessionGroupFactory);
            foreach (var founder in new[] { _session, _secondFounder })
            {
                founder.Character.Family = null;
                founder.Character.Class = CharacterClassType.Swordsman;
                founder.Character.JoinGroup(party);
            }
        }

        private void KeepersMayWriteTheNotice() => _family.ManagerCanNotice = true;

        private void TheSecondFounderHasAFamily() => _secondFounder.Character.Family = new Family { FamilyId = 77 };

        private void TheThirdFounderIsAnAdventurer() => _thirdFounder.Character.Class = CharacterClassType.Adventurer;

        private void TheSessionHas_Gold(long gold) => _session.Character.Gold = gold;

        private void TheMasterCreatesTheFamily() =>
            _familyService.Setup(s => s.CreateAsync("Testers", 50, _sessionId, It.IsAny<IEnumerable<long>>()))
                .ReturnsAsync(FamilyId);

        private void TheName_IsTaken(string name) => _familyService.Setup(s => s.IsNameTakenAsync(name)).ReturnsAsync(true);

        private void TheMasterDisbands_(bool disbands) =>
            _familyService.Setup(s => s.DisbandAsync(_family, _sessionId)).ReturnsAsync(disbands);

        private void TheSessionHasWrittenItsDailyMessageToday()
        {
            var name = _session.Character.Name;
            _familyLog.Setup(s => s.HasWrittenDailyMessageTodayAsync(FamilyId, name)).ReturnsAsync(true);
        }

        private async Task TheSessionChangesTheAuthorityOfTheDeputyTo_(FamilyAuthority authority) =>
            _result = await _service.ChangeAuthorityAsync(_session, DeputyId, authority);

        private Task TheSessionChangesTheAuthorityOf_To_(string name, FamilyAuthority authority) =>
            _service.ChangeAuthorityAsync(_session, name, authority);

        private Task TheSessionAsksForTheMemberList() => _service.SendMemberListAsync(_session);

        private Task TheSessionOffersToCreateAFamily() => _foundation.OfferCreationAsync(_session);

        private Task TheSessionCreatesTheFamily_(string name) => _foundation.CreateAsync(_session, name);

        private Task TheSessionOffersToDisband() => _foundation.OfferDisbandAsync(_session);

        private Task TheSessionDisbands() => _foundation.DisbandAsync(_session);

        private Task TheSessionSetsTheNotice_(string notice) => _service.SetNoticeAsync(_session, notice);

        private Task TheSessionWritesTheDailyMessage_(string message) => _service.SetDailyMessageAsync(_session, message);

        private Task TheSessionGivesTheTitle_To_(FamilyMemberRank rank, string name) => _service.SetTitleAsync(_session, name, rank);

        private Task TheSessionSetsTheHeadGenderTo_(GenderType gender) => _service.SetHeadGenderAsync(_session, gender);

        private void TheResultShouldBe_(FamilyAuthorityChange expected) => Assert.AreEqual(expected, _result);

        private void TheSessionShouldBeTold_(Game18NConstString message) =>
            Assert.AreEqual(message, _session.LastPackets.OfType<InfoiPacket>().Single().Message);

        private void TheSessionShouldBeToldNothing() => Assert.IsFalse(_session.LastPackets.OfType<InfoiPacket>().Any());

        private void TheSessionShouldReceiveNothing() => Assert.AreEqual(0, _session.LastPackets.Count);

        private void _ShouldBeReportedMissing(string name)
        {
            var missing = _session.LastPackets.OfType<Infoi2Packet>().Single();
            Assert.AreEqual(Game18NConstString.CanNotFind, missing.Message);
            Assert.AreEqual(name, missing.Game18NArguments[0]);
        }

        private void NoOneShouldBeReportedMissing() => Assert.IsFalse(_session.LastPackets.OfType<Infoi2Packet>().Any());

        private void TheAuthorityChangeShouldBeLoggedAs_(FamilyAuthority authority)
        {
            var log = _logs.Single();
            Assert.AreEqual(FamilyLogType.AuthorityChanged, log.Type);
            CollectionAssert.AreEqual(new object[] { _session.Character.Name, (byte)authority, DeputyName }, log.Arguments);
        }

        private void NothingShouldBeLogged() => Assert.AreEqual(0, _logs.Count);

        private void NothingShouldBePublished() => Assert.AreEqual(0, _published.Count);

        private FamilyChangedData Published() => _published.OfType<FamilyChangedData>().Single();

        private void TheFamilyShouldBeRefreshedFor_(long[] characterIds)
        {
            var changed = Published();
            Assert.AreEqual(FamilyId, changed.FamilyId);
            CollectionAssert.AreEquivalent(characterIds, changed.CharacterIds);
        }

        private void TheFamilyShouldBeRefreshedForTheDeputyAndTheSession() =>
            TheFamilyShouldBeRefreshedFor_(new[] { DeputyId, _sessionId });

        private void TheFamilyShouldBeReloadedForTheSession() =>
            TheFamilyShouldBeRefreshedFor_(new[] { _sessionId });

        private void TheFamilyShouldBeRefreshedForEveryMember() =>
            TheFamilyShouldBeRefreshedFor_(new[] { _sessionId, DeputyId, MemberId });

        private void TheDeputyShouldBeToldOfTheTitle() =>
            Assert.AreEqual(DeputyId, _published.OfType<FamilyChangedData>().Single().TitledCharacterId);

        private void TheFamilyShouldBeRefreshedForEveryone() => TheFamilyShouldBeRefreshedFor_([]);

        private void TheMasterShouldNotBeAskedToChangeAnAuthority() =>
            _familyService.Verify(s => s.ChangeAuthorityAsync(It.IsAny<Family>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<FamilyAuthority>()), Times.Never);

        private void TheMemberJoinedInMarchAndLeftTwoDaysAgo()
        {
            _family.Members.Single(s => s.CharacterId == MemberId).JoinedAt =
                ServerCalendar.Local.ToInstant(new LocalDateTime(2026, 3, 9, 7, 45));
            _familyService.Setup(s => s.GetMemberCharactersAsync(_family)).ReturnsAsync(new List<CharacterDto>
            {
                new() { CharacterId = DeputyId, Name = DeputyName },
                new() { CharacterId = MemberId, Name = MemberName, LastOnlineAt = World.Clock.GetCurrentInstant() - Duration.FromMinutes(50 * 60 + 59) }
            });
        }

        private GmbrSubPacket Listed(long characterId) =>
            _session.LastPackets.OfType<GmbrPacket>().Single().Members.NotNull().Single(s => s?.CharacterId == characterId).NotNull();

        private void TheMemberListShouldShowTheMembersDates()
        {
            Assert.AreEqual(26030907, Listed(MemberId).JoinedAt);
            Assert.AreEqual(50, Listed(MemberId).HoursOffline);
        }

        private void AMemberWithoutDatesShouldShowNone()
        {
            Assert.AreEqual(0, Listed(DeputyId).JoinedAt);
            Assert.AreEqual(-1, Listed(DeputyId).HoursOffline);
        }

        private void TheMemberListShouldMarkOnlyTheSessionConnected()
        {
            var connected = _session.LastPackets.OfType<GmbrPacket>().Single().Members.NotNull().Select(s => s.NotNull()).Where(s => s.IsConnected);
            Assert.AreEqual(_sessionId, connected.Single().CharacterId);
        }

        private void TheMemberListShouldMarkOnlyTheSessionAndTheDeputyConnected()
        {
            var members = _session.LastPackets.OfType<GmbrPacket>().Single().Members.NotNull().Select(s => s.NotNull()).ToList();
            Assert.AreEqual(3, members.Count);
            Assert.IsTrue(members.Single(s => s.CharacterId == _sessionId).IsConnected);
            Assert.IsTrue(members.Single(s => s.CharacterId == DeputyId).IsConnected);
            Assert.IsFalse(members.Single(s => s.CharacterId == MemberId).IsConnected);
        }

        private void TheSessionLevelledUpAndChangedClassSinceItWasSaved()
        {
            _session.Character.Level = 55;
            _session.Character.HeroLevel = 3;
            _session.Character.Class = CharacterClassType.Swordsman;
        }

        private void TheMemberListShouldShowTheSessionsCurrentLevelsAndClass()
        {
            var member = _session.LastPackets.OfType<GmbrPacket>().Single().Members.NotNull()
                .Single(s => s.NotNull().CharacterId == _sessionId).NotNull();
            Assert.AreEqual((byte)55, member.Level);
            Assert.AreEqual((byte)3, member.HeroLevel);
            Assert.AreEqual(CharacterClassType.Swordsman, member.Class);
        }

        private void TheFamilyWindowShouldBeSent()
        {
            Assert.AreEqual(1, _session.LastPackets.OfType<GInfoPacket>().Count());
            Assert.AreEqual(1, _session.LastPackets.OfType<GmsgPacket>().Count());
            Assert.AreEqual(1, _session.LastPackets.OfType<GexpPacket>().Count());
        }

        private void TheSessionShouldBeAskedForAFamilyName()
        {
            var inbox = _session.LastPackets.OfType<InboxPacket>().Single();
            Assert.AreEqual(Game18NConstString.EnterFamilyName, inbox.Message);
            Assert.AreEqual(14, (int)inbox.MaxLength);
        }

        private void TheSessionShouldBeToldThreeMembersAreNeeded()
        {
            var needed = _session.LastPackets.OfType<Infoi2Packet>().Single();
            Assert.AreEqual(Game18NConstString.NeedThreeMember, needed.Message);
            Assert.AreEqual(3, needed.Game18NArguments[0]);
        }

        private void TheFamilyShouldBeCreatedWithTheSessionAsHeadAndTheOthersAsDeputies() =>
            _familyService.Verify(s => s.CreateAsync("Testers", 50, _sessionId,
                It.Is<IEnumerable<long>>(deputies => deputies.OrderBy(d => d).SequenceEqual(
                    new[] { _secondFounderId, _thirdFounderId }.OrderBy(d => d)))), Times.Once);

        private void NoFamilyShouldBeCreated() =>
            _familyService.Verify(s => s.CreateAsync(It.IsAny<string>(), It.IsAny<byte>(), It.IsAny<long>(), It.IsAny<IEnumerable<long>>()), Times.Never);

        private void TheSessionShouldHave_Gold(long gold) => Assert.AreEqual(gold, _session.Character.Gold);

        private void TheSessionShouldBeShown_Gold(long gold) =>
            Assert.AreEqual(gold, _session.LastPackets.OfType<GoldPacket>().Single().Gold);

        private void EveryoneShouldHearThat_WasCreated(string name)
        {
            foreach (var session in new[] { _session, _secondFounder, _thirdFounder })
            {
                var created = session.LastPackets.OfType<Msgi2Packet>().Single();
                Assert.AreEqual(Game18NConstString.FamilyCreated, created.Message);
                Assert.AreEqual(name, created.Game18NArguments[0]);
            }
        }

        private void TheNewFamilyShouldBeSharedWithTheFounders() =>
            TheFamilyShouldBeRefreshedFor_(new[]
            {
                _sessionId, _secondFounderId, _thirdFounderId
            });

        private void TheSessionShouldBeAskedToConfirmTheDisband()
        {
            var question = _session.LastPackets.OfType<QnaiPacket>().Single();
            Assert.AreEqual(Game18NConstString.AreYouSureToDisbandFamily, question.Question);
            Assert.IsInstanceOfType<NosCore.Packets.ClientPackets.Families.FamilyDismissPacket>(question.YesPacket);
        }

        private void TheMasterShouldNotBeAskedToDisband() =>
            _familyService.Verify(s => s.DisbandAsync(It.IsAny<Family>(), It.IsAny<long>()), Times.Never);

        private void TheNoticeShouldBeStoredAs_(string notice) =>
            _familyService.Verify(s => s.UpdateAsync(FamilyId, _sessionId,
                It.Is<FamilyChange?>(c => c != null && c.FamilyMessage == notice), It.Is<IReadOnlyList<FamilyMemberChange>>(m => m.Count == 0)), Times.Once);

        private void TheNoticeShouldBe_(string notice) => Assert.AreEqual(notice, _family.FamilyMessage);

        private void NothingShouldBeStored() =>
            _familyService.Verify(s => s.UpdateAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<FamilyChange?>(), It.IsAny<IReadOnlyList<FamilyMemberChange>>()), Times.Never);

        private void TheSessionsDailyMessageShouldBe_(string message) =>
            Assert.AreEqual(message, _family.Members.Single(s => s.CharacterId == _sessionId).DailyMessage);

        private void TheDailyMessageShouldBeLoggedAs_(string message)
        {
            var log = _logs.Single();
            Assert.AreEqual(FamilyLogType.DailyMessage, log.Type);
            CollectionAssert.AreEqual(new object[] { _session.Character.Name, message }, log.Arguments);
        }

        private void TheDailyMessageShouldBeRewarded_Times(int times) =>
            _contribution.Verify(s => s.DailyMessageWrittenAsync(FamilyId), Times.Exactly(times));

        private void TheDeputysTitleShouldBe_(FamilyMemberRank rank) =>
            Assert.AreEqual(rank, _family.Members.Single(s => s.CharacterId == DeputyId).Rank);

        private void TheHeadGenderShouldBeStoredAs_WithEveryTitleCleared(GenderType gender) =>
            _familyService.Verify(s => s.UpdateAsync(FamilyId, _sessionId,
                It.Is<FamilyChange?>(c => c != null && c.FamilyHeadGender == gender),
                It.Is<IReadOnlyList<FamilyMemberChange>>(m => m.Count == 3 && m.All(c => c.Rank == FamilyMemberRank.Nothing))), Times.Once);

        private void TheHeadGenderShouldBe_(GenderType gender) => Assert.AreEqual(gender, _family.FamilyHeadGender);

        private void EveryTitleShouldBeCleared() =>
            Assert.IsTrue(_family.Members.All(s => s.Rank == FamilyMemberRank.Nothing));
    }
}
