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
using NosCore.Data.Enumerations;
using NosCore.Data.Enumerations.Items;
using NosCore.Data.Enumerations.Map;
using NosCore.Data.ServerPackets;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Extensions;
using NosCore.GameObject.Messaging.Events;
using NosCore.GameObject.Messaging.Handlers.UseItem;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.Instances.Abstractions;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Packets.ServerPackets.Map;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;
using ClientGuriPacket = NosCore.Packets.ClientPackets.UI.GuriPacket;
using ScriptedInstance = NosCore.GameObject.Services.ScriptedInstanceService.ScriptedInstance;

namespace NosCore.GameObject.Tests.Messaging.Handlers.UseItem
{
    // The rod's answers as the official servers sent them in Fafnir's lair (2026-12-17).
    [TestClass]
    public class DowsingRodHandlerTests
    {
        private const short RodVNum = 2458;
        private TestWorld World;
        private ClientSession _session;
        private ScriptedInstanceRun _run;
        private Script _script;
        private Mock<ISessionGroup> _onlookers;
        private InventoryItemInstance _rod;

        private sealed class Script : InstanceScript
        {
            public readonly int Room;

            public Script() =>
                Definition = InstanceDefinitionBuilder.Named(26, "lair", "lair")
                    .StartingAt(12, 8)
                    .WithRoom(4201, out Room)
                    .Build();
        }

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            _session = await World.CreateSessionAsync();
            _script = new Script();
            var room = World.MapInstanceGeneratorService.CreateMapInstance(
                new GameObject.Map.Map
                {
                    MapId = 4201,
                    NameI18NKey = "room",
                    Data = [100, 0, 100, 0, .. new byte[100 * 100]]
                }, Guid.NewGuid(), false, MapInstanceType.RaidInstance);
            _onlookers = new Mock<ISessionGroup>();
            room.Sessions = _onlookers.Object;
            _run = new ScriptedInstanceRun(
                World.CreateTimeSpaceRunHost(new ScriptedInstance { MapId = 1, Logic = _script }),
                _script,
                new Dictionary<int, MapInstance> { [_script.Room] = room },
                new NpcMonsterCatalog([]),
                new RandomProvider(), World.Clock, World.SessionRegistry, World.Create<AggroService>(),
                World.Create<ItemThrowService>(), NullLogger.Instance,
                World.LogLanguageLocalizer, World.GameLanguageLocalizer, TimeSpan.FromSeconds(30));
            _session.Character.MapInstance = room;
            var instances = World.Freeze<Mock<IScriptedInstanceService>>();
            instances.Setup(s => s.GetRun(room.MapInstanceId)).Returns(_run);

            var rod = new ItemInstance(new Item
            {
                VNum = RodVNum, Type = NoscorePocketType.Etc, ItemType = ItemType.Event, Effect = DowsingRodHandler.DowsingRod
            })
            {
                Amount = 5,
            };
            _rod = InventoryItemInstance.Create(rod, _session.Character.CharacterId);
            _rod.Slot = 0;
            _rod.Type = NoscorePocketType.Etc;
            _session.Character.InventoryService[_rod.ItemInstanceId] = _rod;
        }

        private async Task SearchFromAsync(short x, short y)
        {
            _session.Character.PositionX = x;
            _session.Character.PositionY = y;
            await _session.Character.StartDelayAsync(new DelayPacket
            {
                Delay = 1000,
                Type = DelayPacketType.Exploration,
                Packet = new ClientGuriPacket { Type = DowsingRodHandler.Dowsed }
            }, _rod.ItemInstanceId, World.Clock.GetCurrentInstant());
            World.Clock.AdvanceMilliseconds(1000);
            _onlookers.Invocations.Clear();
            _session.LastPackets.Clear();
            await World.Create<DowsingRodGuriHandler>().HandleRoutedAsync(
                new GuriPacketReceivedEvent(_session, new ClientGuriPacket { Type = DowsingRodHandler.Dowsed }));
        }

        private IEnumerable<IPacket> Broadcast() =>
            _onlookers.Invocations.SelectMany(i => i.Arguments)
                .SelectMany(a => a is IEnumerable<IPacket> many ? many : a is IPacket one ? new[] { one } : []);

        // 2026-12-17 02:49:10: Metasploit's rod at (84, 76) found the circle at (86, 77).
        [TestMethod]
        public async Task NearTheCircle_TheMapSeesItAndWhoFoundIt()
        {
            _run.HideSafeCircle(_script.Room, new Spot(86, 77));

            await SearchFromAsync(84, 76);

            Assert.AreEqual("9996", Broadcast().OfType<GroundEffectPacket>().Single().XYCoordinates);
            Assert.AreEqual(Game18NConstString.TheresASafeCircleHere, Broadcast().OfType<SayiPacket>().Single().Message);
            Assert.IsFalse(_session.LastPackets.OfType<SafeCircleHintPacket>().Any());
            Assert.AreEqual(4, _session.Character.InventoryService.CountItem(RodVNum));
        }

        // Found from 6.4 and 6.7 cells (2026-12-17 00:57 and 02:22).
        [TestMethod]
        public async Task SevenCellsAway_TheRodStillFindsIt()
        {
            _run.HideSafeCircle(_script.Room, new Spot(95, 84));

            await SearchFromAsync(98, 78);

            Assert.AreEqual(1, Broadcast().OfType<GroundEffectPacket>().Count());
        }

        // 2026-12-17 02:46:01: from (84, 70), 7.2 cells off the circle at (88, 76), "hidn 0 0.98 84 70" and nothing else.
        [TestMethod]
        public async Task FurtherAway_OnlyTheUserIsShownTheWay()
        {
            _run.HideSafeCircle(_script.Room, new Spot(88, 76));

            await SearchFromAsync(84, 70);

            var hint = _session.LastPackets.OfType<SafeCircleHintPacket>().Single();
            Assert.AreEqual("0.98", hint.Angle);
            Assert.AreEqual((short)84, hint.PositionX);
            Assert.AreEqual((short)70, hint.PositionY);
            Assert.IsFalse(Broadcast().OfType<GroundEffectPacket>().Any());
            Assert.IsFalse(Broadcast().OfType<SayiPacket>().Any());
            Assert.IsFalse(_session.LastPackets.OfType<SayiPacket>().Any());
            Assert.AreEqual(4, _session.Character.InventoryService.CountItem(RodVNum));
        }

        // "hidn 0 0.98 84 70", "hidn 0 -1.4 79 82": two decimals at most, none trailing.
        [TestMethod]
        public void TheHintsAngle_IsWrittenAsTheOfficialServersWriteIt()
        {
            PacketAssert.AreEqual(new SafeCircleHintPacket { Angle = "0.98", PositionX = 84, PositionY = 70 },
                SafeCircleHintPacket.Towards(84, 70, 88, 76));
            PacketAssert.AreEqual(new SafeCircleHintPacket { Angle = "-1.4", PositionX = 79, PositionY = 82 },
                SafeCircleHintPacket.Towards(79, 82, 82, 65));
        }
    }
}
