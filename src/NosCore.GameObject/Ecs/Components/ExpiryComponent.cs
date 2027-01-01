//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;

namespace NosCore.GameObject.Ecs.Components;

// Only temporary NPCs carry this. A late map tick can start the animation after ExpiresAt.
public record struct ExpiryComponent(Instant ExpiresAt)
{
    public Instant? DiedAt { get; set; }

    // A cooking station loses five hit points a second until it disappears.
    public static readonly Duration TimePerHp = Duration.FromMilliseconds(200);
}
