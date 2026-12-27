//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using NosCore.Core;
using NosCore.Dao;
using NosCore.Data.Dto;
using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using NosCore.GameObject.InterChannelCommunication.Hubs.ChannelHub;
using NosCore.GameObject.InterChannelCommunication.Hubs.PubSub;
using NosCore.GameObject.Services.BlackListService;
using NosCore.GameObject.Services.FriendService;
using NosCore.Packets.Enumerations;
using NosCore.Shared.Enumerations;
using NosCore.Tests.Shared;

namespace NosCore.GameObject.Tests.Services.FriendService
{
    [TestClass]
    public class RelationConcurrencyTests
    {
        private const int Rounds = 25;

        private TestWorld World;
        private IFriendRequestRegistry Requests;
        private readonly List<long> Characters = [];

        [TestInitialize]
        public async Task SetupAsync()
        {
            World = await TestWorld.CreateAsync();
            for (var i = 0; i < 3; i++)
            {
                Characters.Add((await World.CreateSessionAsync()).Character.CharacterId);
            }

            var channelHub = World.Freeze<Mock<IChannelHub>>();
            channelHub.Setup(s => s.GetCommunicationChannels())
                .ReturnsAsync([new ChannelInfo { Host = "127.0.0.1", Type = ServerType.WorldServer, Id = 1 }]);
            var pubSubHub = World.Freeze<Mock<IPubSubHub>>();
            pubSubHub.Setup(s => s.GetSubscribersAsync()).ReturnsAsync(Characters
                .Select(id => new Subscriber { ChannelId = 1, ConnectedCharacter = new Character { Id = id } }).ToList());
            Requests = World.Create<FriendRequestRegistry>();
            World.Inject(Requests);
        }

        [TestMethod]
        public async Task TwoPlayersAcceptingEachOtherAtOnceBecomeFriendsOnce()
        {
            for (var round = 0; round < Rounds; round++)
            {
                await ForgetEveryRelationAsync();
                Requests.RegisterRequest(Guid.NewGuid(), new FriendRequest(new(Characters[0], 0), new(Characters[1], 0)));
                Requests.RegisterRequest(Guid.NewGuid(), new FriendRequest(new(Characters[1], 0), new(Characters[0], 0)));

                await AtOnceAsync(
                    () => Friends().AddFriendAsync(Characters[0], Characters[1], FinsPacketType.Accepted),
                    () => Friends().AddFriendAsync(Characters[1], Characters[0], FinsPacketType.Accepted));

                Assert.AreEqual(2, (await RelationsAsync()).Count, $"round {round}");
                Assert.IsEmpty(Requests.GetRequestsForCharacter(Characters[0]), $"round {round}");
            }
        }

        [TestMethod]
        public async Task TwoFriendsRemovingEachOtherAtOnceBothSucceedOrFindNothing()
        {
            for (var round = 0; round < Rounds; round++)
            {
                await ForgetEveryRelationAsync();
                var first = await RelateAsync(Characters[0], Characters[1], CharacterRelationType.Friend);
                var second = await RelateAsync(Characters[1], Characters[0], CharacterRelationType.Friend);

                var removed = await AtOnceAsync(() => Friends().DeleteAsync(first), () => Friends().DeleteAsync(second));

                Assert.AreEqual(1, removed.Count(r => r), $"round {round}");
                Assert.IsEmpty(await RelationsAsync(), $"round {round}");
            }
        }

        [TestMethod]
        public async Task APlayerMarryingTwoFriendsAtOnceGetsOneSpouse()
        {
            for (var round = 0; round < Rounds; round++)
            {
                await ForgetEveryRelationAsync();
                foreach (var friend in Characters.Skip(1))
                {
                    await RelateAsync(Characters[0], friend, CharacterRelationType.Friend);
                    await RelateAsync(friend, Characters[0], CharacterRelationType.Friend);
                }

                var married = await AtOnceAsync(
                    () => Friends().MarryAsync(Characters[0], Characters[1]),
                    () => Friends().MarryAsync(Characters[2], Characters[0]));

                Assert.AreEqual(1, married.Count(m => m), $"round {round}");
                Assert.AreEqual(2, (await RelationsAsync()).Count(s => s.RelationType == CharacterRelationType.Spouse), $"round {round}");
            }
        }

