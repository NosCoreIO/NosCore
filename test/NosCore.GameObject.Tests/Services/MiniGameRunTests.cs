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
using NosCore.Data.Enumerations.Map;
using NosCore.Data.StaticEntities;
using NosCore.GameObject.Ecs.Components;
using NosCore.GameObject.Ecs.Interfaces;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.GameObject.Services.BattleService;
using NosCore.GameObject.Services.InventoryService;
using NosCore.GameObject.Services.ItemGenerationService;
using NosCore.GameObject.Services.ItemGenerationService.Item;
using NosCore.GameObject.Services.LobbyService;
using NosCore.GameObject.Services.MapChangeService;
using NosCore.GameObject.Services.MapInstanceGenerationService;
using NosCore.GameObject.Services.MapItemGenerationService;
using NosCore.GameObject.Services.ScriptedInstanceService;
using NosCore.GameObject.Services.TransformationService;
using NosCore.Instances.Abstractions;
using NosCore.Networking.SessionGroup;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Chats;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services
{
    public abstract class MiniGameRunTests(string name, MapInstanceType mapType, int waitSeconds, params short[] extraCards)
    {
        protected TestWorld World;
        protected Mock<IMapChangeService> _mapChange;
        protected Mock<ITransformationService> _transformation;
        protected Mock<IBuffService> _buffs;
        protected Mock<IItemDeliveryService> _delivery;
        protected readonly Mock<ISessionGroup> _room = new();
        protected MapInstance _map;
        protected ScriptedInstanceRun Run => _run.NotNull();

        protected TimeSpan Wait { get; } = TimeSpan.FromSeconds(waitSeconds);

        private readonly Dictionary<ClientSession, HomeCell> _homes = [];
        private ScriptedInstanceRun? _run;
        private int _armed;

        private sealed class OneRoom : InstanceScript
        {
            private readonly int _room;
            private readonly TimeSpan _wait;

            public OneRoom(string name, TimeSpan wait)
            {
                _wait = wait;
                Definition = InstanceDefinitionBuilder.Named(0, name, name)
                    .WithRoom(TestWorld.TestMapId, out _room)
                    .Build();
            }

            public override void OnFirstEnter(IInstanceRun run) => run.ShowCountdown(_room, _wait);
        }

        [TestInitialize]
        public async Task PrepareAsync()
        {
            World = await TestWorld.CreateAsync();
            _map = World.GetBaseMap(TestWorld.TestMapId);
            _mapChange = World.Freeze<Mock<IMapChangeService>>();
            _mapChange.Setup(m => m.TryChangeMapAsync(It.IsAny<ClientSession>(), It.IsAny<short>(), It.IsAny<short>(), It.IsAny<short>()))
                .ReturnsAsync(true);
            _transformation = World.Freeze<Mock<ITransformationService>>();
            _buffs = World.Freeze<Mock<IBuffService>>();
            _delivery = World.Freeze<Mock<IItemDeliveryService>>();
            World.Freeze<Mock<IItemGenerationService>>().Setup(g => g.Create(It.IsAny<short>(), It.IsAny<short>()))
                .Returns((short vNum, short amount) => Mock.Of<IItemInstance>(i => i.ItemVNum == vNum && i.Amount == amount));
            var cards = World.Freeze<Mock<ICardCatalog>>();
            foreach (var id in extraCards.Prepend(MiniGameService.ArrivalCard))
            {
                cards.Setup(c => c.GetCard(id)).Returns(new CardDto { CardId = id });
                cards.Setup(c => c.GetCardBCards(id)).Returns([]);
            }

            var scripts = World.Freeze<Mock<IScriptedInstanceService>>();
            var script = new OneRoom(name, Wait);
            scripts.Setup(s => s.LoadScriptAsync(name)).ReturnsAsync(script);
            scripts.Setup(s => s.InstantiateAsync(script, mapType, It.IsAny<IInstanceRunHost>()))
                .ReturnsAsync((IInstanceScript logic, MapInstanceType _, IInstanceRunHost host) =>
                {
                    _run = new ScriptedInstanceRun(
                        host, logic, new Dictionary<int, MapInstance> { [logic.Definition.Rooms[0].Key] = _map },
                        new NpcMonsterCatalog([]), new RandomProvider(), World.Clock, World.Clock,
                        World.SessionRegistry, World.Create<AggroService>(),
                        World.Create<ItemThrowService>(), NullLogger.Instance,
                        World.LogLanguageLocalizer, World.GameLanguageLocalizer, TimeSpan.FromSeconds(30), World.ScriptVerbs);
                    return _run;
                });
            scripts.Setup(s => s.GetRun(It.IsAny<Guid>())).Returns(() => _run);
        }

        protected async Task<ClientSession> PlayerAtAsync(short x, short y) => At(await World.CreateSessionAsync(), x, y);

        protected ClientSession At(ClientSession session, short x, short y)
        {
            session.Character.MapInstance = _map;
            session.Character.PositionX = x;
            session.Character.PositionY = y;
            var home = session.Character.Home;
            _homes[session] = home;
            // The mocked map change skips the move that normally saves the open-world cell.
            session.Character.EnteredFrom = home;
            World.SessionRegistry.UpdateCharacter(session.ConnectedChannel.Id, session.Character.CharacterId, _map.MapInstanceId);
            return session;
        }

        protected async Task OpenSignUpAsync<TQuestion>(Func<bool, bool> start, params ClientSession[] players)
        {
            _armed = World.Clock.ArmedTimers;
            Assert.IsTrue(start(false));
            await UntilAsync(() => players.All(p => p.LastPackets.OfType<TQuestion>().Any()));
        }

        protected async Task CloseSignUpAsync()
        {
            // The sign-up wait is armed after the question has gone out; a clock moved before that is missed.
            await World.Clock.WhenArmedAsync(_armed).WaitAsync(TimeSpan.FromSeconds(10));
            World.Clock.AdvanceSeconds((int)MiniGameService.SignUpTime.TotalSeconds + 1);
        }

        protected async Task TheSignUpClosesOnARaidAsync()
        {
            await CloseSignUpAsync();
            await UntilAsync(() => _run is { IsUnderWay: true });
            _map.MapInstanceType = mapType;
            // Queued behind the start, so the script's countdown has reached the host once this returns.
            await Run.RunHostAsync(() => Task.CompletedTask);
        }

        protected void NoPlayerShouldCarryTheArrivalCard() =>
            _buffs.Verify(b => b.ApplyAsync(It.IsAny<IAliveEntity>(), It.Is<CardDto>(c => c.CardId == MiniGameService.ArrivalCard),
                It.IsAny<IReadOnlyList<BCardDto>>(), It.IsAny<IAliveEntity?>(), It.IsAny<int>()), Times.Never);

        protected void ShouldHaveBeenSentHome(ClientSession session)
        {
            var (map, x, y) = _homes[session];
            _mapChange.Verify(m => m.TryChangeMapAsync(session, map, x, y), Times.Once);
            var id = session.Character.CharacterId;
            _buffs.Verify(b => b.ApplyAsync(It.Is<IAliveEntity>(e => e.VisualId == id),
                It.Is<CardDto>(c => c.CardId == MiniGameService.ArrivalCard), It.IsAny<IReadOnlyList<BCardDto>>(),
                It.IsAny<IAliveEntity?>(), It.IsAny<int>()), Times.Once);
        }

        protected void ShouldSeeWarning(Game18NConstString message, int seconds)
        {
            var warning = Broadcast().OfType<SayiPacket>().Single();
            Assert.IsNull(warning.VisualId);
            Assert.AreEqual(SayColorType.Yellow, warning.Type);
            Assert.AreEqual(message, warning.Message);
            Assert.AreEqual(10, warning.ArgumentType);
            Assert.AreEqual(((int)Game18NConstString.InSeconds).ToString(), warning.Game18NArguments[0]?.ToString());
            Assert.AreEqual(seconds.ToString(), warning.Game18NArguments[1]?.ToString());
        }

        protected IEnumerable<IPacket> Broadcast() =>
            _room.Invocations.SelectMany(i => i.Arguments)
                .SelectMany(a => a is IEnumerable<IPacket> many ? many : a is IPacket one ? new[] { one } : []);

        protected static async Task UntilAsync(Func<bool> condition)
        {
            for (var i = 0; i < 300 && !condition(); i++)
            {
                await Task.Delay(10);
            }

            Assert.IsTrue(condition());
        }
    }
}
