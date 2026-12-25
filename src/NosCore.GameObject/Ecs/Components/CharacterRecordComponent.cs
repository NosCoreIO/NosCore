//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.Enumerations.Character;

namespace NosCore.GameObject.Ecs.Components;

// Columns of the character row that no gameplay reads but a save must write back.
public record struct CharacterRecordComponent(byte Slot, CharacterState State, string? Prefix, bool ShouldRename, long RagePoint, Instant? DeletedAt,
    Instant? LastOnlineAt);
