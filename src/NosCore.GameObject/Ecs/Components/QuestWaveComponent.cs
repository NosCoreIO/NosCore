//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Arch.Core;

namespace NosCore.GameObject.Ecs.Components;

// A monster called up by a quest-giving monster for one character. Anyone may kill it.
public record struct QuestWaveComponent(Entity Giver, long CharacterId);
