//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Moq;
using NosCore.GameObject.InterChannelCommunication.Hubs.AuthHub;

namespace NosCore.Tests.Shared
{
    public static class AuthHubMockExtensions
    {
        // The master's guess limit never runs out: every password is checked.
        public static Mock<IAuthHub> WithoutGuessLimit(this Mock<IAuthHub> authHub)
        {
            authHub.Setup(s => s.TryPasswordGuessAsync(It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(true);
            return authHub;
        }
    }
}