        [TestMethod]
        public async Task APlayerBlockedWhileAcceptingIsBlockedOrAFriendButNeverBoth()
        {
            for (var round = 0; round < Rounds; round++)
            {
                await ForgetEveryRelationAsync();
                Requests.RegisterRequest(Guid.NewGuid(), new FriendRequest(new(Characters[0], 0), new(Characters[1], 0)));

                await AtOnceAsync(
                    () => Friends().AddFriendAsync(Characters[1], Characters[0], FinsPacketType.Accepted),
                    () => World.Create<GameObject.Services.BlackListService.BlacklistService>()
                        .BlacklistPlayerAsync(Characters[0], Characters[1]));

                Assert.AreEqual(1, (await RelationsAsync()).Select(s => s.RelationType).Distinct().Count(), $"round {round}");
            }
        }

        [TestMethod]
        public async Task TwoAcceptsAtOnceNeverGiveAFiftyFirstFriend()
        {
            for (var round = 0; round < Rounds; round++)
            {
                await ForgetEveryRelationAsync();
                for (var i = 0; i < 49; i++)
                {
                    await RelateAsync(Characters[0], 1000 + i, CharacterRelationType.Friend);
                }

                Requests.RegisterRequest(Guid.NewGuid(), new FriendRequest(new(Characters[0], 0), new(Characters[1], 0)));
                Requests.RegisterRequest(Guid.NewGuid(), new FriendRequest(new(Characters[0], 0), new(Characters[2], 0)));

                var answers = await AtOnceAsync(
                    () => Friends().AddFriendAsync(Characters[1], Characters[0], FinsPacketType.Accepted),
                    () => Friends().AddFriendAsync(Characters[2], Characters[0], FinsPacketType.Accepted));

                CollectionAssert.AreEquivalent(
                    new[] { LanguageKey.FRIEND_ADDED, LanguageKey.FRIENDLIST_FULL_FOR_TARGET }, answers, $"round {round}");
                Assert.AreEqual(50, (await RelationsAsync()).Count(s => s.CharacterId == Characters[0]), $"round {round}");
                Assert.IsEmpty(Requests.GetRequestsForCharacter(Characters[0]), $"round {round}");
            }
        }

        // The master builds the service anew for each call, so the calls share nothing but the database.
        private GameObject.Services.FriendService.FriendService Friends() =>
            World.Create<GameObject.Services.FriendService.FriendService>();

        private static async Task<T[]> AtOnceAsync<T>(params Func<Task<T>>[] calls)
        {
            using var start = new Barrier(calls.Length);
            return await Task.WhenAll(calls.Select(call => Task.Run(() =>
            {
                start.SignalAndWait();
                return call();
            })));
        }

        private Task<List<CharacterRelationDto>> RelationsAsync() =>
            World.CharacterRelationDao.Where(s => Characters.Contains(s.CharacterId)).ToListAsync();

        private async Task ForgetEveryRelationAsync()
        {
            foreach (var relation in await RelationsAsync())
            {
                await World.CharacterRelationDao.TryDeleteAsync(relation.CharacterRelationId).OrThrowAsync();
            }

            foreach (var request in Characters.SelectMany(Requests.GetRequestsForCharacter).ToList())
            {
                Requests.UnregisterRequest(request.Key);
            }
        }

        private async Task<Guid> RelateAsync(long character, long related, CharacterRelationType type) =>
            (await World.CharacterRelationDao.TryInsertOrUpdateAsync(new CharacterRelationDto
            {
                CharacterId = character, RelatedCharacterId = related, RelationType = type
            }).OrThrowAsync()).CharacterRelationId;
    }
}
