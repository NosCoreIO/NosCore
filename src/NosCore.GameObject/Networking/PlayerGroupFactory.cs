//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Microsoft.Extensions.Logging;
using NosCore.Networking.Resource;
using NosCore.Networking.SessionGroup;
using NosCore.Shared.I18N;

namespace NosCore.GameObject.Networking
{
    public sealed class PlayerGroupFactory(ILogger<SessionGroup> logger, ILogLanguageLocalizer<LogLanguageKey> logLanguage) : ISessionGroupFactory
    {
        public ISessionGroup Create() => new PlayerGroup(logger, logLanguage);
    }
}
