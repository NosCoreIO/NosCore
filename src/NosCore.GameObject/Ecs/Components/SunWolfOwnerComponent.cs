//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;

namespace NosCore.GameObject.Ecs.Components;

// The kind of wolf the player's specialist calls (0 when none) and when it may next appear. A fallen wolf
// that nothing brings back waits for Instant.MaxValue.
public record struct SunWolfOwnerComponent(short SunWolfVNum, Instant SunWolfReturnsAt);
