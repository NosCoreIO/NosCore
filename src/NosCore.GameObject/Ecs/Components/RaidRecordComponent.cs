//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Immutable;
using NodaTime;
using NosCore.GameObject.Services.RaidService;

namespace NosCore.GameObject.Ecs.Components;

public record struct RaidRecordComponent(
    // By raid, the wins of the day it was last won.
    ImmutableDictionary<short, RaidWins>? RaidWins,
    // By raid, when the character last helped players of its level.
    ImmutableDictionary<short, Instant>? RaidHelps);
