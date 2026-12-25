//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NodaTime;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.Battle;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.ClientPackets.Instance;
using NosCore.Packets.Interfaces;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Entities;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Packets.ServerPackets.Visibility;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.ScriptedInstanceService
{
    [TestClass]
    public class MapButtonTests
    {
        private const int Button = 7;
        private const short OffVNum = 1000;
        private const short OnVNum = 1045;
        private TestWorld World;
        private ClientSession _session;
        private ScriptedInstanceRun _run;
        private Script _script;
        private MapInstance _room;
        private Mock<IScriptedInstanceService> _instances;
        private MapButtonService _service;
        private readonly Mock<ISessionGroup> _roomSessions = new();

        private sealed class Script : InstanceScript
        {
            private readonly bool _toggles;
            private readonly ButtonKind _kind;
            private readonly bool _removedOnUse;

            public bool OpensADoor { get; init; }

            public Script(bool toggles, ButtonKind kind, bool removedOnUse)
            {
                _toggles = toggles;
                _kind = kind;
                _removedOnUse = removedOnUse;
                Definition = InstanceDefinitionBuilder.Named(1, "timespace", "timespace").Build();
            }

            public List<int> Used { get; } = new();

            public override void OnFirstEnter(IInstanceRun run)
            {
                run.SpawnPortal(1, new Spot(5, 5), 1, new Spot(6, 6));
                run.PlaceButton(1, Button, new Spot(2, 2), OffVNum, OnVNum, _toggles, _kind);
            }

            public override void OnButtonUsed(IInstanceRun run, int room, int button)
            {
                Used.Add(button);
                if (OpensADoor)
                {
                    run.UnlockPortal(1, 1);
                }

                if (_removedOnUse)
                {
                    run.RemoveButton(room, button);
                }
            }
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _instances = World.Freeze<Mock<IScriptedInstanceService>>();
            _service = World.Create<MapButtonService>();
        }

        [TestMethod]
        public async Task PlacingAButtonDrawsIt()
        {
            await new Spec("A placed button is drawn as a map object in its off state")
                .GivenAsync(ARunWithA_Button, false)
                .Then(TheButtonShouldBeDrawnAs_, OffVNum)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PressingAButtonStartsThePullBar()
        {
            await new Spec("Picking a button up starts a two second bar that sends git back")
                .GivenAsync(ARunWithA_Button, false)
                .WhenAsync(ThePlayerPressesTheButton)
                .Then(ThePullBarShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FinishingTheBarPullsTheLever()
        {
            await new Spec("Finishing the bar turns the button on, tells the room and reaches the script")
                .GivenAsync(ARunWithA_Button, false)
                .AndAsync(ThePlayerPressesTheButton)
                .And(TwoSecondsPass)
                .WhenAsync(ThePlayerFinishesTheBar)
                .Then(TheButtonShouldBeDrawnAs_, OnVNum)
                .And(TheRoomShouldBeToldTheLeverWasPulled)
                .WhenAsync(TheRunTicks)
                .Then(TheScriptShouldHaveSeen_Pulls, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FinishingEarlyDoesNothing()
        {
            await new Spec("A git sent before the bar has run is ignored")
                .GivenAsync(ARunWithA_Button, false)
                .AndAsync(ThePlayerPressesTheButton)
                .WhenAsync(ThePlayerFinishesTheBar)
                .AndAsync(TheRunTicks)
                .Then(TheScriptShouldHaveSeen_Pulls, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PressingAButtonAgainDuringItsBarSaysItIsInUse()
        {
            await new Spec("Pressing a button again while its bar runs says it is in use and starts no second bar")
                .GivenAsync(ARunWithA_Button, false)
                .AndAsync(ThePlayerPressesTheButton)
                .WhenAsync(ThePlayerPressesTheButtonAgain)
                .Then(ThePlayerShouldBeTold_, Game18NConstString.ThisObjectIsAlreadyInUse)
                .And(NoBarShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task PressingAButtonOnceItsBarHasRunStartsItAgain()
        {
            await new Spec("Pressing a button once its bar has run without being finished starts the bar again")
                .GivenAsync(ARunWithA_Button, false)
                .AndAsync(ThePlayerPressesTheButton)
                .And(TwoSecondsPass)
                .WhenAsync(ThePlayerPressesTheButtonAgain)
                .Then(ThePullBarShouldBeSent)
                .And(ThePlayerShouldNotBeTold_, Game18NConstString.ThisObjectIsAlreadyInUse)
                .ExecuteAsync();
        }

        [TestMethod]
        [DataRow(0, 1)]
        [DataRow(10, 0)]
        public async Task OnlyABlowThatDoesDamageBreaksTheBar(int damage, int pulls)
        {
            await new Spec("A pull goes on under a blow that missed and breaks under one that hurts")
                .GivenAsync(ARunWithA_Button, false)
                .AndAsync(ThePlayerPressesTheButton)
                .AndAsync(ABlowDoes_Damage, damage)
                .And(TwoSecondsPass)
                .WhenAsync(ThePlayerFinishesTheBar)
                .AndAsync(TheRunTicks)
                .Then(TheScriptShouldHaveSeen_Pulls, pulls)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task FinishingABrokenBarSaysTheObjectWasNotUsed()
        {
            await new Spec("A git for a bar that was broken says the object has not been used and pulls nothing")
                .GivenAsync(ARunWithA_Button, false)
                .AndAsync(ThePlayerPressesTheButton)
                .And(TheBarIsBroken)
                .And(TwoSecondsPass)
                .WhenAsync(ThePlayerFinishesTheBar)
                .Then(ThePlayerShouldBeTold_, Game18NConstString.ThisObjectHasNotBeenUsedYet)
                .And(TheButtonShouldBeDrawnAs_, OffVNum)
                .WhenAsync(TheRunTicks)
                .Then(TheScriptShouldHaveSeen_Pulls, 0)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TakingAKeyStartsTheBoxBar()
        {
            await new Spec("A key is taken with the bar a box is opened with, and pressing it again restarts that bar")
                .GivenAsync(ARunWithA_, ButtonKind.Key)
                .AndAsync(ThePlayerPressesTheButton)
                .WhenAsync(ThePlayerPressesTheButtonAgain)
                .Then(TheKeyBarShouldBeSent)
                .And(ThePlayerShouldNotBeTold_, Game18NConstString.ThisObjectIsAlreadyInUse)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ASingleUseButtonCannotBePulledTwice()
        {
            await new Spec("A button that does not toggle stays on once pulled")
                .GivenAsync(ARunWithA_, ButtonKind.Decoy)
                .AndAsync(TheButtonIsPulled)
                .WhenAsync(TheButtonIsPulled)
                .Then(TheScriptShouldHaveSeen_Pulls, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALeverPulledAgainClosesItsDoor()
        {
            await new Spec("A time-space lever turns back on the second pull and closes the door it opened, without reaching the script")
                .GivenAsync(ARunWithALeverThatOpensADoor)
                .AndAsync(TheButtonIsPulled)
                .WhenAsync(TheButtonIsPulled)
                .Then(TheButtonShouldBeDrawnAs_, OffVNum)
                .And(TheDoorShouldBeOpen_, false)
                .And(TheScriptShouldHaveSeen_Pulls, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ALeverPulledAThirdTimeReopensItsDoor()
        {
            await new Spec("The third pull opens the door again, still without reaching the script")
                .GivenAsync(ARunWithALeverThatOpensADoor)
                .AndAsync(TheButtonIsPulled)
                .AndAsync(TheButtonIsPulled)
                .WhenAsync(TheButtonIsPulled)
                .Then(TheButtonShouldBeDrawnAs_, OnVNum)
                .And(TheDoorShouldBeOpen_, true)
                .And(TheScriptShouldHaveSeen_Pulls, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AToggleSwitchesBack()
        {
            await new Spec("A toggling button switches back off on the second pull")
                .GivenAsync(ARunWithA_Button, true)
                .AndAsync(TheButtonIsPulled)
                .WhenAsync(TheButtonIsPulled)
                .Then(TheButtonShouldBeDrawnAs_, OffVNum)
                .And(TheScriptShouldHaveSeen_Pulls, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AToggleCountsTheTimesItIsSwitchedOn()
        {
            await new Spec("A toggling button pulled three times has been switched on twice")
                .GivenAsync(ARunWithA_Button, true)
                .AndAsync(TheButtonIsPulled)
                .AndAsync(TheButtonIsPulled)
                .WhenAsync(TheButtonIsPulled)
                .Then(TheButtonShouldHaveBeenSwitchedOn_Times, 2)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AButtonOutOfReachCannotBePressed()
        {
            await new Spec("A button too far away starts no bar")
                .GivenAsync(ARunWithA_Button, false)
                .And(ThePlayerStandsFarAway)
                .WhenAsync(ThePlayerPressesTheButton)
                .Then(NoBarShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task MovingASculptureSaysNothing()
        {
            await new Spec("Moving a sculpture redraws it without saying a lever has been pulled")
                .GivenAsync(ARunWithA_, ButtonKind.Sculpture)
                .WhenAsync(TheButtonIsPulled)
                .Then(TheButtonShouldBeDrawnAs_, OnVNum)
                .And(TheScriptShouldHaveSeen_Pulls, 1)
                .And(TheRoomShouldNotBeToldTheLeverWasPulled)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TouchingAMovedSculptureSaysItWontMoveAnymore()
        {
            await new Spec("Touching a sculpture that has already been moved says it won't move any more and starts no bar")
                .GivenAsync(ARunWithA_, ButtonKind.Sculpture)
                .AndAsync(TheButtonIsPulled)
                .WhenAsync(ThePlayerPressesTheButtonAgain)
                .Then(ThePlayerShouldBeTold_, Game18NConstString.ThatWontMoveAnymore)
                .And(NoBarShouldBeSent)
                .And(TheScriptShouldHaveSeen_Pulls, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TouchingAPulledDecoySaysNothing()
        {
            await new Spec("Touching a decoy that has already been pulled starts no bar and says nothing")
                .GivenAsync(ARunWithA_, ButtonKind.Decoy)
                .AndAsync(TheButtonIsPulled)
                .WhenAsync(ThePlayerPressesTheButtonAgain)
                .Then(ThePlayerShouldNotBeTold_, Game18NConstString.ThatWontMoveAnymore)
                .And(NoBarShouldBeSent)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TakingAKeyPicksItUp()
        {
            await new Spec("A key is picked up by the player who takes it and leaves the map")
                .GivenAsync(ARunWithA_, ButtonKind.Key)
                .WhenAsync(TheButtonIsPulled)
                .Then(TheRoomShouldSeeThePlayerPickTheKeyUp)
                .And(TheButtonShouldBeGone)
                .And(TheRoomShouldNotBeToldTheLeverWasPulled)
                .And(TheScriptShouldHaveSeen_Pulls, 1)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARemovedButtonLeavesTheMap()
        {
            await new Spec("A removed button is taken off the map and cannot be used again")
                .GivenAsync(ARunWithAButtonRemovedOnUse)
                .AndAsync(TheButtonIsPulled)
                .WhenAsync(TheButtonIsPulled)
                .Then(TheButtonShouldBeGone)
                .And(TheRoomShouldBeSentTheButtonsOut)
                .And(TheScriptShouldHaveSeen_Pulls, 1)
                .ExecuteAsync();
        }

        private Task ARunWithA_Button(bool toggles) => StartRunAsync(new Script(toggles, ButtonKind.Lever, false));

        private Task ARunWithA_(ButtonKind kind) => StartRunAsync(new Script(false, kind, false));

        private Task ARunWithALeverThatOpensADoor() => StartRunAsync(new Script(false, ButtonKind.Lever, false) { OpensADoor = true });

        private void TheDoorShouldBeOpen_(bool open) => Assert.AreEqual(open, _run.IsPortalOpen(1, 1));

        private Task ARunWithAButtonRemovedOnUse() => StartRunAsync(new Script(true, ButtonKind.Lever, true));

        private async Task StartRunAsync(Script script)
        {
            _room = World.MapInstanceGeneratorService.CreateMapInstance(
                new GameObject.Map.Map
                {
                    MapId = 2004,
                    NameI18NKey = "instanceRoom",
                    Data = [20, 0, 20, 0, .. new byte[400]]
                }, Guid.NewGuid(), false, MapInstanceType.TimeSpaceInstance);
            _script = script;
            _run = World.CreateInstanceRun(
                World.CreateTimeSpaceRunHost(new GameObject.Services.ScriptedInstanceService.ScriptedInstance { ScriptedInstanceId = 1, MapId = 1, Logic = _script }),
                _script,
                new Dictionary<int, MapInstance> { [1] = _room });
            _session.Character.MapInstance = _room;
            _room.Sessions = _roomSessions.Object;
            _session.Character.PositionX = 2;
            _session.Character.PositionY = 3;
            World.SessionRegistry.UpdateCharacter(_session.Channel?.Id ?? string.Empty, _session.Character.CharacterId, _room.MapInstanceId);
            _instances.Setup(s => s.GetRun(_room.MapInstanceId)).Returns(_run);
            await _run.StartAsync();
        }

        private void ThePlayerStandsFarAway()
        {
            _session.Character.PositionX = 18;
            _session.Character.PositionY = 18;
        }

        private async Task ThePlayerPressesTheButton()
        {
            _session.LastPackets.Clear();
            await _service.PressAsync(_session.Character, Button);
        }

        private async Task ThePlayerPressesTheButtonAgain()
        {
            _session.LastPackets.Clear();
            await _service.PressAsync(_session.Character, Button);
        }

        private void TheBarIsBroken() => _session.Character.CancelDelay();

        private Task ABlowDoes_Damage(int damage) => World.Create<DelayInterruptionHandler>().Handle(
            new EntityDamagedEvent(_session.Character, _session.Character, damage, false, 100 - damage, 100));

        private void TwoSecondsPass() => World.Clock.Advance(Duration.FromMilliseconds(MapButtonService.PullDelay));

        private Task ThePlayerFinishesTheBar() => _service.UseAsync(_session.Character, Button);

        private Task TheRunTicks() => _run.TickAsync();

        private async Task TheButtonIsPulled()
        {
            await ThePlayerPressesTheButton();
            TwoSecondsPass();
            await ThePlayerFinishesTheBar();
            await TheRunTicks();
        }

        private void TheButtonShouldBeDrawnAs_(short vNum)
        {
            var drawn = _room.GetMapItems(RegionType.EN).OfType<InPacket>()
                .Single(packet => packet.VisualType == VisualType.Object && packet.VisualId == Button);
            Assert.AreEqual(vNum.ToString(), drawn.VNum);
        }

        private void ThePullBarShouldBeSent()
        {
            var bar = _session.LastPackets.OfType<DelayPacket>().Single();
            Assert.AreEqual(MapButtonService.PullDelay, bar.Delay);
            Assert.AreEqual(DelayPacketType.Button, bar.Type);
            Assert.AreEqual(Button, ((GitPacket?)bar.Packet)?.ButtonId);
        }

        private void TheKeyBarShouldBeSent()
        {
            PacketAssert.AreEqual(new DelayPacket
            {
                Delay = MapButtonService.PullDelay,
                Type = DelayPacketType.OpeningBox,
                Packet = new GitPacket { ButtonId = Button }
            }, _session.LastPackets.OfType<DelayPacket>().Single());
        }

        private void ThePlayerShouldBeTold_(Game18NConstString message)
        {
            PacketAssert.AreEqual(new MsgiPacket { Type = MessageType.Default, Message = message },
                _session.LastPackets.OfType<MsgiPacket>().Single());
        }

        private void ThePlayerShouldNotBeTold_(Game18NConstString message)
        {
            Assert.IsFalse(_session.LastPackets.OfType<MsgiPacket>().Any(packet => packet.Message == message));
        }

        private void NoBarShouldBeSent()
        {
            Assert.IsFalse(_session.LastPackets.OfType<DelayPacket>().Any());
        }

        private void TheRoomShouldBeToldTheLeverWasPulled()
        {
            var broadcast = _roomSessions.Invocations.SelectMany(call => call.Arguments.OfType<IPacket[]>()).SelectMany(packets => packets);
            Assert.IsTrue(broadcast.OfType<MsgiPacket>().Any(packet => packet.Message == Game18NConstString.LeverHasBeenPulled));
        }

        private void TheRoomShouldNotBeToldTheLeverWasPulled()
        {
            var broadcast = _roomSessions.Invocations.SelectMany(call => call.Arguments.OfType<IPacket[]>()).SelectMany(packets => packets);
            Assert.IsFalse(broadcast.OfType<MsgiPacket>().Any(packet => packet.Message == Game18NConstString.LeverHasBeenPulled));
        }

        private void TheRoomShouldSeeThePlayerPickTheKeyUp()
        {
            var broadcast = _roomSessions.Invocations.SelectMany(call => call.Arguments.OfType<IPacket[]>()).SelectMany(packets => packets);
            PacketAssert.AreEqual(new ServerGetPacket { VisualType = VisualType.Player, VisualId = _session.Character.VisualId, ItemId = Button },
                broadcast.OfType<ServerGetPacket>().Single());
        }

        private void TheButtonShouldBeGone()
        {
            Assert.IsFalse(_room.Buttons.ContainsKey(Button));
            Assert.IsFalse(_room.GetMapItems(RegionType.EN).OfType<InPacket>()
                .Any(packet => packet.VisualType == VisualType.Object && packet.VisualId == Button));
        }

        private void TheRoomShouldBeSentTheButtonsOut()
        {
            var broadcast = _roomSessions.Invocations.SelectMany(call => call.Arguments.OfType<IPacket[]>()).SelectMany(packets => packets).ToList();
            var lastIn = broadcast.FindLastIndex(packet => packet is InPacket { VisualType: VisualType.Object, VisualId: Button });
            var lastOut = broadcast.FindLastIndex(packet => packet is OutPacket { VisualType: VisualType.Object, VisualId: Button });
            Assert.IsTrue(lastOut > lastIn);
        }

        private void TheButtonShouldHaveBeenSwitchedOn_Times(int times) => Assert.AreEqual(times, _run.TimesSwitchedOn(1, Button));

        private void TheScriptShouldHaveSeen_Pulls(int pulls)
        {
            Assert.AreEqual(pulls, _script.Used.Count);
        }
    }
}
