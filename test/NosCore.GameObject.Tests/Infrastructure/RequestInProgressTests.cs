//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.Core.Observability;
using NosCore.GameObject.Infrastructure;
using NosCore.GameObject.Networking;
using NosCore.GameObject.Networking.ClientSession;
using NosCore.Networking.SessionGroup;
using NosCore.Networking.SessionGroup.ChannelMatcher;
using NosCore.Packets.ClientPackets.Battle;
using NosCore.Packets.ClientPackets.Movement;
using NosCore.Packets.Enumerations;
using NosCore.Packets.Interfaces;
using NosCore.Packets.ServerPackets.Battle;
using NosCore.Packets.ServerPackets.UI;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Infrastructure
{
    [TestClass]
    public class RequestInProgressTests
    {
        private readonly ConcurrentQueue<string> _unanswered = new();
        private MeterListener _listener;
        private TestWorld _world;
        private ClientSession _sender;
        private ClientSession _other;

        [TestInitialize]
        public async Task SetupAsync()
        {
            // The meter is the whole process's, so each test counts only its own kind of request.
            _listener = new MeterListener
            {
                InstrumentPublished = (instrument, listener) =>
                {
                    if (instrument.Name == NosCoreMetrics.PacketsUnanswered.Name)
                    {
                        listener.EnableMeasurementEvents(instrument);
                    }
                }
            };
            _listener.SetMeasurementEventCallback<long>((_, _, tags, _) => _unanswered.Enqueue($"{tags[0].Value}"));
            _listener.Start();
            _world = await TestWorld.CreateAsync();
            _sender = await _world.CreateSessionAsync();
            _other = await _world.CreateSessionAsync();
        }

        [TestCleanup]
        public void Cleanup() => _listener.Dispose();

        [TestMethod]
        public async Task ARequestThatEndsInSilenceIsReported()
        {
            Assert.IsTrue(await EndsInSilenceAsync(() => Task.CompletedTask));
        }

        [TestMethod]
        public async Task AWordToTheSenderAnswersIt()
        {
            Assert.IsFalse(await EndsInSilenceAsync(() => _sender.SendPacketAsync(Notice())));
        }

        [TestMethod]
        public async Task SendingNoPacketIsNoAnswer()
        {
            Assert.IsTrue(await EndsInSilenceAsync(() => _sender.SendPacketsAsync([])));
        }

        [TestMethod]
        public async Task AskingSomeoneElseAnswersIt()
        {
            Assert.IsFalse(await EndsInSilenceAsync(() => _other.SendPacketAsync(Notice())));
        }

        [TestMethod]
        public async Task AWordToTheWholeMapAnswersIt()
        {
            ISessionGroup map = Group();

            Assert.IsFalse(await EndsInSilenceAsync(() => map.Broadcast([Notice()])));
        }

        [TestMethod]
        public async Task ARequestThatIsSettledIsNotReported()
        {
            Assert.IsFalse(await EndsInSilenceAsync(() =>
            {
                RequestInProgress.Settle();
                return Task.CompletedTask;
            }));
        }

        [TestMethod]
        public async Task ClosingTheConnectionAnswersIt()
        {
            Assert.IsFalse(await EndsInSilenceAsync(() => _sender.DisconnectAsync()));
        }

        [TestMethod]
        public async Task AHandlerThatOwesNothingIsNotReported()
        {
            Assert.IsFalse(await EndsInSilenceAsync(() => Task.CompletedTask, owesAnAnswer: false));
        }

        [TestMethod]
        public async Task ARequestMadeInsideAnotherAnswersBoth()
        {
            Assert.IsFalse(await EndsInSilenceAsync(() =>
                new Cast(() => _sender.SendPacketAsync(Notice())).ExecuteAsync((IPacket)new UseSkillPacket(), _sender)));
        }

        [TestMethod]
        public async Task ACastThatEndsInSilenceIsReleased()
        {
            await CastAsync(() => Task.CompletedTask);

            Assert.AreEqual(1, Releases());
        }

        [TestMethod]
        public async Task ACastRefusedWithOnlyALineIsReleasedToo()
        {
            await CastAsync(() => _sender.SendPacketAsync(Notice()));

            Assert.AreEqual(1, Releases());
        }

        [TestMethod]
        public async Task ACastAlreadyLetGoIsNotReleasedAgain()
        {
            await CastAsync(() => _sender.SendPacketAsync(Release()));

            Assert.AreEqual(1, Releases());
        }

        [TestMethod]
        public async Task ACastLetGoByWhatTheWholeMapSeesIsNotReleasedAgain()
        {
            ISessionGroup map = Group();

            await CastAsync(() => map.Broadcast([Release()]));

            Assert.AreEqual(0, Releases());
        }

        [TestMethod]
        public async Task WhatTheSenderIsLeftOutOfDoesNotLetThemGo()
        {
            ISessionGroup map = Group();

            await CastAsync(() => map.Broadcast([Release()], new EveryoneExcept(new HashSet<string> { _sender.ConnectedChannel.Id })));

            Assert.AreEqual(1, Releases());
        }

        [TestMethod]
        public async Task ACastThatFailsIsReleased()
        {
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => CastAsync(() => throw new InvalidOperationException()));

            Assert.AreEqual(1, Releases());
        }

        private async Task<bool> EndsInSilenceAsync(Func<Task> handling, bool owesAnAnswer = true)
        {
            var header = Guid.NewGuid().ToString();
            await new Request(handling, owesAnAnswer).ExecuteAsync((IPacket)new WalkPacket { Header = header }, _sender);
            return _unanswered.Contains(header);
        }

        private Task CastAsync(Func<Task> handling) => new Cast(handling).ExecuteAsync((IPacket)new UseSkillPacket(), _sender);

        private int Releases() => _sender.LastPackets.OfType<CancelPacket>().Count();

        private static InfoiPacket Notice() => new() { Message = Game18NConstString.NotAuthorized };

        private static CancelPacket Release() => new() { Type = CancelPacketType.CancelCast };

        private PlayerGroup Group() => _world.Create<PlayerGroup>();

        private sealed class Request(Func<Task> handling, bool owesAnAnswer) : PacketHandler<WalkPacket>
        {
            public override bool OwesAnAnswer => owesAnAnswer;

            public override Task ExecuteAsync(WalkPacket packet, ClientSession clientSession) => handling();
        }

        private sealed class Cast(Func<Task> handling) : PacketHandler<UseSkillPacket>, IClientWaits<UseSkillPacket>
        {
            public override Task ExecuteAsync(UseSkillPacket packet, ClientSession clientSession) => handling();

            public bool LetsGo(IPacket answer) => answer is CancelPacket;

            public IPacket Release(UseSkillPacket request) => RequestInProgressTests.Release();
        }
    }
}
