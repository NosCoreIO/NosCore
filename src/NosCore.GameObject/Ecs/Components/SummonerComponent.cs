//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Arch.Core;
using NodaTime;

namespace NosCore.GameObject.Ecs.Components;

// Only a monster called up to fight beside another entity carries one. It stays on its summoner's
// side, and it goes once DisappearsAt passes or its summoner is gone.
public record struct SummonerComponent(Entity Summoner, bool FightsForPlayers, Instant? DisappearsAt);
