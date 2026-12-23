//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System;

namespace NosCore.GameObject.Services.CharacterService.Parts;

public sealed class AccountTakenOverException(long accountId, long characterId)
    : Exception($"Another session entered with account {accountId}; this one can no longer save it.")
{
    public long AccountId => accountId;

    public long CharacterId => characterId;
}
