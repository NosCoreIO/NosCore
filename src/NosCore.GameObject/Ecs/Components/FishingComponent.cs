//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using System.Collections.Immutable;
using NosCore.GameObject.Services.FishingService;

namespace NosCore.GameObject.Ecs.Components;

public record struct FishingComponent(
    // Set from the cast until the line is back in.
    CastLine? CastLine,
    // By item, every fish the character has ever caught.
    ImmutableDictionary<short, CaughtFish>? CaughtFish);
