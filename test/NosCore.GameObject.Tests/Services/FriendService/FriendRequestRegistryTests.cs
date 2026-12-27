//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.Services.FriendService;
using SpecLight;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.Services.FriendService
{
    [TestClass]
    public class FriendRequestRegistryTests
    {
        private IFriendRequestRegistry Registry;

        [TestInitialize]
        public void Setup()
        {
            Registry = new FriendRequestRegistry();
        }

        [TestMethod]
        public async Task RegisterRequestShouldAddRequest()
        {
            await new Spec("Register request should add request")
                .When(RegisteringRequest)
                .Then(RequestShouldBeRetrievable)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GetRequestsForCharacterShouldReturnRequestsAsSender()
        {
            await new Spec("Get requests for character should return requests as sender")
                .Given(RequestsExist)
                .When(GettingRequestsForSender)
                .Then(SenderRequestsShouldBeReturned)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GetRequestsForCharacterShouldReturnRequestsAsReceiver()
        {
            await new Spec("Get requests for character should return requests as receiver")
                .Given(RequestsExist)
                .When(GettingRequestsForReceiver)
                .Then(ReceiverRequestsShouldBeReturned)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UnregisterRequestShouldRemoveRequest()
        {
            await new Spec("Unregister request should remove request")
                .Given(RequestIsRegistered)
                .When(UnregisteringRequest)
                .Then(UnregisterShouldSucceed)
                .And(RequestShouldNotExist)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task UnregisterRequestShouldFailForUnknownRequest()
        {
            await new Spec("Unregister request should fail for unknown request")
                .When(UnregisteringUnknownRequest)
                .Then(UnregisterShouldFail)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task GetRequestsForCharacterShouldReturnEmptyForNoRequests()
        {
            await new Spec("Get requests for character should return empty for no requests")
                .When(GettingRequestsForUnknownCharacter)
                .Then(NoRequestsShouldBeReturned)
                .ExecuteAsync();
        }

        private readonly Guid TestRequestId = Guid.NewGuid();
        private const long TestSenderId = 1;
        private const long TestReceiverId = 2;
        private int RequestCount;
        private bool UnregisterResult;

        private void RequestsExist()
        {
            Registry.RegisterRequest(TestRequestId, new FriendRequest(new(TestSenderId, 0), new(TestReceiverId, 0)));
            Registry.RegisterRequest(Guid.NewGuid(), new FriendRequest(new(TestSenderId, 0), new(99, 0)));
            Registry.RegisterRequest(Guid.NewGuid(), new FriendRequest(new(99, 0), new(TestReceiverId, 0)));
        }

        private void RequestIsRegistered()
        {
            Registry.RegisterRequest(TestRequestId, new FriendRequest(new(TestSenderId, 0), new(TestReceiverId, 0)));
        }

        private void RegisteringRequest()
        {
            Registry.RegisterRequest(TestRequestId, new FriendRequest(new(TestSenderId, 0), new(TestReceiverId, 0)));
        }

        private void GettingRequestsForSender()
        {
            RequestCount = Registry.GetRequestsForCharacter(TestSenderId).Count();
        }

        private void GettingRequestsForReceiver()
        {
            RequestCount = Registry.GetRequestsForCharacter(TestReceiverId).Count();
        }

        private void GettingRequestsForUnknownCharacter()
        {
            RequestCount = Registry.GetRequestsForCharacter(9999).Count();
        }

        private void UnregisteringRequest()
        {
            UnregisterResult = Registry.UnregisterRequest(TestRequestId);
        }

        private void UnregisteringUnknownRequest()
        {
            UnregisterResult = Registry.UnregisterRequest(Guid.NewGuid());
        }

        private void RequestShouldBeRetrievable()
        {
            var requests = Registry.GetRequestsForCharacter(TestSenderId);
            Assert.AreEqual(1, requests.Count());
            var request = requests.First();
            Assert.AreEqual(TestRequestId, request.Key);
            Assert.AreEqual(TestSenderId, request.Value.Sender.CharacterId);
            Assert.AreEqual(TestReceiverId, request.Value.Receiver.CharacterId);
        }

        private void SenderRequestsShouldBeReturned()
        {
            Assert.AreEqual(2, RequestCount);
        }

        private void ReceiverRequestsShouldBeReturned()
        {
            Assert.AreEqual(2, RequestCount);
        }

        private void NoRequestsShouldBeReturned()
        {
            Assert.AreEqual(0, RequestCount);
        }

        private void UnregisterShouldSucceed()
        {
            Assert.IsTrue(UnregisterResult);
        }

        private void UnregisterShouldFail()
        {
            Assert.IsFalse(UnregisterResult);
        }

        private void RequestShouldNotExist()
        {
            var requests = Registry.GetRequestsForCharacter(TestSenderId);
            Assert.AreEqual(0, requests.Count());
        }
    }
}
