//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NodaTime;

namespace NosCore.GameObject.Ecs.Components;

// RespawnAt is null while the entity is up; an entity that does not respawn stays down. One that respawns
// anywhere takes a new cell of the whole map each time instead of its home, and LastWornAt is when its timer
// last took HP from it: its regeneration keeps a rhythm of its own meanwhile.
public record struct RespawnComponent(Instant? RespawnAt, bool Respawns, bool RespawnsAnywhere = false, Instant LastWornAt = default);
