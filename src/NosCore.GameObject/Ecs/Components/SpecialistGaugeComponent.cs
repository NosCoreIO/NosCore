//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;

namespace NosCore.GameObject.Ecs.Components;

// What the worn specialist's bar holds. Every hundred points of a token bar is one token.
public record struct SpecialistGaugeComponent(int GaugePoints, int SecondGaugePoints, Instant LastGaugeDrain)
{
    public const int PointsPerToken = 100;
}
