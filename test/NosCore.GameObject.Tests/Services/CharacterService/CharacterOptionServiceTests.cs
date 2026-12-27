//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.CharacterService;
using NosCore.GameObject.Services.GroupService;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Player;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using SpecLight;
using NosCore.GameObject.Ecs.Extensions;
using System;
using System.Linq;
using System.Threading.Tasks;
using NosCore.Data.Enumerations.I18N;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Tests.Services.CharacterService
{
    [TestClass]
    public class CharacterOptionServiceTests
    {
        private TestWorld World;
        private CharacterOptionService Service;
        private ClientSession Session;
        private Mock<IPubSubHub> PubSubHub;

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            Session = await World.CreateSessionAsync();
            PubSubHub = World.Freeze<Mock<IPubSubHub>>();
            World.Inject<IGroupLootService>(World.GroupLootService);
            Service = World.Create<CharacterOptionService>();
        }

        [TestMethod]
        public async Task TurningExchangeOffBlocksTrades()
        {
            await new Spec("Turning the exchange option off blocks trades")
                .WhenAsync(SettingOption_To_, GopPacketType.ExchangeBlocked, false)
                .Then(ExchangeShouldBeBlocked_, true)
                .And(MessageShouldBe_, Game18NConstString.TradeBlocked)
                .And(StatOptionBit_ShouldBe_, GopPacketType.ExchangeBlocked, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TurningExchangeOnAllowsTrades()
        {
            await new Spec("Turning the exchange option on allows trades again")
                .Given(ExchangeIsBlocked)
                .WhenAsync(SettingOption_To_, GopPacketType.ExchangeBlocked, true)
                .Then(ExchangeShouldBeBlocked_, false)
                .And(MessageShouldBe_, Game18NConstString.TradeAllowed)
                .And(StatOptionBit_ShouldBe_, GopPacketType.ExchangeBlocked, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TurningGroupOffBlocksGroupRequests()
        {
            await new Spec("Turning the party option off blocks group requests")
                .WhenAsync(SettingOption_To_, GopPacketType.GroupRequestBlocked, false)
                .Then(GroupRequestsShouldBeBlocked)
                .And(MessageShouldBe_, Game18NConstString.GroupRequestBlocked)
                .And(StatOptionBit_ShouldBe_, GopPacketType.GroupRequestBlocked, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TurningWhisperOffTellsTheMasterServer()
        {
            await new Spec("Turning the whisper option off is published to the master server")
                .WhenAsync(SettingOption_To_, GopPacketType.WhisperBlocked, false)
                .Then(MessageShouldBe_, Game18NConstString.WhisperBlocked)
                .And(SubscriberShouldBePublishedWithWhisperBlocked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TurningFriendOffTellsTheMasterServer()
        {
            await new Spec("Turning the friend option off is published to the master server")
                .WhenAsync(SettingOption_To_, GopPacketType.FriendRequestBlocked, false)
                .Then(MessageShouldBe_, Game18NConstString.FriendBlocked)
                .And(SubscriberShouldBePublishedWithFriendRequestBlocked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TickingRejectFriendTellsTheMasterServerAndLeavesTheOptionAlone()
        {
            await new Spec("Ticking reject friend is published to the master server and leaves the stored option as it was")
                .WhenAsync(TickingRejectFriend)
                .Then(SubscriberShouldBePublishedWithFriendRequestBlocked)
                .And(FriendOptionShouldBeOn)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RejectFriendIsNotTickedWhenTheMasterServerIsAway()
        {
            await new Spec("Reject friend stays unticked when the master server cannot be told")
                .Given(MasterServerDoesNotAnswer)
                .WhenAsync(TickingRejectFriendFails)
                .Then(FriendRequestsShouldNotBeRejected)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task RejectedMasterUpdateStillAppliesLocally()
        {
            await new Spec("A whisper option the master server rejects still applies on this channel")
                .Given(MasterServerRejectsUpdates)
                .WhenAsync(SettingOption_To_, GopPacketType.WhisperBlocked, false)
                .Then(WhispersShouldBeBlocked)
                .And(MessageShouldBe_, Game18NConstString.WhisperBlocked)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BlockingEmoticonsIsStored()
        {
            await new Spec("Blocking emoticons is stored and echoed in the stat packet")
                .WhenAsync(SettingOption_To_, GopPacketType.EmoticonsBlocked, true)
                .Then(EmoticonsShouldBeBlocked)
                .And(MessageShouldBe_, Game18NConstString.SmileysDisabled)
                .And(StatOptionBit_ShouldBe_, GopPacketType.EmoticonsBlocked, true)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(false, Game18NConstString.UIElementsAreNowLocked)]
        [DataRow(true, Game18NConstString.UIElementsAreNowUnlocked)]
        public async Task LockingTheInterfaceIsSaid(bool wasLocked, Game18NConstString said)
        {
            await new Spec("Clicking the interface lock, which sends the state before the click, says the new state")
                .WhenAsync(SettingOption_To_, GopPacketType.LockInterface, wasLocked)
                .Then(MessageShouldBe_, said)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task BlockingHeroChatIsStored()
        {
            await new Spec("Blocking hero chat is stored and echoed in the stat packet")
                .WhenAsync(SettingOption_To_, GopPacketType.HeroChatBlocked, true)
                .Then(HeroChatShouldBeBlocked)
                .And(MessageShouldBe_, Game18NConstString.SpeakerDisabled)
                .And(StatOptionBit_ShouldBe_, GopPacketType.HeroChatBlocked, true)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(GopPacketType.PetAutoRelive, true, false)]
        [DataRow(GopPacketType.PetAutoRelive, false, true)]
        [DataRow(GopPacketType.PartnerAutoRelive, true, false)]
        [DataRow(GopPacketType.PartnerAutoRelive, false, true)]
        public async Task AMatesRevivalSetsItsStatBitWhileOff(GopPacketType option, bool revives, bool bit)
        {
            await new Spec("The stat bit of a mate's revival after death is set while the revival is off")
                .WhenAsync(SettingOption_To_, option, revives)
                .Then(StatOptionBit_ShouldBe_, option, bit)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LockingMouseAimClearsItsStatBit()
        {
            await new Spec("Locking the mouse aim clears its bit in the stat packet")
                .WhenAsync(SettingOption_To_, GopPacketType.MouseAimLock, true)
                .Then(MouseAimShouldBeLocked)
                .And(StatOptionBit_ShouldBe_, GopPacketType.MouseAimLock, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TurningFamilyOffBlocksFamilyInvites()
        {
            await new Spec("Turning the family option off is stored")
                .WhenAsync(SettingOption_To_, GopPacketType.FamilyRequestBlocked, false)
                .Then(FamilyRequestsShouldBeBlocked)
                .And(MessageShouldBe_, Game18NConstString.FamilyBlocked)
                .And(StatOptionBit_ShouldBe_, GopPacketType.FamilyRequestBlocked, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TickingHatIsInvisibleHidesTheHat()
        {
            await new Spec("Ticking hat is invisible, which sends the unticked state, makes the hat invisible")
                .WhenAsync(SettingOption_To_, GopPacketType.HatInVisible, false)
                .Then(HatShouldBeInvisible_, true)
                .And(StatOptionBit_ShouldBe_, GopPacketType.HatInVisible, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UntickingHatIsInvisibleShowsTheHatAgain()
        {
            await new Spec("Unticking hat is invisible, which sends the ticked state, shows the hat again")
                .Given(HatIsInvisible)
                .WhenAsync(SettingOption_To_, GopPacketType.HatInVisible, true)
                .Then(HatShouldBeInvisible_, false)
                .And(StatOptionBit_ShouldBe_, GopPacketType.HatInVisible, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TickingLockUiLocksTheInterface()
        {
            await new Spec("Ticking lock UI, which sends the unticked state, locks the interface")
                .WhenAsync(SettingOption_To_, GopPacketType.LockInterface, false)
                .Then(InterfaceShouldBeLocked)
                .And(StatOptionBit_ShouldBe_, GopPacketType.LockInterface, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TickingToggleCdIsStoredOnItsOwnStatBit()
        {
            await new Spec("Ticking toggle CD, which sends the unticked state, is stored and sent on its own stat bit")
                .WhenAsync(SettingOption_To_, GopPacketType.ToggleCooldown, false)
                .Then(ToggleCooldownShouldBe_, true)
                .And(StatOptionBit_ShouldBe_, GopPacketType.ToggleCooldown, true)
                .And(StatOptionBit_ShouldBe_, GopPacketType.LockInterface, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UntickingToggleHpClearsItsStatBit()
        {
            await new Spec("Unticking toggle HP, which sends the ticked state, clears its stat bit")
                .Given(ToggleHpIsTicked)
                .WhenAsync(SettingOption_To_, GopPacketType.ToggleHp, true)
                .Then(ToggleHpShouldBe_, false)
                .And(StatOptionBit_ShouldBe_, GopPacketType.ToggleHp, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task EveryOptionIsStoredAndEchoed()
        {
            await new Spec("Every option of the window is stored and echoed in the stat packet")
                .WhenAsync(TogglingEveryOption)
                .Then(EveryOptionShouldBeStoredAndEchoed)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UnknownOptionIsIgnored()
        {
            await new Spec("An option the client window does not have sends nothing back")
                .WhenAsync(SettingOption_To_, (GopPacketType)99, true)
                .Then(NothingShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LootingModeOutsideAPartyIsStored()
        {
            await new Spec("Outside a party the looting option is stored and its mode shown")
                .WhenAsync(SettingOption_To_, GopPacketType.GroupSharing, false)
                .Then(LootIsSharedAsAGroup_, true)
                .And(MessageShouldBe_, Game18NConstString.LootShareInGroup)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task LootByOrderIsTheButtonsSetValue()
        {
            await new Spec("The loot by order button switches a party master's party to loot in turn")
                .GivenAsync(TheCharacterLeadsAParty)
                .AndAsync(SettingOption_To_, GopPacketType.GroupSharing, false)
                .WhenAsync(SettingOption_To_, GopPacketType.GroupSharing, true)
                .Then(LootIsSharedAsAGroup_, false)
                .And(ThePartyIsTold_, Game18NConstString.LootInTurnChanged)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OnlyThePartyMasterChangesTheLootingMode()
        {
            await new Spec("A party member who is not the master cannot change the looting mode")
                .GivenAsync(TheCharacterJoinsAnotherCharactersParty)
                .WhenAsync(SettingOption_To_, GopPacketType.GroupSharing, false)
                .Then(LootIsSharedAsAGroup_, false)
                .And(InfoShouldBe_, Game18NConstString.CanNotChangeGroupMode)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMastersLootingModeIsAnnouncedToTheParty()
        {
            await new Spec("The party master's looting mode change is announced to the party")
                .GivenAsync(TheCharacterLeadsAParty)
                .WhenAsync(SettingOption_To_, GopPacketType.GroupSharing, false)
                .Then(LootIsSharedAsAGroup_, true)
                .And(ThePartyIsTold_, Game18NConstString.ShareAsGroupChanged)
                .ExecuteAsync();
        }

        private async Task TheCharacterJoinsAnotherCharactersParty()
        {
            var master = await World.CreateSessionAsync();
            var group = new Group(GroupType.Group, World.SessionGroupFactory);
            master.Character.JoinGroup(group);
            Session.Character.JoinGroup(group);
        }

        private async Task TheCharacterLeadsAParty()
        {
            var member = await World.CreateSessionAsync();
            var group = new Group(GroupType.Group, World.SessionGroupFactory);
            Session.Character.JoinGroup(group);
            member.Character.JoinGroup(group);
        }

        private void LootIsSharedAsAGroup_(bool shared) => Assert.AreEqual(shared, Session.Character.GroupSharing);

        private void InfoShouldBe_(Game18NConstString message)
        {
            var packet = Session.LastPackets.OfType<InfoiPacket>().LastOrDefault();
            Assert.IsNotNull(packet);
            Assert.AreEqual(message, packet.Message);
        }

        private void ThePartyIsTold_(Game18NConstString message)
        {
            var packet = Session.Character.Group.LastPackets.OfType<MsgiPacket>().LastOrDefault();
            Assert.IsNotNull(packet);
            Assert.AreEqual(message, packet.Message);
        }

        private async Task TogglingEveryOption()
        {
            foreach (var option in Enum.GetValues<GopPacketType>())
            {
                await SettingOption_To_(option, true);
            }
        }

        private void EveryOptionShouldBeStoredAndEchoed()
        {
            var accepted = new[]
            {
                GopPacketType.ExchangeBlocked, GopPacketType.FriendRequestBlocked, GopPacketType.FamilyRequestBlocked,
                GopPacketType.WhisperBlocked, GopPacketType.GroupRequestBlocked, GopPacketType.GroupSharing,
                GopPacketType.HatInVisible, GopPacketType.LockInterface, GopPacketType.ToggleCooldown,
                GopPacketType.ToggleHp
            };
            foreach (var option in Enum.GetValues<GopPacketType>())
            {
                var expected = !accepted.Contains(option);
                Assert.AreEqual(expected, Session.Character.GetOption(option), option.ToString());
                var setWhileOff = option is GopPacketType.PetAutoRelive or GopPacketType.PartnerAutoRelive
                    or GopPacketType.MouseAimLock;
                StatOptionBit_ShouldBe_(option, expected != setWhileOff);
            }
        }

        private void HatIsInvisible() => Session.Character.HatInvisible = true;

        private void HatShouldBeInvisible_(bool invisible) => Assert.AreEqual(invisible, Session.Character.HatInvisible);

        private void ToggleCooldownShouldBe_(bool ticked) => Assert.AreEqual(ticked, Session.Character.ToggleCooldown);

        private void ToggleHpIsTicked() => Session.Character.ToggleHp = true;

        private void ToggleHpShouldBe_(bool ticked) => Assert.AreEqual(ticked, Session.Character.ToggleHp);

        private void InterfaceShouldBeLocked() => Assert.IsTrue(Session.Character.LockInterface);

        private void FamilyRequestsShouldBeBlocked() => Assert.IsTrue(Session.Character.FamilyRequestBlocked);

        private void ExchangeIsBlocked() => Session.Character.ExchangeBlocked = true;

        [TestMethod]
        public async Task ABlockTheMasterNeverHeardOfIsNotKept()
        {
            await new Spec("Blocking whispers while the master does not answer leaves whispers allowed")
                .Given(MasterServerDoesNotAnswer)
                .WhenAsync(BlockingWhispersIsRefused)
                .Then(WhispersShouldBeAllowed)
                .And(NothingShouldBeSent)
                .ExecuteAsync();
        }

        private void MasterServerDoesNotAnswer() =>
            PubSubHub.Setup(x => x.SubscribeAsync(It.IsAny<Subscriber>()))
                .ThrowsAsync(new MasterUnavailableException("Subscribe", new TimeoutException()));

        private Task BlockingWhispersIsRefused() =>
            Assert.ThrowsExactlyAsync<MasterUnavailableException>(() => SettingOption_To_(GopPacketType.WhisperBlocked, false));

        private Task TickingRejectFriend() => Service.RejectFriendRequestsAsync(Session, true);

        private Task TickingRejectFriendFails() => Assert.ThrowsExactlyAsync<MasterUnavailableException>(TickingRejectFriend);

        private void FriendOptionShouldBeOn() => Assert.IsFalse(Session.Character.FriendRequestBlocked);

        private void FriendRequestsShouldNotBeRejected() => Assert.IsFalse(Session.Character.RejectsFriendRequests);

        private void WhispersShouldBeAllowed() => Assert.IsFalse(Session.Character.WhisperBlocked);

        private void MasterServerRejectsUpdates() =>
            PubSubHub.Setup(x => x.SubscribeAsync(It.IsAny<Subscriber>())).ReturnsAsync(false);

        private void WhispersShouldBeBlocked() => Assert.IsTrue(Session.Character.WhisperBlocked);

        private Task SettingOption_To_(GopPacketType option, bool isActive) =>
            Service.SetAsync(Session, option, isActive);

        private void ExchangeShouldBeBlocked_(bool blocked) => Assert.AreEqual(blocked, Session.Character.ExchangeBlocked);

        private void GroupRequestsShouldBeBlocked() => Assert.IsTrue(Session.Character.GroupRequestBlocked);

        private void EmoticonsShouldBeBlocked() => Assert.IsTrue(Session.Character.EmoticonsBlocked);

        private void HeroChatShouldBeBlocked() => Assert.IsTrue(Session.Character.HeroChatBlocked);

        private void MouseAimShouldBeLocked() => Assert.IsTrue(Session.Character.MouseAimLock);

        private void MessageShouldBe_(Game18NConstString message)
        {
            var packet = Session.LastPackets.OfType<MsgiPacket>().FirstOrDefault();
            Assert.IsNotNull(packet);
            Assert.AreEqual(message, packet.Message);
        }

        private void StatOptionBit_ShouldBe_(GopPacketType option, bool set)
        {
            var stat = Session.LastPackets.OfType<StatPacket>().LastOrDefault();
            Assert.IsNotNull(stat);
            var bit = option switch
            {
                GopPacketType.GroupSharing => 0x20,
                GopPacketType.PetAutoRelive => 0x40,
                GopPacketType.PartnerAutoRelive => 0x80,
                GopPacketType.ToggleCooldown => 0x80000,
                GopPacketType.ToggleHp => 0x100000,
                _ => 1 << ((int)option - 1),
            };
            Assert.AreEqual(set, ((int)stat.Option & bit) != 0);
        }

        private void SubscriberShouldBePublishedWithWhisperBlocked()
        {
            var characterId = Session.Character.CharacterId;
            PubSubHub.Verify(x => x.SubscribeAsync(It.Is<Subscriber>(s =>
                s.ConnectedCharacter.NotNull().Id == characterId && s.ConnectedCharacter.NotNull().WhisperBlocked)), Times.Once);
        }

        private void SubscriberShouldBePublishedWithFriendRequestBlocked()
        {
            var characterId = Session.Character.CharacterId;
            PubSubHub.Verify(x => x.SubscribeAsync(It.Is<Subscriber>(s =>
                s.ConnectedCharacter.NotNull().Id == characterId && s.ConnectedCharacter.NotNull().FriendRequestBlocked)), Times.Once);
        }

        private void NothingShouldBeSent()
        {
            Assert.IsFalse(Session.LastPackets.OfType<MsgiPacket>().Any());
            Assert.IsFalse(Session.LastPackets.OfType<StatPacket>().Any());
        }
    }
}
