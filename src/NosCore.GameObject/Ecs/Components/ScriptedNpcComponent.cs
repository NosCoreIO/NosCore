//  __  _  __    __   ___ __  ___ ___
// |  \| |/__\ /' _/ / _//__\| _ \ __|
// | | ' | \/ |`._`.| \_| \/ | v / _|
// |_|\__|\__/ |___/ \__/\__/|_|_\___|
//

using NosCore.Instances.Abstractions;
using System;

namespace NosCore.GameObject.Ecs.Components;

// A protected NPC's fall fails its run.
public record struct ScriptedNpcComponent(Action<IInstanceRun>? DeathStep, bool IsProtected);
