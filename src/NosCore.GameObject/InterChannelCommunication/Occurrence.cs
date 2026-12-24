//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;
using System;

namespace NosCore.GameObject.InterChannelCommunication;

// What a report tells the master. The id stays the same however often the report is read, so it counts once.
public readonly record struct Occurrence(Guid Id, Instant At)
{
    public static Occurrence Now(IClock clock) => new(Guid.NewGuid(), clock.GetCurrentInstant());
}
