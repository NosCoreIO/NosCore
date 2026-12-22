//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject.Services.TalentArenaService
{
    // A fighter going into a match, and where they stood when they registered.
    public sealed record TalentArenaSeat(long CharacterId, Guid ReturnMapInstanceId, short ReturnX, short ReturnY);
}
