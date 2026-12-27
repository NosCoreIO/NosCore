//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using NosCore.Data.StaticEntities;

namespace NosCore.GameObject.Ecs.Extensions;

public static class StaticCardExtensions
{
    // A static buff's TIME column counts 0.6 s steps, so 6001 is an hour.
    public static Duration StaticDuration(this CardDto card) => Duration.FromMilliseconds(card.Duration * 600L);
}
