//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Enumerations.I18N;
using NosCore.Data.WebApi;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.InterChannelCommunication.Hubs.BlacklistHub;

[MasterHub]

public interface IBlacklistHub
{
    Task<LanguageKey> AddBlacklistAsync(BlacklistRequest blacklistRequest);
    [RetrySafe]
    Task<List<CharacterRelationStatus>> GetBlacklistedAsync(long id);
    Task<bool> DeleteAsync(Guid id);
}
