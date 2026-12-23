//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Data.Dto;

namespace NosCore.GameObject.Services.PlayerActionLogService
{
    public sealed record PlayerActionLogEntry(PlayerActionLogDto Action, string? CharacterName, string? OtherCharacterName);
}
