//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Moq;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;
using System.Threading.Tasks;

namespace NosCore.Tests.Shared
{
    public static class AuthHubMockExtensions
    {
        // The master's guess limit never runs out: a password counts as right when it matches.
        public static Mock<IAuthHub> WithoutGuessLimit(this Mock<IAuthHub> authHub)
        {
            authHub.Setup(s => s.RedeemPasswordAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()))
                .Returns((string _, string _, bool matches) => Task.FromResult(matches));
            return authHub;
        }
    }
}
