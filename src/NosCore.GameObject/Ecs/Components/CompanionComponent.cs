//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.MateService;

namespace NosCore.GameObject.Ecs.Components;

// A monster that stays at its character's side for as long as the character wears the specialist it belongs to.
public record struct CompanionComponent(long CharacterId, GrownStats Stats);
