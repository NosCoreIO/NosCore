//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Data.Enumerations.Group;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.GroupService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Packets.ClientPackets.Instance;
using NosCore.Packets.Enumerations;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Event;
using NosCore.Packets.ServerPackets.Inventory;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;
using SpecLight;
using NosCore.Data.WebApi;
using NosCore.GameObject.Services.BlackListService;
using NosCore.GameObject.Services.PenaltyService;
using NosCore.Data.Enumerations.Interaction;

namespace NosCore.GameObject.Tests.Services.ChatService
{
    [TestClass]
    public class TimeSpaceChatTests
    {
        private TestWorld World;
        private ClientSession _speaker;
        private ClientSession _teammate;
        private ClientSession _last;
        private Mock<IBlacklistCacheService> _blacklist;

        private sealed class Script : InstanceScript
        {
            public Script() => Definition = InstanceDefinitionBuilder.Named(1, "timespace", "timespace")
                .WithRoom(2004, out _).WithRoom(2004, out _).WithRoom(2004, out _).StartingAt(10, 8).Build();
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _speaker = await World.CreateSessionAsync();
            _teammate = await World.CreateSessionAsync();
            _last = await World.CreateSessionAsync();
            World.Inject<IPenaltyService>(World.Create<GameObject.Services.PenaltyService.PenaltyService>());
            _blacklist = World.Freeze<Mock<IBlacklistCacheService>>();
            _blacklist.Setup(b => b.GetBlacklistedAsync(It.IsAny<long>())).ReturnsAsync(new List<CharacterRelationStatus>());
        }

        [TestMethod]
        public async Task EveryRoomOfTheRunHearsTheLineAsync()
        {
            await new Spec("A line starting with ! reaches the speaker and the players in the other rooms, without the mark")
                .Given(BothPlayAnotherRoomOfTheSameTimeSpace)
                .WhenAsync(SayingToTheTimeSpace)
                .Then(TheSpeakerHears_AndTheTeammateHears_, true, true)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneWhoBlockedTheSpeakerHearsNothingAsync()
        {
            await new Spec("A teammate who blocked the speaker does not get the line")
                .Given(BothPlayAnotherRoomOfTheSameTimeSpace)
                .And(TheTeammateBlockedTheSpeaker)
                .WhenAsync(SayingToTheTimeSpace)
                .Then(TheSpeakerHears_AndTheTeammateHears_, true, false)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task SomeoneWhoLeavesMeanwhileDoesNotKeepTheLineFromTheOthersAsync()
        {
            await new Spec("A teammate who leaves while the line goes round does not keep it from the player after them")
                .Given(BothPlayAnotherRoomOfTheSameTimeSpace)
                .And(TheTeammateLeavesWhileTheSpeakerIsServed)
                .WhenAsync(SayingToTheTimeSpace)
                .Then(TheLastPlayerHearsTheLine)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task OutsideATimeSpaceTheLineIsRefusedAsync()
        {
            await new Spec("Outside a time-space the line is refused and the map does not hear it")
                .WhenAsync(SayingToTheTimeSpace)
                .Then(TheSpeakerIsToldToBeInATimeSpace)
                .And(TheSpeakerHears_AndTheTeammateHears_, false, false)
                .ExecuteAsync();
        }

        private void BothPlayAnotherRoomOfTheSameTimeSpace()
        {
            var script = new Script();
            var rooms = new Dictionary<int, MapInstance> { [1] = World.CreateTimeSpaceRoom(), [2] = World.CreateTimeSpaceRoom(), [3] = World.CreateTimeSpaceRoom() };
            var run = World.CreateInstanceRun(
                World.CreateTimeSpaceRunHost(new GameObject.Services.ScriptedInstanceService.ScriptedInstance { ScriptedInstanceId = 1, Logic = script, LevelMinimum = 1 }),
                script, rooms);
            foreach (var (session, room) in new[] { (_speaker, rooms[1]), (_teammate, rooms[2]), (_last, rooms[3]) })
            {
                session.Character.MapInstance = room;
                World.SessionRegistry.UpdateCharacter(session.Channel?.Id ?? string.Empty, session.Character.CharacterId, room.MapInstanceId);
            }

            World.Freeze<Mock<IScriptedInstanceService>>().Setup(s => s.GetRun(rooms[1].MapInstanceId)).Returns(run);
        }

        private void TheTeammateBlockedTheSpeaker()
        {
            var teammateId = _teammate.Character.CharacterId;
            _blacklist.Setup(b => b.GetBlacklistedAsync(teammateId)).ReturnsAsync(new List<CharacterRelationStatus>
            {
                new() { CharacterId = _speaker.Character.CharacterId, RelationType = CharacterRelationType.Blocked }
            });
        }

        private void TheTeammateLeavesWhileTheSpeakerIsServed()
        {
            var speakerId = _speaker.Character.CharacterId;
            _blacklist.Setup(b => b.GetBlacklistedAsync(speakerId)).ReturnsAsync(() =>
            {
                _teammate.ClearPlayerEntity();
                return [];
            });
        }

        private void TheLastPlayerHearsTheLine() => Assert.AreEqual(1, _last.LastPackets.OfType<SayPacket>().Count());

        private Task SayingToTheTimeSpace() =>
            World.Create<GameObject.Services.ChatService.ChatService>().SayAsync(_speaker, "!over here");

        private void TheSpeakerHears_AndTheTeammateHears_(bool speaker, bool teammate)
        {
            var line = new SayPacket
            {
                VisualType = VisualType.Player,
                VisualId = -1,
                Type = SayColorType.LightYellow,
                Message = $"{_speaker.Character.Name}> over here"
            };
            foreach (var (session, hears) in new[] { (_speaker, speaker), (_teammate, teammate) })
            {
                var heard = session.LastPackets.OfType<SayPacket>().ToList();
                Assert.AreEqual(hears ? 1 : 0, heard.Count);
                if (hears)
                {
                    PacketAssert.AreEqual(line, heard[0]);
                }
            }
        }

        private void TheSpeakerIsToldToBeInATimeSpace() =>
            PacketAssert.AreEqual(_speaker.Character.GenerateSayi(SayColorType.Yellow, Game18NConstString.YouMustBeInTimeSpaceToTimeSpaceChat),
                _speaker.LastPackets.OfType<SayiPacket>().Single());
    }
}
