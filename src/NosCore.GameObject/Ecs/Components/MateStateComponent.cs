//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using Arch.Core;
using NosCore.GameObject.Services.MateService;

namespace NosCore.GameObject.Ecs.Components;

// OwnerHandle is the owner's entity on the map the mate is out on.
public record struct MateStateComponent(Mate Mate, long OwnerId, Entity OwnerHandle);
