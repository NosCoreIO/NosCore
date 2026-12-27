//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.GameObject.Services.ScriptedInstanceService;

namespace NosCore.GameObject.Ecs.Components;

// The run whose rooms the player stands in without taking part, as staff who teleported in do; null for everybody else.
public record struct RunVisitComponent(ScriptedInstanceRun? VisitedRun);
