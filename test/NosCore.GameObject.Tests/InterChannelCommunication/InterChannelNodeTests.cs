//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.VisualStudio.TestTools.UnitTesting;
using NosCore.GameObject.InterChannelCommunication;
using SpecLight;
using System;
using System.Threading.Tasks;

namespace NosCore.GameObject.Tests.InterChannelCommunication
{
    [TestClass]
    public class InterChannelNodeTests
    {
        private string Queue = string.Empty;
        private Uri? Address;

        [TestMethod]
        public async Task AQueueNameKeepsOnlyLowercaseLettersDigitsAndUnderscores()
        {
            await new Spec("A queue name keeps only lowercase letters digits and underscores")
                .When(NamingTheQueueOf_On_Port_, "World", "My-Host.local", 1337)
                .Then(TheQueueShouldBe_, "noscore_world_my_host_local_1337")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task AQueueWithoutHostStillHasAName()
        {
            await new Spec("A queue without host still has a name")
                .When(NamingTheQueueOf_On_Port_, "login", (string?)null, 4000)
                .Then(TheQueueShouldBe_, "noscore_login__4000")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task TheMasterListensOnItsOwnQueue()
        {
            await new Spec("The master listens on its own queue")
                .When(NamingTheMasterQueue)
                .Then(TheQueueShouldBe_, InterChannelNode.MasterQueue)
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task APostgresqlQueueIsAddressedThroughPostgresql()
        {
            await new Spec("A postgresql queue is addressed through postgresql")
                .When(Addressing_Over_, "noscore_master", MessagingTransport.Postgresql)
                .Then(TheAddressShouldBe_, "postgresql://noscore_master")
                .ExecuteAsync();
        }

        [TestMethod]
        public async Task ARabbitMqQueueIsAddressedThroughRabbitMq()
        {
            await new Spec("A RabbitMQ queue is addressed through RabbitMQ")
                .When(Addressing_Over_, "noscore_master", MessagingTransport.RabbitMq)
                .Then(TheAddressShouldBe_, "rabbitmq://queue/noscore_master")
                .ExecuteAsync();
        }

        private void NamingTheQueueOf_On_Port_(string kind, string? host, int port) =>
            Queue = InterChannelNode.For("service", kind, host, port).QueueName;

        private void NamingTheMasterQueue() => Queue = InterChannelNode.Master().QueueName;

        private void Addressing_Over_(string queue, MessagingTransport transport) =>
            Address = new MessagingConfiguration { Transport = transport }.QueueUri(queue);

        private void TheQueueShouldBe_(string expected) => Assert.AreEqual(expected, Queue);

        private void TheAddressShouldBe_(string expected) => Assert.AreEqual(new Uri(expected), Address);
    }
}
