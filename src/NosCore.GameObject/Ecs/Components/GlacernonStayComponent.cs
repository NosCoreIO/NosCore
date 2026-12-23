//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;

namespace NosCore.GameObject.Ecs.Components;

// GlacernonIdleSince is null outside open Glacernon; GlacernonWarnedMinutes is the last countdown shown since then.
public record struct GlacernonStayComponent(Instant? GlacernonIdleSince, int? GlacernonWarnedMinutes);
