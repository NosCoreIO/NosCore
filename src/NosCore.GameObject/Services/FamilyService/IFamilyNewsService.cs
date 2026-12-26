//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.InterChannelCommunication.Messages;
using NosCore.GameObject.Networking.ClientSession;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NosCore.GameObject.Services.FamilyService;

public interface IFamilyNewsService
{
    // Reads the player's family again and shows them what the change is to them; nothing when it is not about their family.
    Task TellAsync(ClientSession session, FamilyChangedData data, Lazy<Task<IReadOnlySet<long>>> online);
}
